namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>
/// Serializable list of what a creature knows for its combat strategy. Game configuration uses it for the
/// knowledge every new hero starts with, and saves use it to keep what each hero has learned.
/// </summary>
public sealed record CombatKnowledgeData(
    IReadOnlyList<string>? PowerIds = null,
    IReadOnlyList<CombatRuleCondition>? Conditions = null,
    IReadOnlyList<int>? LifePercents = null)
{
    public static CombatKnowledgeData Empty { get; } = new();

    public bool IsValid() =>
        (PowerIds ?? []).All(id => !string.IsNullOrWhiteSpace(id))
        && (Conditions ?? []).All(Enum.IsDefined)
        && (LifePercents ?? []).All(CombatKnowledge.IsValidLifePercent);
}

/// <summary>
/// The powers, conditions and values a creature has learned. A strategy rule may only use what is known.
/// </summary>
public sealed class CombatKnowledge
{
    private readonly HashSet<string> _powerIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<CombatRuleCondition> _conditions = [];
    private readonly HashSet<int> _lifePercents = [];

    public IReadOnlyCollection<string> PowerIds => _powerIds;
    public IReadOnlyCollection<CombatRuleCondition> Conditions => _conditions;
    public IReadOnlyCollection<int> LifePercents => _lifePercents;

    public static bool IsValidLifePercent(int lifePercent) => lifePercent is >= 0 and <= 100;

    public void LearnPower(string powerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(powerId);
        _powerIds.Add(powerId);
    }

    public void LearnCondition(CombatRuleCondition condition)
    {
        if (!Enum.IsDefined(condition))
        {
            throw new ArgumentOutOfRangeException(nameof(condition), "Unknown combat rule condition.");
        }

        _conditions.Add(condition);
    }

    public void LearnLifePercent(int lifePercent)
    {
        if (!IsValidLifePercent(lifePercent))
        {
            throw new ArgumentOutOfRangeException(nameof(lifePercent), "Life percent must be between 0 and 100.");
        }

        _lifePercents.Add(lifePercent);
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
        foreach (var lifePercent in knowledge.LifePercents ?? [])
        {
            LearnLifePercent(lifePercent);
        }
    }

    public bool KnowsPower(string powerId) => _powerIds.Contains(powerId);

    public bool KnowsCondition(CombatRuleCondition condition) => _conditions.Contains(condition);

    public bool KnowsLifePercent(int lifePercent) => _lifePercents.Contains(lifePercent);

    /// <summary>"Always" ignores the life value, so only conditions that compare life require a known value.</summary>
    public bool Allows(CombatStrategyRule rule, PowerCatalog powers)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(powers);
        return KnowsPower(powers.Get(rule.Power, rule.PowerId).Id)
            && KnowsCondition(rule.Condition)
            && (!rule.Condition.UsesLifePercent() || KnowsLifePercent(rule.LifePercent));
    }

    public CombatKnowledgeData ToData() => new(
        _powerIds.Order(StringComparer.OrdinalIgnoreCase).ToArray(),
        _conditions.Order().ToArray(),
        _lifePercents.Order().ToArray());
}
