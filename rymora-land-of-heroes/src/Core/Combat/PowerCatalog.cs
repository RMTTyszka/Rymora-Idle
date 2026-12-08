using System.Text.Json.Serialization;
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

[JsonConverter(typeof(JsonStringEnumConverter<PowerCategory>))]
public enum PowerCategory
{
    Technique,
    Spell
}

/// <summary>An effect a power applies to its target, at the tier the power sets.</summary>
public sealed record PowerEffect(string EffectId, int Tier);

/// <param name="TestSkill">The skill the caster tests with. Required when the power deals damage or applies effects.</param>
/// <param name="TestAttribute">The attribute paired with <paramref name="TestSkill"/>.</param>
/// <param name="Resistance">The skill a technique is resisted with. Spells are always resisted with Resist spells.</param>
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
    SkillType? Resistance = null)
{
    /// <summary>The skills a technique can be resisted with.</summary>
    public static IReadOnlyList<SkillType> TechniqueResistances { get; } =
        [SkillType.Reflex, SkillType.Military, SkillType.Vigor, SkillType.Awareness];

    /// <summary>What the power applies to its target besides its damage or healing.</summary>
    public IReadOnlyList<PowerEffect> Effects { get; init; } = [];

    /// <summary>Damage and effects need the caster to pass a test; a plain heal does not.</summary>
    public bool NeedsTest => Behavior.DealsDamage() || Effects.Count > 0;

    /// <summary>False for a power saved before the test existed, which has no test skill and attribute to roll.</summary>
    public bool IsComplete => !NeedsTest || (TestSkill is not null && TestAttribute is not null);

    public SkillType ResistanceSkill => Category == PowerCategory.Spell
        ? SkillType.ResistSpells
        : Resistance ?? throw new InvalidOperationException($"Technique {Name} has no resistance.");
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

    public PowerDefinition Get(CombatPower behavior, string? id = null)
    {
        var key = id ?? _defaults.GetValueOrDefault(behavior, behavior.ToString());
        if (!_powers.TryGetValue(key, out var definition) || definition.Behavior != behavior)
        {
            throw new InvalidOperationException($"Power {key} is missing or has an incompatible effect.");
        }
        return definition;
    }

    public static void Validate(PowerDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (string.IsNullOrWhiteSpace(definition.Id) || string.IsNullOrWhiteSpace(definition.Name)
            || !Enum.IsDefined(definition.Behavior) || !float.IsFinite(definition.CastingTime) || definition.CastingTime <= 0
            || definition.Minimum < 0 || definition.Maximum < definition.Minimum || definition.Terms is null || definition.Effects is null)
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
        var validEffects = definition.Effects.All(effect => effect is not null && !string.IsNullOrWhiteSpace(effect.EffectId)
                && effect.Tier is >= 1 and <= EffectDefinition.MaxTiers);
        var validTest = !definition.NeedsTest
            || (definition.TestSkill is { } skill && Enum.IsDefined(skill)
                && definition.TestAttribute is { } attribute && Enum.IsDefined(attribute));
        var needsResistance = definition.Category == PowerCategory.Technique && definition.Behavior.DealsDamage();
        var validResistance = definition.Resistance is { } resistance
            ? PowerDefinition.TechniqueResistances.Contains(resistance)
            : !needsResistance;
        if (!Enum.IsDefined(definition.Category) || !validEffects || !validTest || !validResistance
            || (definition.Behavior == CombatPower.ApplyEffects && definition.Effects.Count == 0))
        {
            throw new ArgumentException($"Power {definition.Id} has an invalid test or effects.", nameof(definition));
        }
    }

    /// <summary>Checks that every effect a power applies exists with that tier, and that a technique with a harmful one has its resistance.</summary>
    public void ValidateEffects(EffectCatalog effects)
    {
        ArgumentNullException.ThrowIfNull(effects);
        foreach (var power in _powers.Values)
        {
            var applied = power.Effects.Select(entry => (Entry: entry, Definition: effects.Find(entry.EffectId))).ToArray();
            if (applied.Any(effect => effect.Definition is null || !effect.Definition.HasTier(effect.Entry.Tier)))
            {
                throw new InvalidOperationException($"Power {power.Name} applies an unknown effect or tier.");
            }

            var harmful = applied.Any(effect => effect.Definition!.Nature == EffectNature.Harmful);
            if (harmful && power.Category == PowerCategory.Technique && power.Resistance is null)
            {
                throw new InvalidOperationException($"Technique {power.Name} applies a harmful effect and needs a resistance.");
            }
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
            new(PowerStatKind.Property, "PowerDamage", 1)
        ], LifeScaling: new(50, 1), TestSkill: SkillType.Wrestling, TestAttribute: AttributeType.Strength, Resistance: SkillType.Military)
    ]);
}
