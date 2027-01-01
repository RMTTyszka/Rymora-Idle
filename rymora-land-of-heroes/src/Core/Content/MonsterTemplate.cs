using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Loot;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.Core.Content;

public sealed class MonsterTemplate
{
    public MonsterTemplate(string name, MonsterArchetype archetype, LifeConfig life, SpriteDefinition? sprite, EquipmentPool equipment,
        IReadOnlyDictionary<AttributeType, float>? attributeBonuses = null, IReadOnlyDictionary<SkillType, float>? skillBonuses = null,
        Race? race = null, IReadOnlyList<ItemDrop>? drops = null, IReadOnlyList<CombatStrategyRule>? strategy = null,
        IReadOnlyList<string>? powerIds = null, IReadOnlyDictionary<PropertyType, float>? propertyBonuses = null, CreatureTraits? traits = null,
        MonsterRankProfile rank = default, IReadOnlyList<EquipmentPool>? extraWeapons = null, bool tamable = false,
        MountTraits? mount = null, IReadOnlyList<MaterialItem>? stableMaterials = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(archetype);
        ArgumentNullException.ThrowIfNull(equipment);
        Name = name;
        Tamable = tamable;
        StableMaterials = stableMaterials is null ? [] : [.. stableMaterials];
        Mount = mount is null || mount.IsValid ? mount
            : throw new ArgumentException($"Monster {name} has an invalid mount speed.", nameof(mount));
        Rank = rank;
        ExtraWeapons = CaptureExtraWeapons(name, rank, extraWeapons);
        Race = race;
        Archetype = archetype;
        Life = life;
        Sprite = sprite;
        Equipment = equipment;
        Drops = CaptureDrops(drops);
        Strategy = CaptureStrategy(strategy);
        PowerIds = CapturePowerIds(powerIds);
        OwnAttributeBonuses = StatBonuses.Capture(attributeBonuses, nameof(attributeBonuses));
        AttributeBonuses = StatBonuses.Sum(race?.AttributeBonuses ?? StatBonuses.None<AttributeType>(), OwnAttributeBonuses);
        InnatePropertyBonuses = StatBonuses.Sum(archetype.PropertyBonuses,
            StatBonuses.CapturePropertyBonuses(propertyBonuses, nameof(propertyBonuses)));
        PropertyBonuses = StatBonuses.Sum(race?.PropertyBonuses ?? StatBonuses.None<PropertyType>(), InnatePropertyBonuses);
        if (traits is not null && !traits.IsValid())
        {
            throw new ArgumentException($"Monster {name} has an invalid innate effect or damage reaction.", nameof(traits));
        }

        OwnTraits = traits ?? CreatureTraits.None;
        Traits = CreatureTraits.Combine(race?.Traits, OwnTraits);
        SkillBonuses = StatBonuses.Sum(archetype.SkillBonuses, StatBonuses.Capture(skillBonuses, nameof(skillBonuses)));
    }

    public string Name { get; }

    /// <summary>Whether a hero can tame this creature, once a terrain lists it as tamable.</summary>
    public bool Tamable { get; }

    /// <summary>What the creature gives as a mount, or null when it can't be one. A tamed mount is a hero's mount, not a fighter.</summary>
    public MountTraits? Mount { get; }

    public bool IsMountable => Mount is not null;

    /// <summary>The materials the creature gives while it is kept at a house with a stable (Ramiro, 2027-01-01); none when it gives nothing.</summary>
    public IReadOnlyList<MaterialItem> StableMaterials { get; }

    /// <summary>The rank of the monster and what makes up for its damage.</summary>
    public MonsterRankProfile Rank { get; }

    /// <summary>One pool per extra main-hand weapon, each holding only a main-hand weapon. Empty unless the rank has extra weapons.</summary>
    public IReadOnlyList<EquipmentPool> ExtraWeapons { get; }

    /// <summary>The race of the monster, or null when it has none.</summary>
    public Race? Race { get; }

    public MonsterArchetype Archetype { get; }
    public LifeConfig Life { get; }
    /// <summary>The image of the monster, or null when it has none. Read from the catalog; creatures and saves never copy it.</summary>
    public SpriteDefinition? Sprite { get; }
    public EquipmentPool Equipment { get; }
    /// <summary>The race attribute points plus the monster's own attribute points.</summary>
    public IReadOnlyDictionary<AttributeType, float> AttributeBonuses { get; }

    /// <summary>The monster's own attribute points, apart from its race's, which the creature reads from the race every time.</summary>
    public IReadOnlyDictionary<AttributeType, float> OwnAttributeBonuses { get; }

    /// <summary>The archetype property points plus the monster's own property points, apart from its race's.</summary>
    public IReadOnlyDictionary<PropertyType, float> InnatePropertyBonuses { get; }

    /// <summary>The monster's own innate effects and damage reactions, apart from its race's.</summary>
    public CreatureTraits OwnTraits { get; }

    /// <summary>The race property points plus the archetype and the monster's own property points.</summary>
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

    private static IReadOnlyList<EquipmentPool> CaptureExtraWeapons(string name, MonsterRankProfile rank, IReadOnlyList<EquipmentPool>? extraWeapons)
    {
        if (!rank.IsValid)
        {
            throw new ArgumentException($"Monster {name} has abilities its rank cannot have.", nameof(rank));
        }

        var weapons = extraWeapons ?? [];
        if (weapons.Count != rank.ExtraWeaponCount || weapons.Any(weapon => weapon is null || !weapon.HasMainHand))
        {
            throw new ArgumentException($"Monster {name} needs exactly {rank.ExtraWeaponCount} extra weapons.", nameof(extraWeapons));
        }

        return weapons.ToArray();
    }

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
