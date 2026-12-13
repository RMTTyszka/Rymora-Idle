using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Hero;

public sealed class Creature
{
    /// <summary>A Vitality penalty can take the maximum life down to this and no further, so it never kills by itself.</summary>
    private const float MinimumPenalizedMaxLife = 1;
    private const int BaseSpiritPoints = 50;
    private const int SpiritPointsPerIntuitionModifier = 10;
    internal const double PassiveSpiritRecoveryInterval = 10;

    private readonly HashSet<string> _knownPlaceIds = new(StringComparer.OrdinalIgnoreCase);
    private float _baseMaxLife;
    private float _maxLifeBonus;
    private int _spiritPoints;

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
        : this(name, attributes, skills, properties, equipment, lifeConfig, sprite, life: null, maxLife: null, maxLifeBonus: 0, id: null, level: level,
            archetypeId: archetypeId, spiritPoints: null, passiveSpiritRecoverySeconds: 0)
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
        float maxLifeBonus,
        string? id,
        int level,
        string? archetypeId,
        int? spiritPoints,
        double passiveSpiritRecoverySeconds)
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
        _baseMaxLife = maxLife ?? calculatedMaxLife;
        _maxLifeBonus = maxLifeBonus;
        Life = life ?? MaxLife;
        _spiritPoints = Math.Min(spiritPoints ?? MaxSpiritPoints, MaxSpiritPoints);
        PassiveSpiritRecoverySeconds = passiveSpiritRecoverySeconds;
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
        string? archetypeId = null,
        float maxLifeBonus = 0,
        int? spiritPoints = null,
        double passiveSpiritRecoverySeconds = 0)
    {
        if (!float.IsFinite(maxLife) || !float.IsFinite(maxLifeBonus) || !float.IsFinite(life) || maxLife < 0 || life < 0
            || life > MaxLifeFor(maxLife, maxLifeBonus))
        {
            throw new ArgumentOutOfRangeException(nameof(life), "Saved life must be between zero and max life.");
        }

        if (spiritPoints is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(spiritPoints), "Saved Spirit Points cannot be negative.");
        }

        if (!double.IsFinite(passiveSpiritRecoverySeconds) || passiveSpiritRecoverySeconds is < 0 or >= PassiveSpiritRecoveryInterval)
        {
            throw new ArgumentOutOfRangeException(nameof(passiveSpiritRecoverySeconds));
        }

        return new Creature(name, attributes, skills, properties, equipment, new LifeConfig(0, vitalityLifeMultiplier),
            sprite, life, maxLife, maxLifeBonus, id, level, archetypeId, spiritPoints, passiveSpiritRecoverySeconds);
    }

    public string Id { get; }
    public string Name { get; }
    public int Level { get; }

    /// <summary>The archetype of the monster template this creature was made from. Heroes have none.</summary>
    public string? ArchetypeId { get; }
    public float Life { get; private set; }

    /// <summary>The maximum life, including what the Vitality of the active effects adds to it for as long as they last.</summary>
    public float MaxLife => MaxLifeFor(_baseMaxLife, _maxLifeBonus);

    /// <summary>The maximum life without the effects, the one that is saved and that grows with Vitality.</summary>
    public float BaseMaxLife => _baseMaxLife;

    /// <summary>What the Vitality of the active effects adds to the maximum life right now.</summary>
    public float MaxLifeBonus => _maxLifeBonus;
    public float VitalityLifeMultiplier { get; }
    public int SpiritPoints => Math.Min(_spiritPoints, MaxSpiritPoints);
    public int MaxSpiritPoints => Math.Max(0, int.CreateSaturating(
        BaseSpiritPoints + SpiritPointsPerIntuitionModifier * Math.Truncate(Attributes[AttributeType.Intuition].GetValue())));
    internal double PassiveSpiritRecoverySeconds { get; private set; }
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

    public CombatKnowledge Knowledge { get; } = new();
    public IReadOnlyList<CombatStrategyRule> CombatStrategy { get; private set; } = [];
    internal IReadOnlyCollection<string> KnownPlaceIds => _knownPlaceIds;

    internal void LearnPlaces(IEnumerable<string> placeIds) => _knownPlaceIds.UnionWith(placeIds);
    internal bool KnowsPlace(string placeId) => _knownPlaceIds.Contains(placeId);

    public void SetCombatStrategy(IEnumerable<CombatStrategyRule> rules)
    {
        var strategy = rules.ToArray();
        if (strategy.Any(rule => rule is null || !rule.IsValid()))
        {
            throw new ArgumentException("Combat strategy contains an invalid rule.", nameof(rules));
        }

        CombatStrategy = Array.AsReadOnly(strategy);
    }

    /// <summary>
    /// Forgets a power. Every strategy rule that used it goes too, because a strategy is built only from what the
    /// creature knows. Returns whether the creature knew the power.
    /// </summary>
    public bool UnlearnPower(string powerId, PowerCatalog powers)
    {
        ArgumentNullException.ThrowIfNull(powers);
        if (!Knowledge.UnlearnPower(powerId))
        {
            return false;
        }

        CombatStrategy = Array.AsReadOnly(CombatStrategy.Where(rule => Knowledge.Allows(rule, powers)).ToArray());
        return true;
    }

    internal void IncreaseMaxLifeForVitalityPoint()
    {
        _baseMaxLife += VitalityLifeMultiplier / Attributes[AttributeType.Vitality].ValueDivisor;
    }

    private static float MaxLifeFor(float baseMaxLife, float bonus) => bonus < 0
        ? Math.Max(Math.Min(baseMaxLife, MinimumPenalizedMaxLife), baseMaxLife + bonus)
        : baseMaxLife + bonus;

    /// <summary>
    /// What the Vitality of the active effects adds to the maximum life, as many points of Vitality as it would take to
    /// grow it. The life itself does not change, unless it no longer fits under the new maximum.
    /// </summary>
    internal void SetMaxLifeBonus(float vitalityPoints)
    {
        _maxLifeBonus = vitalityPoints / Attributes[AttributeType.Vitality].ValueDivisor * VitalityLifeMultiplier;
        Life = Math.Min(Life, MaxLife);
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

    internal bool TrySpendSpiritPoints(int cost)
    {
        var current = SpiritPoints;
        if (cost > current)
        {
            return false;
        }

        _spiritPoints = current - cost;
        return true;
    }

    internal int RecoverSpiritPoints(int amount)
    {
        var current = SpiritPoints;
        var recovered = Math.Min(amount, MaxSpiritPoints - current);
        _spiritPoints = current + recovered;
        if (_spiritPoints == MaxSpiritPoints)
        {
            PassiveSpiritRecoverySeconds = 0;
        }
        return recovered;
    }

    internal void AdvancePassiveSpiritRecovery(float deltaTime)
    {
        if (!IsAlive || SpiritPoints >= MaxSpiritPoints)
        {
            return;
        }

        const double tolerance = 0.000001;
        var elapsed = PassiveSpiritRecoverySeconds + deltaTime + tolerance;
        var cycles = Math.Floor(elapsed / PassiveSpiritRecoveryInterval);
        PassiveSpiritRecoverySeconds = Math.Max(0, elapsed % PassiveSpiritRecoveryInterval - tolerance);
        RecoverSpiritPoints(int.CreateSaturating(cycles));
    }
}
