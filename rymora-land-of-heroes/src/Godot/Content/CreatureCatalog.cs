using System;
using System.Collections.Generic;
using System.Linq;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.GodotAdapter.Content;

internal sealed class CreatureCatalog
{
    private readonly ProgressionConfig _progression;
    private readonly IRandomSource _random = new SystemRandomSource();
    private readonly MonsterFactory _monsterFactory;
    private readonly Func<int, RollRange> _monsterPoints;
    private readonly Dictionary<string, MonsterTemplate> _creatures;

    /// <param name="materialOf">The material the equipment of a new creature is made of.</param>
    public CreatureCatalog(GameConfig config, IEnumerable<IEquipmentTemplate> equipment, IEnumerable<MonsterClass> classes,
        IEnumerable<CreatureDefinition> creatures, Func<int, RollRange> monsterPoints,
        Func<IEquipmentTemplate, MaterialItem?> materialOf)
    {
        _progression = config.Progression;
        _monsterFactory = new MonsterFactory(_progression, _random);
        _monsterPoints = monsterPoints;
        var gear = new Dictionary<string, IEquipmentTemplate>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in equipment)
        {
            var key = string.IsNullOrWhiteSpace(item.Id) ? item.Name : item.Id;
            if (string.IsNullOrWhiteSpace(item.Name) || !gear.TryAdd(key, item))
            {
                throw new InvalidOperationException($"Equipment has an invalid name or duplicate entry: {item.Name}.");
            }
        }

        var classesById = IndexClasses(classes);
        _creatures = creatures.ToDictionary(creature => string.IsNullOrWhiteSpace(creature.Id) ? creature.Name : creature.Id, creature => new MonsterTemplate(
            creature.Name,
            ResolveClass(creature, classesById),
            new LifeConfig(creature.BaseLife ?? config.Life.BaseLife, creature.VitalityLifeMultiplier ?? config.Life.VitalityLifeMultiplier),
            creature.Sprite, ResolveEquipment(creature, gear, materialOf), creature.AttributeBonuses, creature.SkillBonuses),
            StringComparer.OrdinalIgnoreCase);
    }

    private static Dictionary<string, MonsterClass> IndexClasses(IEnumerable<MonsterClass> classes)
    {
        var byId = new Dictionary<string, MonsterClass>(StringComparer.OrdinalIgnoreCase);
        foreach (var monsterClass in classes)
        {
            if (!byId.TryAdd(monsterClass.Id, monsterClass))
            {
                throw new InvalidOperationException($"Monster class has a duplicate id: {monsterClass.Id}.");
            }
        }

        return byId;
    }

    private static MonsterClass ResolveClass(CreatureDefinition creature, IReadOnlyDictionary<string, MonsterClass> classes) =>
        classes.TryGetValue(creature.Class, out var monsterClass)
            ? monsterClass
            : throw new InvalidOperationException($"Creature {creature.Name} references unknown class {creature.Class}.");

    public void ValidateEncounters(IEnumerable<EncounterTemplate> encounters)
    {
        var names = encounters.SelectMany(encounter => encounter.Monsters).Select(reference => reference.CreatureId ?? reference.CreatureName)
            .Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var name in names)
        {
            var template = GetCreature(name);
            if (!template.Equipment.HasMainHand)
            {
                throw new InvalidOperationException($"Monster {template.Name} requires at least one main-hand weapon.");
            }
        }
    }

    public void ValidateEncounterLevels(WorldState world)
    {
        var combinations = world.Tiles
            .SelectMany(tile => world.GetEncounters(tile.Position)
                .SelectMany(encounter => encounter.Monsters)
                .Select(monster => (CreatureName: monster.CreatureId ?? monster.CreatureName, Level: world.GetLocationLevel(tile.Position))))
            .Distinct();
        foreach (var (name, level) in combinations)
        {
            _monsterFactory.Validate(GetCreature(name), _monsterPoints(level));
        }
    }

    public Creature CreateCreature(string name, string? displayName = null)
    {
        var template = GetCreature(name);
        return new Creature(displayName ?? template.Name,
            StatBlock<AttributeType>.Create(_progression.InitialAttributePoints, _progression.AttributeValueDivisor),
            StatBlock<SkillType>.Create(_progression.InitialSkillPoints, _progression.SkillValueDivisor),
            StatBlock<PropertyType>.Create(0, 1), template.Equipment.CreateEquipment(_random, 1), template.Life, template.Sprite);
    }

    public Creature CreateCreature(CreatureTemplate reference, int level)
    {
        var template = GetCreature(reference.CreatureId ?? reference.CreatureName);
        return _monsterFactory.Create(template, level, _monsterPoints(level), reference.Sprite);
    }

    private MonsterTemplate GetCreature(string name) => _creatures.TryGetValue(name, out var creature)
        ? creature
        : throw new KeyNotFoundException($"Creature not found: {name}.");

    private static EquipmentPool ResolveEquipment(CreatureDefinition creature, IReadOnlyDictionary<string, IEquipmentTemplate> gear,
        Func<IEquipmentTemplate, MaterialItem?> materialOf)
    {
        var slots = new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>();
        foreach (var (slot, names) in creature.EquipmentPools)
        {
            slots.Add(slot, names.Select(name => ResolveItem(name, slot, creature.Name, gear)).ToArray());
        }

        if (!slots.ContainsKey(EquipmentSlot.MainHand) && !string.IsNullOrWhiteSpace(creature.MainHandWeapon))
        {
            slots.Add(EquipmentSlot.MainHand, [ResolveItem(creature.MainHandWeapon, EquipmentSlot.MainHand, creature.Name, gear)]);
        }

        return new EquipmentPool(slots, materialOf);
    }

    private static IEquipmentTemplate ResolveItem(string name, EquipmentSlot slot, string creature,
        IReadOnlyDictionary<string, IEquipmentTemplate> gear)
    {
        if (string.IsNullOrWhiteSpace(name) || !gear.TryGetValue(name, out var item))
        {
            throw new InvalidOperationException($"Creature {creature} references unknown equipment {name} in {slot}.");
        }

        if (!Equipment.CanEquip(slot, item))
        {
            throw new InvalidOperationException($"Creature {creature} references equipment {name} incompatible with {slot}.");
        }

        return item;
    }
}

internal sealed record CreatureDefinition(
    string Name,
    string Class,
    float? BaseLife,
    float? VitalityLifeMultiplier,
    string? MainHandWeapon,
    SpriteReference Sprite,
    IReadOnlyDictionary<AttributeType, float>? AttributeBonuses,
    IReadOnlyDictionary<SkillType, float>? SkillBonuses,
    IReadOnlyDictionary<EquipmentSlot, IReadOnlyList<string>> EquipmentPools,
    string Id = "");
