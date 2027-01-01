using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>
/// Building a house (Ramiro, 2027-01-01): how long one construction test takes (10 seconds) and how much progress a unit of
/// each material is worth, set by how long it takes to gather (plank 50, ingot 125, herb 37.5). Installing a workstation is
/// built like a house part: <paramref name="WorkstationTotal"/> is the total its Carpentry and Blacksmithing parts each need.
/// A planted seed ripens after <paramref name="GardenGrowthSeconds"/> of play time and then holds <paramref name="GardenYield"/> herbs.
/// An animal kept at a house with a stable makes <paramref name="StableUnitsPerHour"/> units of its materials per hour of play time,
/// up to <paramref name="StableStock"/> units waiting to be collected.
/// </summary>
public sealed record HouseConfig(float TestSeconds, HouseUnitWorth UnitWorth, int WorkstationTotal, float GardenGrowthSeconds, int GardenYield,
    float StableUnitsPerHour, int StableStock)
{
    public static HouseConfig Default { get; } = new(10, new HouseUnitWorth(50, 125, 37.5f), 2_500, GardenGrowthSeconds: 3_600, GardenYield: 10,
        StableUnitsPerHour: 10, StableStock: 100);

    public bool IsValid() => float.IsFinite(TestSeconds) && TestSeconds > 0 && UnitWorth?.IsValid() == true && WorkstationTotal > 0
        && float.IsFinite(GardenGrowthSeconds) && GardenGrowthSeconds >= 0 && GardenYield > 0
        && float.IsFinite(StableUnitsPerHour) && StableUnitsPerHour > 0 && StableStock > 0;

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
