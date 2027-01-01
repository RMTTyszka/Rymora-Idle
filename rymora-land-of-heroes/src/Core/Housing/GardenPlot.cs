namespace RymoraLandOfHeroes.Core.Housing;

/// <summary>
/// One seed planted in the garden of the house (Ramiro, 2027-01-01): the herb it grows, the level of the seed and the play time it
/// was planted at. How long it takes to ripen and how many herbs it holds come from the game config, read live; only how many of
/// them were already harvested is kept here.
/// </summary>
public sealed class GardenPlot(string herbId, int seedLevel, double plantedAtSeconds, int harvested = 0)
{
    public string HerbId { get; } = herbId;

    public int SeedLevel { get; } = seedLevel;

    public double PlantedAtSeconds { get; } = plantedAtSeconds;

    /// <summary>How many herbs were taken from the plot once it ripened.</summary>
    public int Harvested { get; private set; } = harvested;

    public bool IsValid() => !string.IsNullOrWhiteSpace(HerbId) && SeedLevel > 0 && double.IsFinite(PlantedAtSeconds) && PlantedAtSeconds >= 0 && Harvested >= 0;

    public bool IsRipe(double playTimeSeconds, float growthSeconds) => playTimeSeconds - PlantedAtSeconds >= growthSeconds;

    /// <summary>How many herbs the plot still holds: none while it grows.</summary>
    public int HerbsLeft(double playTimeSeconds, float growthSeconds, int yield) =>
        IsRipe(playTimeSeconds, growthSeconds) ? Math.Max(0, yield - Harvested) : 0;

    public void Harvest() => Harvested++;
}
