using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Combat;

[JsonConverter(typeof(JsonStringEnumConverter<PowerStatKind>))]
public enum PowerStatKind
{
    Attribute,
    Skill,
    Property
}

public sealed record PowerStatTerm(PowerStatKind Kind, string Stat, float Multiplier);

public sealed record PowerLifeScaling(float NeutralPercent, float Coefficient);

public sealed record PowerMaterialCost([property: JsonRequired] MaterialKind Kind, int Quantity);

[JsonConverter(typeof(JsonStringEnumConverter<PowerCategory>))]
public enum PowerCategory
{
    Technique,
    Spell
}

/// <summary>Who a power can be aimed at, whatever the strategy asks.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PowerTarget>))]
public enum PowerTarget
{
    /// <summary>The strategy chooses among the targets the power's effect allows.</summary>
    Free,

    /// <summary>The power always goes to its caster.</summary>
    Caster
}

/// <summary>
/// The kind of a passive power. A creature keeps at most one active passive power of each category. New categories are
/// added here as they are designed.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<PassiveCategory>))]
public enum PassiveCategory
{
    BattleStance
}

/// <summary>An effect a power applies to its target.</summary>
public sealed record PowerEffect(string EffectId);

public enum PowerOwnerKind
{
    Monster,
    Race
}

public sealed record PowerOwner(PowerOwnerKind Kind, string Id);

/// <param name="TestSkill">The skill the caster tests with. Required when the power deals damage or applies effects.</param>
/// <param name="TestAttribute">The attribute paired with <paramref name="TestSkill"/>.</param>
/// <param name="Resistance">The skill the target resists the power with. Without it the power tests against a difficulty instead. Required when the power deals damage.</param>
/// <param name="Target">Who the power can be aimed at.</param>
/// <param name="DamageType">What the damage of the power is made of. Required when the power deals damage.</param>
public sealed record PowerDefinition(
    string Id,
    string Name,
    CombatPower Behavior,
    float CastingTime,
    int Minimum,
    int Maximum,
    IReadOnlyList<PowerStatTerm> Terms,
    bool DivideByTargetLife = false,
    PowerLifeScaling? LifeScaling = null,
    bool IsDefault = false,
    PowerCategory Category = PowerCategory.Technique,
    SkillType? TestSkill = null,
    AttributeType? TestAttribute = null,
    SkillType? Resistance = null,
    PowerTarget Target = PowerTarget.Free,
    DamageType? DamageType = null)
{
    public const int DefaultSpiritPointCost = 20;

    [JsonIgnore]
    public PowerOwner? Owner { get; init; }

    public int SpiritPointCost { get; init; } = DefaultSpiritPointCost;

    public PowerMaterialCost? MaterialCost { get; init; }

    public bool Channeling { get; init; }

    /// <summary>
    /// The seconds of play time a creature waits, after using the power, before it can use it again; 0 for none. The wait
    /// starts when the cast begins, together with the cost.
    /// </summary>
    public float Cooldown { get; init; }

    /// <summary>
    /// Whether several heroes can know the power at once. Every other power is known by one hero at a time, counting every
    /// hero of the save.
    /// </summary>
    public bool Repeatable { get; init; }

    /// <summary>A power with no casting time lands the moment it is used.</summary>
    [JsonIgnore]
    public bool IsInstant => CastingTime == 0;

    /// <summary>
    /// The type of bonus the effects this power applies give (see <see cref="Effects.BonusType"/>); the power decides it, not the
    /// effect. Null while not chosen. A passive power has none: its effect is always Innate.
    /// </summary>
    public BonusType? BonusType { get; init; }

    /// <summary>The category of a passive power (<see cref="CombatPower.Passive"/>); null for every other power.</summary>
    public PassiveCategory? PassiveCategory { get; init; }

    /// <summary>A passive power is never cast: its single effect stays on the bearer through the combat while the power is active.</summary>
    [JsonIgnore]
    public bool IsPassive => Behavior == CombatPower.Passive;

    /// <summary>The skills a power can be resisted with.</summary>
    public static IReadOnlyList<SkillType> Resistances { get; } =
        [SkillType.ResistSpells, SkillType.Reflex, SkillType.Military, SkillType.Vigor, SkillType.Awareness];

    /// <summary>What the power applies to its target besides its damage or healing.</summary>
    public IReadOnlyList<PowerEffect> Effects { get; init; } = [];

    /// <summary>Damage and effects need the caster to pass a test; a plain heal and a passive power do not.</summary>
    public bool NeedsTest => !IsPassive && (Behavior.DealsDamage() || Effects.Count > 0);

    /// <summary>False for a power saved before the test existed, which has no test skill and attribute to roll.</summary>
    public bool IsComplete => !NeedsTest || (TestSkill is not null && TestAttribute is not null);

    /// <summary>Who a strategy rule can aim the power at: what its effect allows, narrowed to the caster when the power is caster-only.</summary>
    public IReadOnlyList<CombatRuleTarget> AllowedTargets => Target == PowerTarget.Caster
        ? Behavior.AllowedTargets().Where(target => target == CombatRuleTarget.Self).ToArray()
        : Behavior.AllowedTargets();
}

public sealed class PowerCatalog
{
    private readonly Dictionary<string, PowerDefinition> _powers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<CombatPower, string> _defaults = new();

    public PowerCatalog(IEnumerable<PowerDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        foreach (var definition in definitions)
        {
            Validate(definition);
            var snapshot = definition with { Terms = Array.AsReadOnly(definition.Terms.ToArray()), Effects = Array.AsReadOnly(definition.Effects.ToArray()) };
            if (!_powers.TryAdd(snapshot.Id, snapshot))
            {
                throw new ArgumentException($"Duplicate power id: {snapshot.Id}.", nameof(definitions));
            }
            if (snapshot.IsDefault && !_defaults.TryAdd(snapshot.Behavior, snapshot.Id))
                throw new ArgumentException($"Multiple default powers for {snapshot.Behavior}.", nameof(definitions));
        }
    }

    public IReadOnlyCollection<PowerDefinition> All => _powers.Values;

    public bool Contains(string id) => _powers.ContainsKey(id);

    public PowerDefinition? Find(string id) => _powers.GetValueOrDefault(id);

    public bool IsSharedPower(string id) => Find(id) is { Owner: null };

    /// <summary>Whether only one hero at a time can know the power: every power but a repeatable one.</summary>
    public bool IsKnownByOneHero(string id) => Find(id) is not { Repeatable: true };

    public bool CanMonsterUse(string powerId, string monsterId, string? raceId) =>
        Find(powerId) switch
        {
            { Owner: null } => true,
            { Owner: { Kind: PowerOwnerKind.Monster } owner } => StringComparer.OrdinalIgnoreCase.Equals(owner.Id, monsterId),
            { Owner: { Kind: PowerOwnerKind.Race } owner } => StringComparer.OrdinalIgnoreCase.Equals(owner.Id, raceId),
            _ => false
        };

    public PowerDefinition Get(CombatPower behavior, string? id = null) =>
        TryGet(behavior, id, out var definition)
            ? definition
            : throw new InvalidOperationException($"Power {id ?? behavior.ToString()} is missing or has an incompatible effect.");

    internal PowerDefinition Get(CombatPowerCast cast) => Get(cast.Power, cast.PowerId);

    public bool SupportsValue(CombatRuleValue? value) => value is not { Kind: CombatValueKind.Power }
        || value == CombatRuleValue.AnyPower || (value.Key is not null && Find(value.Key) is { Owner: null, IsPassive: false });

    /// <summary>Whether the power exists with the given effect. Without an id it is the default power of that effect.</summary>
    public bool TryGet(CombatPower behavior, string? id, [NotNullWhen(true)] out PowerDefinition? definition)
    {
        var key = id ?? _defaults.GetValueOrDefault(behavior, behavior.ToString());
        return _powers.TryGetValue(key, out definition) && definition.Behavior == behavior
            && (id is not null || definition.Owner is null);
    }

    public static void Validate(PowerDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (string.IsNullOrWhiteSpace(definition.Id) || definition.Id == CombatRuleValue.AnyPower.Key
            || string.IsNullOrWhiteSpace(definition.Name)
            || !Enum.IsDefined(definition.Behavior) || !float.IsFinite(definition.CastingTime)
            || (!definition.IsPassive && definition.CastingTime < 0)
            || !float.IsFinite(definition.Cooldown) || definition.Cooldown < 0
            || definition.SpiritPointCost < 0 || (definition.Behavior == CombatPower.Meditate && definition.SpiritPointCost != 0)
            || (definition.MaterialCost is { } cost && (!Enum.IsDefined(cost.Kind) || cost.Quantity <= 0))
            || definition.Minimum < 0 || definition.Maximum < definition.Minimum
            || definition.Terms is null || definition.Effects is null
            || definition.Owner is { } owner && (definition.IsDefault || !Enum.IsDefined(owner.Kind) || string.IsNullOrWhiteSpace(owner.Id)))
        {
            throw new ArgumentException($"Power {definition.Id} has invalid data.", nameof(definition));
        }
        ValidateTest(definition);
        if (definition.LifeScaling is { } scaling
            && (!float.IsFinite(scaling.NeutralPercent) || scaling.NeutralPercent is < 0 or > 100
                || !float.IsFinite(scaling.Coefficient)))
        {
            throw new ArgumentException($"Power {definition.Id} has invalid target life scaling.", nameof(definition));
        }
        foreach (var term in definition.Terms)
        {
            var validStat = term is not null && float.IsFinite(term.Multiplier) && term.Kind switch
            {
                PowerStatKind.Attribute => Enum.TryParse<AttributeType>(term.Stat, true, out var attribute) && Enum.IsDefined(attribute),
                PowerStatKind.Skill => Enum.TryParse<SkillType>(term.Stat, true, out var skill) && Enum.IsDefined(skill),
                PowerStatKind.Property => Enum.TryParse<PropertyType>(term.Stat, true, out var property) && Enum.IsDefined(property),
                _ => false
            };
            if (!validStat)
            {
                throw new ArgumentException($"Power {definition.Id} has an invalid stat contribution.", nameof(definition));
            }
        }
    }

    private static void ValidateTest(PowerDefinition definition)
    {
        var validEffects = definition.Effects.All(effect => effect is not null && !string.IsNullOrWhiteSpace(effect.EffectId));
        var validTest = !definition.NeedsTest
            || (definition.TestSkill is { } skill && Enum.IsDefined(skill)
                && definition.TestAttribute is { } attribute && Enum.IsDefined(attribute));
        var validResistance = definition.Resistance is { } resistance
            ? PowerDefinition.Resistances.Contains(resistance)
            : !definition.Behavior.DealsDamage();
        var validTarget = Enum.IsDefined(definition.Target) && (definition.IsPassive || definition.AllowedTargets.Count > 0);
        var validDamageType = definition.DamageType is { } type ? Enum.IsDefined(type) : !definition.Behavior.DealsDamage();
        if (!Enum.IsDefined(definition.Category) || !validEffects || !validTest || !validResistance || !validTarget || !validDamageType
            || (definition.Behavior == CombatPower.ApplyEffects && definition.Effects.Count == 0)
            || !HasValidPassiveCategory(definition) || !HasValidBonusType(definition))
        {
            throw new ArgumentException($"Power {definition.Id} has an invalid test or effects.", nameof(definition));
        }
    }

    /// <summary>A passive power has a category and exactly one effect; no other power has a passive category.</summary>
    private static bool HasValidPassiveCategory(PowerDefinition definition) => definition.IsPassive
        ? definition.PassiveCategory is { } category && Enum.IsDefined(category) && definition.Effects.Count == 1
        : definition.PassiveCategory is null;

    private static bool HasValidBonusType(PowerDefinition definition) =>
        definition.BonusType is not { } type || (!definition.IsPassive && Enum.IsDefined(type));

    /// <summary>Checks that every effect a power applies exists.</summary>
    public void ValidateEffects(EffectCatalog effects)
    {
        ArgumentNullException.ThrowIfNull(effects);
        foreach (var power in _powers.Values.Where(power => power.Effects.Any(entry => effects.Find(entry.EffectId) is null)))
        {
            throw new InvalidOperationException($"Power {power.Name} applies an unknown effect.");
        }
    }

    public static PowerCatalog Default { get; } = new([
        new("Heal", "Heal", CombatPower.Heal, 6, 5, 15,
        [
            new(PowerStatKind.Attribute, "Wisdom", 2),
            new(PowerStatKind.Skill, "Healing", 2),
            new(PowerStatKind.Skill, "Magery", 2)
        ], Category: PowerCategory.Spell),
        new("GoblinPunch", "Goblin Punch", CombatPower.GoblinPunch, 6, 7, 22,
        [
            new(PowerStatKind.Attribute, "Strength", 1),
            new(PowerStatKind.Skill, "Wrestling", 1),
            new(PowerStatKind.Attribute, "Vitality", 1),
            new(PowerStatKind.Property, "SpecialPower", 1)
        ], LifeScaling: new(50, 1), TestSkill: SkillType.Wrestling, TestAttribute: AttributeType.Strength, Resistance: SkillType.Military,
            DamageType: DamageType.Smashing),
        new("Meditate", "Meditate", CombatPower.Meditate, 1, 0, 0,
            [new(PowerStatKind.Skill, nameof(SkillType.SpiritSpeaking), 1)]) { SpiritPointCost = 0, Channeling = true }
    ]);
}
