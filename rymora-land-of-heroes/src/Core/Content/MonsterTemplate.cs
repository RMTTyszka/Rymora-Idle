using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Loot;

namespace RymoraLandOfHeroes.Core.Content;

public sealed class MonsterTemplate
{
    public MonsterTemplate(string name, MonsterArchetype archetype, LifeConfig life, SpriteReference sprite, EquipmentPool equipment,
        IReadOnlyDictionary<AttributeType, float>? attributeBonuses = null, IReadOnlyDictionary<SkillType, float>? skillBonuses = null,
        Race? race = null, IReadOnlyList<ItemDrop>? drops = null, IReadOnlyList<CombatStrategyRule>? strategy = null,
        IReadOnlyList<string>? powerIds = null, IReadOnlyDictionary<PropertyType, float>? propertyBonuses = null, CreatureTraits? traits = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(archetype);
        ArgumentNullException.ThrowIfNull(equipment);
        Name = name;
        Race = race;
        Archetype = archetype;
        Life = life;
        Sprite = sprite;
        Equipment = equipment;
        Drops = CaptureDrops(drops);
        Strategy = CaptureStrategy(strategy);
        PowerIds = CapturePowerIds(powerIds);
        AttributeBonuses = StatBonuses.Sum(race?.AttributeBonuses ?? StatBonuses.None<AttributeType>(),
            StatBonuses.Capture(attributeBonuses, nameof(attributeBonuses)));
        PropertyBonuses = StatBonuses.Sum(race?.PropertyBonuses ?? StatBonuses.None<PropertyType>(),
            StatBonuses.CapturePropertyBonuses(propertyBonuses, nameof(propertyBonuses)));
        if (traits is not null && !traits.IsValid())
        {
            throw new ArgumentException($"Monster {name} has an invalid innate effect or damage reaction.", nameof(traits));
        }

        Traits = CreatureTraits.Combine(race?.Traits, traits);
        SkillBonuses = StatBonuses.Sum(archetype.SkillBonuses, StatBonuses.Capture(skillBonuses, nameof(skillBonuses)));
    }

    public string Name { get; }

    /// <summary>The race of the monster, or null when it has none.</summary>
    public Race? Race { get; }

    public MonsterArchetype Archetype { get; }
    public LifeConfig Life { get; }
    public SpriteReference Sprite { get; }
    public EquipmentPool Equipment { get; }
    /// <summary>The race attribute points plus the monster's own attribute points.</summary>
    public IReadOnlyDictionary<AttributeType, float> AttributeBonuses { get; }

    /// <summary>The race property points plus the monster's own property points.</summary>
    public IReadOnlyDictionary<PropertyType, float> PropertyBonuses { get; }

    /// <summary>The innate effects and damage reactions of the race plus the monster's own.</summary>
    public CreatureTraits Traits { get; }

    /// <summary>The archetype skill points plus the monster's own skill points.</summary>
    public IReadOnlyDictionary<SkillType, float> SkillBonuses { get; }

    /// <summary>What the monster can drop when it dies. Each item appears at most once.</summary>
    public IReadOnlyList<ItemDrop> Drops { get; }

    /// <summary>The rules the monster follows in every encounter, unless the encounter overrides them.</summary>
    public IReadOnlyList<CombatStrategyRule> Strategy { get; }

    /// <summary>The powers the monster has learned. Its strategy, and an encounter's override of it, can only use these.</summary>
    public IReadOnlyList<string> PowerIds { get; }

    private static IReadOnlyList<string> CapturePowerIds(IReadOnlyList<string>? powerIds)
    {
        if (powerIds is null)
        {
            return [];
        }

        if (powerIds.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Power list cannot contain empty entries.", nameof(powerIds));
        }

        return powerIds.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static IReadOnlyList<CombatStrategyRule> CaptureStrategy(IReadOnlyList<CombatStrategyRule>? strategy)
    {
        if (strategy is null)
        {
            return [];
        }

        if (strategy.Any(rule => rule is null || !rule.IsValid()))
        {
            throw new ArgumentException("Strategy contains an invalid rule.", nameof(strategy));
        }

        return strategy.ToArray();
    }

    private static IReadOnlyList<ItemDrop> CaptureDrops(IReadOnlyList<ItemDrop>? drops)
    {
        if (drops is null)
        {
            return [];
        }

        if (drops.Any(drop => drop is null))
        {
            throw new ArgumentException("Drop list cannot contain empty entries.", nameof(drops));
        }

        if (drops.DistinctBy(drop => drop.Item.Id, StringComparer.OrdinalIgnoreCase).Count() != drops.Count)
        {
            throw new ArgumentException("Drop list cannot repeat an item.", nameof(drops));
        }

        return drops.ToArray();
    }
}
