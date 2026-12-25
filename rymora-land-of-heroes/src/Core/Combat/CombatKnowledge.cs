using System.Text.Json;
using System.Text.Json.Serialization;

namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>
/// Serializable list of what a creature knows for its combat strategy. Game configuration uses it for the
/// knowledge every new hero starts with, and saves use it to keep what each hero has learned.
/// </summary>
[JsonConverter(typeof(CombatKnowledgeDataJsonConverter))]
public sealed record CombatKnowledgeData(
    IReadOnlyList<string>? PowerIds = null,
    IReadOnlyList<CombatRuleCondition>? Conditions = null,
    IReadOnlyList<CombatRuleValue>? Values = null,
    IReadOnlyList<string>? ActivePassiveIds = null)
{
    public static CombatKnowledgeData Empty { get; } = new();

    public bool IsValid() =>
        (PowerIds ?? []).All(id => !string.IsNullOrWhiteSpace(id))
        && (ActivePassiveIds ?? []).All(id => !string.IsNullOrWhiteSpace(id))
        && (Conditions ?? []).All(Enum.IsDefined)
        && (Values ?? []).All(value => value is not null && value.IsValid());
}

/// <summary>Reads knowledge saved when the only values were life percents.</summary>
internal sealed class CombatKnowledgeDataJsonConverter : JsonConverter<CombatKnowledgeData>
{
    public override CombatKnowledgeData Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var stored = JsonSerializer.Deserialize<StoredKnowledge>(ref reader, options) ?? throw new JsonException("Invalid combat knowledge.");
        var values = (stored.Values ?? []).Concat((stored.LifePercents ?? []).Select(CombatRuleValue.Life)).ToArray();
        return new CombatKnowledgeData(stored.PowerIds, stored.Conditions, values, stored.ActivePassiveIds);
    }

    public override void Write(Utf8JsonWriter writer, CombatKnowledgeData knowledge, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, new StoredKnowledge(knowledge.PowerIds, knowledge.Conditions, knowledge.Values, knowledge.ActivePassiveIds), options);

    private sealed record StoredKnowledge(
        IReadOnlyList<string>? PowerIds = null,
        IReadOnlyList<CombatRuleCondition>? Conditions = null,
        IReadOnlyList<CombatRuleValue>? Values = null,
        IReadOnlyList<string>? ActivePassiveIds = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<int>? LifePercents = null);
}

/// <summary>
/// The powers, conditions and values a creature has learned. A strategy rule may only use what is known.
/// </summary>
public sealed class CombatKnowledge
{
    private readonly HashSet<string> _powerIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<CombatRuleCondition> _conditions = [];
    private readonly HashSet<CombatRuleValue> _values = [];
    private readonly HashSet<string> _activePassiveIds = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<string> PowerIds => _powerIds;
    public IReadOnlyCollection<CombatRuleCondition> Conditions => _conditions;
    public IReadOnlyCollection<CombatRuleValue> Values => _values;

    /// <summary>The known passive powers the creature keeps active. Which ones may be active together is decided by <see cref="Creature.ActivatePassive"/>.</summary>
    public IReadOnlyCollection<string> ActivePassiveIds => _activePassiveIds;

    /// <summary>Adds a power to what the creature knows, as it was before, such as from a save: nothing is turned on.</summary>
    public void LearnPower(string powerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(powerId);
        _powerIds.Add(powerId);
    }

    /// <summary>
    /// A creature learns a power, by being born with it or by training (Ramiro, 2026-12-25). A passive power comes active, unless
    /// the creature already keeps another active power of its category.
    /// </summary>
    public void LearnPower(string powerId, PowerCatalog powers)
    {
        ArgumentNullException.ThrowIfNull(powers);
        LearnPower(powerId);
        if (powers.Find(powerId) is { IsPassive: true } power
            && !_activePassiveIds.Any(activeId => powers.Find(activeId)?.PassiveCategory == power.PassiveCategory))
        {
            ActivatePassive(power.Id);
        }
    }

    /// <summary>Forgets a power. Returns whether the creature knew it.</summary>
    public bool UnlearnPower(string powerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(powerId);
        _activePassiveIds.Remove(powerId);
        return _powerIds.Remove(powerId);
    }

    internal bool ActivatePassive(string powerId) => KnowsPower(powerId) && _activePassiveIds.Add(powerId);

    internal bool DeactivatePassive(string powerId) => _activePassiveIds.Remove(powerId);

    public bool IsPassiveActive(string powerId) => _activePassiveIds.Contains(powerId);

    public void LearnCondition(CombatRuleCondition condition)
    {
        if (!Enum.IsDefined(condition))
        {
            throw new ArgumentOutOfRangeException(nameof(condition), "Unknown combat rule condition.");
        }

        _conditions.Add(condition);
    }

    public void LearnValue(CombatRuleValue value)
    {
        if (value is null || !value.IsValid())
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Combat rule value is invalid.");
        }

        _values.Add(value);
    }

    public void LearnAll(CombatKnowledgeData knowledge)
    {
        ArgumentNullException.ThrowIfNull(knowledge);
        foreach (var powerId in knowledge.PowerIds ?? [])
        {
            LearnPower(powerId);
        }
        foreach (var condition in knowledge.Conditions ?? [])
        {
            LearnCondition(condition);
        }
        foreach (var value in knowledge.Values ?? [])
        {
            LearnValue(value);
        }
    }

    public bool KnowsPower(string powerId) => _powerIds.Contains(powerId);

    /// <summary>Whether the power the rule uses is known, whatever its condition and value.</summary>
    public bool KnowsPower(CombatStrategyRule rule, PowerCatalog powers)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(powers);
        return KnowsPower(powers.Get(rule.Power, rule.PowerId).Id);
    }

    public bool KnowsCondition(CombatRuleCondition condition) => _conditions.Contains(condition);

    public bool KnowsValue(CombatRuleValue value) => _values.Contains(value);

    /// <summary>A condition is usable when it needs no value or at least one value of its kind is known.</summary>
    public bool CanUse(CombatRuleCondition condition) =>
        KnowsCondition(condition) && (condition.ValueKind() is not { } kind || _values.Any(value => value.Kind == kind));

    /// <summary>A valid rule is allowed when its power and condition are known, and so is its value if the condition takes one.</summary>
    public bool Allows(CombatStrategyRule rule, PowerCatalog powers)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(powers);
        return rule.IsValid()
            && powers.SupportsValue(rule.Value)
            && powers.Get(rule.Power, rule.PowerId).AllowedTargets.Contains(rule.Target)
            && KnowsPower(rule, powers)
            && KnowsCondition(rule.Condition)
            && (rule.Value is null || KnowsValue(rule.Value));
    }

    public CombatKnowledgeData ToData() => new(
        _powerIds.Order(StringComparer.OrdinalIgnoreCase).ToArray(),
        _conditions.Order().ToArray(),
        _values.OrderBy(value => value.Kind).ThenBy(value => value.Key, StringComparer.Ordinal).ToArray(),
        _activePassiveIds.Order(StringComparer.OrdinalIgnoreCase).ToArray());
}
