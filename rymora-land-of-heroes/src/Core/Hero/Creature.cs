using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Hero;

public sealed class Creature
{
    public Creature(
        string name,
        StatBlock<AttributeType> attributes,
        StatBlock<SkillType> skills,
        StatBlock<PropertyType> properties,
        Equipment equipment,
        LifeConfig lifeConfig,
        SpriteReference sprite = default,
        int level = 1,
        string? archetypeId = null)
        : this(name, attributes, skills, properties, equipment, lifeConfig, sprite, life: null, maxLife: null, id: null, level: level,
            archetypeId: archetypeId)
    {
    }

    private Creature(
        string name,
        StatBlock<AttributeType> attributes,
        StatBlock<SkillType> skills,
        StatBlock<PropertyType> properties,
        Equipment equipment,
        LifeConfig lifeConfig,
        SpriteReference sprite,
        float? life,
        float? maxLife,
        string? id,
        int level,
        string? archetypeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(level);

        Id = id ?? Guid.NewGuid().ToString("N");
        Name = name;
        Level = level;
        ArchetypeId = archetypeId;
        Attributes = attributes;
        Skills = skills;
        Properties = properties;
        Equipment = equipment;
        Sprite = sprite;
        VitalityLifeMultiplier = lifeConfig.VitalityLifeMultiplier;
        var calculatedMaxLife = lifeConfig.BaseLife + Attributes[AttributeType.Vitality].GetValue() * lifeConfig.VitalityLifeMultiplier;
        MaxLife = maxLife ?? calculatedMaxLife;
        Life = life ?? MaxLife;
    }

    public static Creature Restore(
        string name,
        StatBlock<AttributeType> attributes,
        StatBlock<SkillType> skills,
        StatBlock<PropertyType> properties,
        Equipment equipment,
        SpriteReference sprite,
        float life,
        float maxLife,
        float vitalityLifeMultiplier = 0,
        string? id = null,
        int level = 1,
        string? archetypeId = null)
    {
        if (!float.IsFinite(maxLife) || !float.IsFinite(life) || maxLife < 0 || life < 0 || life > maxLife)
        {
            throw new ArgumentOutOfRangeException(nameof(life), "Saved life must be between zero and max life.");
        }

        return new Creature(name, attributes, skills, properties, equipment, new LifeConfig(0, vitalityLifeMultiplier), sprite, life, maxLife, id, level, archetypeId);
    }

    public string Id { get; }
    public string Name { get; }
    public int Level { get; }

    /// <summary>The archetype of the monster template this creature was made from. Heroes have none.</summary>
    public string? ArchetypeId { get; }
    public float Life { get; private set; }
    public float MaxLife { get; private set; }
    public float VitalityLifeMultiplier { get; }
    public StatBlock<AttributeType> Attributes { get; }
    public StatBlock<SkillType> Skills { get; }
    public StatBlock<PropertyType> Properties { get; }
    public Equipment Equipment { get; }

    /// <summary>The items this hero carries, apart from the equipment they wear.</summary>
    public Inventory Inventory { get; } = new();

    public float CarriedWeight => Inventory.TotalWeight + Equipment.TotalWeight;
    public SpriteReference Sprite { get; }
    public bool IsAlive => Life > 0;
    public double LifePercent => (double)Life * 100 / MaxLife;

    /// <summary>The status effects acting on this creature. There is no effect system yet, so none are ever active.</summary>
    public IReadOnlyCollection<StatusEffect> ActiveEffects { get; } = [];
    public CombatKnowledge Knowledge { get; } = new();
    public IReadOnlyList<CombatStrategyRule> CombatStrategy { get; private set; } = [];

    public void SetCombatStrategy(IEnumerable<CombatStrategyRule> rules)
    {
        var strategy = rules.ToArray();
        if (strategy.Any(rule => rule is null || !rule.IsValid()))
        {
            throw new ArgumentException("Combat strategy contains an invalid rule.", nameof(rules));
        }

        CombatStrategy = Array.AsReadOnly(strategy);
    }

    internal void IncreaseMaxLifeForVitalityPoint()
    {
        MaxLife += VitalityLifeMultiplier / Attributes[AttributeType.Vitality].ValueDivisor;
    }

    public void TakeDamage(float amount)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Damage cannot be negative.");
        }

        Life = Math.Max(0, Life - amount);
    }

    public void Heal(float amount)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Heal cannot be negative.");
        }

        Life = Math.Min(MaxLife, Life + amount);
    }
}
