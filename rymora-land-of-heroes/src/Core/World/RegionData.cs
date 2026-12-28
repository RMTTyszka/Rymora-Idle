using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

public sealed record RegionData(
    string Id,
    string Name,
    float EncounterProbabilityModifier,
    IReadOnlyList<EncounterTemplate> Encounters)
{
    public IReadOnlyDictionary<string, double>? EncounterChances { get; init; }

    /// <summary>The animals a hero can tame anywhere in the region, on top of those of each terrain.</summary>
    public TamableAnimals Tamables { get; init; } = TamableAnimals.None;
}
