using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.Combat;

namespace RymoraLandOfHeroes.Core.Training;

[JsonConverter(typeof(JsonStringEnumConverter<TechniqueKind>))]
public enum TechniqueKind
{
    Power,
    Condition,
    Value
}

/// <summary>
/// One thing a master teaches: a power, a condition or a value. The hero pays <see cref="Price"/> coins and trains
/// for <see cref="TrainingSeconds"/> to add it to their knowledge.
/// </summary>
public sealed record TechniqueDefinition(
    string Id,
    TechniqueKind Kind,
    long Price,
    float TrainingSeconds,
    string? PowerId = null,
    CombatRuleCondition? Condition = null,
    CombatRuleValue? Value = null)
{
    public bool IsValid() => !string.IsNullOrWhiteSpace(Id) && Price >= 0
        && float.IsFinite(TrainingSeconds) && TrainingSeconds > 0
        && Kind switch
        {
            TechniqueKind.Power => !string.IsNullOrWhiteSpace(PowerId) && Condition is null && Value is null,
            TechniqueKind.Condition => Condition is { } condition && Enum.IsDefined(condition) && PowerId is null && Value is null,
            TechniqueKind.Value => Value is { } value && value.IsValid() && PowerId is null && Condition is null,
            _ => false
        };

    public bool IsKnownBy(CombatKnowledge knowledge) => Kind switch
    {
        TechniqueKind.Power => knowledge.KnowsPower(PowerId!),
        TechniqueKind.Condition => knowledge.KnowsCondition(Condition!.Value),
        TechniqueKind.Value => knowledge.KnowsValue(Value!),
        _ => throw new InvalidOperationException($"Technique {Id} has an unknown kind.")
    };

    public void TeachTo(CombatKnowledge knowledge, PowerCatalog powers)
    {
        switch (Kind)
        {
            case TechniqueKind.Power:
                knowledge.LearnPower(PowerId!, powers);
                break;
            case TechniqueKind.Condition:
                knowledge.LearnCondition(Condition!.Value);
                break;
            case TechniqueKind.Value:
                knowledge.LearnValue(Value!);
                break;
            default:
                throw new InvalidOperationException($"Technique {Id} has an unknown kind.");
        }
    }
}

/// <summary>A master lives in one place and offers the techniques registered for them there.</summary>
public sealed record MasterDefinition(string Id, string Name, IReadOnlyList<TechniqueDefinition> Techniques)
{
    public TechniqueDefinition? FindTechnique(string techniqueId) =>
        Techniques.FirstOrDefault(technique => string.Equals(technique.Id, techniqueId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Checks the master and every technique, including that taught powers and values exist in their catalogs.</summary>
    public void Validate(PowerCatalog powers, CombatValueCatalog values)
    {
        if (string.IsNullOrWhiteSpace(Id) || string.IsNullOrWhiteSpace(Name) || Techniques is null)
        {
            throw new InvalidOperationException($"Master {Id} has invalid data.");
        }

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var technique in Techniques)
        {
            if (technique is null || !technique.IsValid() || !ids.Add(technique.Id))
            {
                throw new InvalidOperationException($"Master {Name} has an invalid or duplicated technique.");
            }
            if (technique.PowerId is { } powerId && !powers.IsSharedPower(powerId))
            {
                throw new InvalidOperationException($"Master {Name} can teach only shared powers: {powerId}.");
            }
            if (technique.Value is { } value && !values.Contains(value))
            {
                throw new InvalidOperationException($"Master {Name} teaches an unknown value: {value.Key}.");
            }
        }
    }
}

/// <summary>Rules that involve several masters at once.</summary>
public static class MasterRules
{
    /// <summary>A power is taught by one master only, so that a single hero can have it and one place offers it.</summary>
    public static void ValidateDistinctPowers(IEnumerable<MasterDefinition> masters)
    {
        ArgumentNullException.ThrowIfNull(masters);
        var teachers = new Dictionary<string, MasterDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var master in masters)
        {
            foreach (var powerId in master.Techniques.Select(technique => technique.PowerId).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!teachers.TryAdd(powerId, master))
                {
                    throw new InvalidOperationException(
                        $"Power {powerId} is taught by two masters: {teachers[powerId].Name} and {master.Name}.");
                }
            }
        }
    }
}

/// <summary>A paid lesson in progress: who teaches, what is taught and which hero learns it.</summary>
public sealed record TrainingLesson(string MasterId, string MasterName, TechniqueDefinition Technique, string HeroId);
