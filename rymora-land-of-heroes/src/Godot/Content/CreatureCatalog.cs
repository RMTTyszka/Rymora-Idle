using System;
using System.Collections.Generic;
using System.Linq;
using RymoraLandOfHeroes.Core.CharacterCreation;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Loot;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.GodotAdapter.Content;

internal sealed class CreatureCatalog : IMonsterDrops
{
    private readonly ProgressionConfig _progression;
    private readonly SpiritPointsConfig _spiritPoints;
    private readonly ItemLevelBonusRules _itemBonuses;
    private readonly CreatureLevelConfig _levelConfig;
    private readonly IRandomSource _random = new SystemRandomSource();
    private readonly MonsterFactory _monsterFactory;
    private readonly HeroFactory _heroFactory;
    private readonly Func<int, RollRange> _monsterPoints;
    private readonly Dictionary<string, MonsterTemplate> _creatures;
    private readonly IReadOnlyList<Race> _races;

    /// <param name="materialOf">The material the equipment of a new creature is made of.</param>
    public CreatureCatalog(GameConfig config, IEnumerable<IEquipmentTemplate> equipment, IEnumerable<MonsterArchetype> archetypes,
        IEnumerable<Race> races, ItemCatalog items, IEnumerable<CreatureDefinition> creatures,
        IReadOnlyDictionary<string, ItemDrop> raceStones, Func<int, RollRange> monsterPoints,
        Func<IEquipmentTemplate, MaterialItem?> materialOf, PowerCatalog powers)
    {
        _progression = config.Progression;
        _spiritPoints = config.SpiritPoints;
        _levelConfig = config.CreatureLevel;
        _itemBonuses = new ItemLevelBonusRules(config.ItemLevelBonuses, config.AttackSpeed);
        _monsterFactory = new MonsterFactory(_progression, _random, _spiritPoints, config.MonsterMagicLevels, _itemBonuses, config.CreatureLevel, powers);
        _heroFactory = new HeroFactory(_progression);
        _monsterPoints = monsterPoints;
        var gear = new Dictionary<string, IEquipmentTemplate>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in equipment)
        {
            var key = ContentKey.Of(item.Id, item.Name);
            if (string.IsNullOrWhiteSpace(item.Name) || !gear.TryAdd(key, item))
            {
                throw new InvalidOperationException($"Equipment has an invalid name or duplicate entry: {item.Name}.");
            }
        }

        var archetypesById = IndexById(archetypes, archetype => archetype.Id, "archetype");
        _races = [.. races];
        var racesById = IndexById(_races, race => race.Id, "race");
        _creatures = creatures.ToDictionary(creature => ContentKey.Of(creature.Id, creature.Name), creature => new MonsterTemplate(
            creature.Name,
            ResolveArchetype(creature, archetypesById),
            new LifeConfig(creature.BaseLife ?? config.Life.BaseLife, creature.VitalityLifeMultiplier ?? config.Life.VitalityLifeMultiplier),
            creature.Sprite, ResolveEquipment(creature, gear, materialOf), creature.AttributeBonuses, creature.SkillBonuses,
            ResolveRace(creature, racesById), ResolveDrops(creature, items, raceStones), creature.Strategy, creature.PowerIds, creature.PropertyBonuses, creature.Traits,
            creature.Rank, ResolveExtraWeapons(creature, gear, materialOf), creature.Tamable, creature.Mount),
            StringComparer.OrdinalIgnoreCase);
    }

    private static Dictionary<string, T> IndexById<T>(IEnumerable<T> items, Func<T, string> idOf, string kind)
    {
        var byId = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            if (!byId.TryAdd(idOf(item), item))
            {
                throw new InvalidOperationException($"Monster {kind} has a duplicate id: {idOf(item)}.");
            }
        }

        return byId;
    }

    private static MonsterArchetype ResolveArchetype(CreatureDefinition creature, IReadOnlyDictionary<string, MonsterArchetype> archetypes) =>
        archetypes.TryGetValue(creature.Archetype, out var archetype)
            ? archetype
            : throw new InvalidOperationException($"Creature {creature.Name} references unknown archetype {creature.Archetype}.");

    private static Race? ResolveRace(CreatureDefinition creature, IReadOnlyDictionary<string, Race> races)
    {
        if (string.IsNullOrWhiteSpace(creature.Race))
        {
            return null;
        }

        return races.TryGetValue(creature.Race, out var race)
            ? race
            : throw new InvalidOperationException($"Creature {creature.Name} references unknown race {creature.Race}.");
    }

    /// <summary>Every race of the content, which saved creatures refer to by id.</summary>
    public IReadOnlyList<Race> Races => _races;

    public MonsterTemplate? Find(string monsterTemplateId) => _creatures.GetValueOrDefault(monsterTemplateId);

    public IReadOnlyList<ItemDrop> DropsOf(string monsterTemplateId) =>
        _creatures.TryGetValue(monsterTemplateId, out var creature) ? creature.Drops : [];

    private static IReadOnlyList<ItemDrop> ResolveDrops(CreatureDefinition creature, ItemCatalog items, IReadOnlyDictionary<string, ItemDrop> raceStones)
    {
        var drops = creature.Drops.Select(drop => items.TryGet(drop.Item, out var item) && item.AnimaStone is null
            ? new ItemDrop(item, drop.Chance, drop.Quantity)
            : throw new InvalidOperationException($"Creature {creature.Name} drops unknown item {drop.Item}.")).ToList();
        if (creature.AnimaStone is { } stone)
        {
            drops.Add(stone);
        }
        if (creature.Race is { } raceId && raceStones.TryGetValue(raceId, out var raceStone))
        {
            drops.Add(raceStone);
        }

        return drops;
    }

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

    /// <summary>
    /// Every creature a terrain or a region lists as tamable must exist, be flagged Tamable and fight at any level an animal can reach.
    /// </summary>
    public void ValidateTamableCreatures(IEnumerable<(string Owner, TamableAnimals Animals)> lists, int maxLevel)
    {
        foreach (var (owner, animals) in lists)
        {
            ValidateTamableChances(owner, animals);
            foreach (var id in animals.CreatureIds)
            {
                ValidateTamable(owner, id, maxLevel);
            }
        }
    }

    private static void ValidateTamableChances(string owner, TamableAnimals animals)
    {
        try
        {
            EncounterWeights.Resolve(animals.CreatureIds, animals.Chances);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException($"{owner} tamable creatures: {exception.Message}", exception);
        }
    }

    private void ValidateTamable(string owner, string id, int maxLevel)
    {
        var template = GetCreature(id);
        if (!template.Tamable)
        {
            throw new InvalidOperationException($"{owner} lists {template.Name} as tamable, but the creature is not flagged Tamable.");
        }

        if (!template.Equipment.HasMainHand)
        {
            throw new InvalidOperationException($"Monster {template.Name} requires at least one main-hand weapon.");
        }

        for (var level = 1; level <= maxLevel; level++)
        {
            _monsterFactory.Validate(template, _monsterPoints(level));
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

    /// <summary>A hero as the "Hero" template describes it, with the race, attributes and skills the template gives.</summary>
    public Creature CreateHero(string name)
    {
        var template = GetCreature(name);
        return CreateHero(name, template, template.Name, _heroFactory.CreateAttributes(template.Race), _heroFactory.CreateSkills(), template.Equipment,
            template.Race);
    }

    /// <summary>A hero as the player built it, on top of the "Hero" template: its life, sprite and any gear besides the main hand.</summary>
    public Creature CreateHero(string name, HeroDraft draft)
    {
        var template = GetCreature(name);
        var weapon = draft.Weapon ?? throw new ArgumentException("The hero draft has no weapon.", nameof(draft));
        return CreateHero(name, template, draft.TrimmedName, _heroFactory.CreateAttributes(draft.Race, draft.Attributes),
            _heroFactory.CreateSkills(draft.Skills), template.Equipment.WithMainHand(weapon), draft.Race);
    }

    private Creature CreateHero(string templateId, MonsterTemplate template, string name, StatBlock<AttributeType> attributes, StatBlock<SkillType> skills,
        EquipmentPool equipment, Race? race) =>
        new(name, attributes, skills, StatBlock<PropertyType>.Create(0, 1), equipment.CreateEquipment(_random, 1), template.Life,
            spiritPointsConfig: _spiritPoints, itemBonuses: _itemBonuses, race: race, templateId: templateId, levelConfig: _levelConfig);

    public Creature CreateCreature(CreatureTemplate reference, int level)
    {
        var template = GetCreature(reference.CreatureId ?? reference.CreatureName);
        return _monsterFactory.Create(template, level, _monsterPoints(level), reference.CreatureId ?? reference.CreatureName);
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

        return new EquipmentPool(slots, materialOf, creature.NaturalGear);
    }

    private static IReadOnlyList<EquipmentPool> ResolveExtraWeapons(CreatureDefinition creature, IReadOnlyDictionary<string, IEquipmentTemplate> gear,
        Func<IEquipmentTemplate, MaterialItem?> materialOf) =>
        (creature.ExtraWeapons ?? []).Select(extra => extra.Natural is { } natural
            ? new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>(), materialOf,
                new Dictionary<EquipmentSlot, NaturalGear> { [EquipmentSlot.MainHand] = natural })
            : new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
            {
                [EquipmentSlot.MainHand] = extra.Weapons.Select(name => ResolveItem(name, EquipmentSlot.MainHand, creature.Name, gear)).ToArray()
            }, materialOf)).ToArray();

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
    string Archetype,
    string? Race,
    float? BaseLife,
    float? VitalityLifeMultiplier,
    string? MainHandWeapon,
    SpriteDefinition? Sprite,
    IReadOnlyDictionary<AttributeType, float>? AttributeBonuses,
    IReadOnlyDictionary<SkillType, float>? SkillBonuses,
    IReadOnlyDictionary<EquipmentSlot, IReadOnlyList<string>> EquipmentPools,
    IReadOnlyList<DropDefinition> Drops,
    string Id = "",
    IReadOnlyDictionary<EquipmentSlot, NaturalGear>? NaturalGear = null,
    IReadOnlyList<CombatStrategyRule>? Strategy = null,
    IReadOnlyList<string>? PowerIds = null,
    ItemDrop? AnimaStone = null,
    IReadOnlyDictionary<PropertyType, float>? PropertyBonuses = null,
    CreatureTraits? Traits = null,
    MonsterRankProfile Rank = default,
    IReadOnlyList<ExtraWeaponDefinition>? ExtraWeapons = null,
    bool Tamable = false,
    MountTraits? Mount = null);

/// <summary>An extra weapon as the content stores it: the main-hand weapon ids it is drawn from, or a natural weapon, never both.</summary>
internal sealed record ExtraWeaponDefinition(IReadOnlyList<string> Weapons, NaturalGear? Natural);

/// <summary>A drop list entry as the content stores it: the item id, the percent chance and the units that drop.</summary>
internal sealed record DropDefinition(string Item, double Chance, int Quantity);
