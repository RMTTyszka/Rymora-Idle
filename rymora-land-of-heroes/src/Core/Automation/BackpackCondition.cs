namespace RymoraLandOfHeroes.Core.Automation;

public enum BackpackConditionKind
{
    LevelAbove,
    LevelBelow,

    /// <summary>The weight of the whole stack, not of one unit.</summary>
    WeightAbove,
    WeightBelow,

    /// <summary>More units than the value; only the units above it are thrown away.</summary>
    UnitsAbove
}

/// <summary>One thing a stack must satisfy to be thrown away by emptying the backpack.</summary>
public sealed record BackpackCondition
{
    public BackpackCondition(BackpackConditionKind kind, float value)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), "Unknown backpack condition.");
        }

        if (!float.IsFinite(value) || value < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "A backpack condition value must be finite and non-negative.");
        }

        Kind = kind;
        Value = value;
    }

    public BackpackConditionKind Kind { get; }
    public float Value { get; }
}
