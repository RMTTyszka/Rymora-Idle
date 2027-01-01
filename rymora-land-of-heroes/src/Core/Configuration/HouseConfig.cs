using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>
/// Building a house (Ramiro, 2027-01-01): how long one construction test takes (10 seconds) and how much progress a unit of
/// each material is worth, set by how long it takes to gather (plank 50, ingot 125, herb 37.5).
/// </summary>
public sealed record HouseConfig(float TestSeconds, HouseUnitWorth UnitWorth)
{
    public static HouseConfig Default { get; } = new(10, new HouseUnitWorth(50, 125, 37.5f));

    public bool IsValid() => float.IsFinite(TestSeconds) && TestSeconds > 0 && UnitWorth?.IsValid() == true;

    public float UnitWorthOf(MaterialKind kind) => kind switch
    {
        MaterialKind.Plank => UnitWorth.Plank,
        MaterialKind.Ingot => UnitWorth.Ingot,
        MaterialKind.Herb => UnitWorth.Herb,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No house part is built from this material.")
    };
}

public sealed record HouseUnitWorth(float Plank, float Ingot, float Herb)
{
    public bool IsValid() => IsPositive(Plank) && IsPositive(Ingot) && IsPositive(Herb);

    private static bool IsPositive(float value) => float.IsFinite(value) && value > 0;
}
