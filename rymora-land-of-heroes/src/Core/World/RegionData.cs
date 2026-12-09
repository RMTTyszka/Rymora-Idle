using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

public sealed record RegionData(
    string Id,
    string Name,
    float EncounterProbabilityModifier,
    IReadOnlyList<EncounterTemplate> Encounters)
{
    public IReadOnlyDictionary<string, double>? EncounterChances { get; init; }
}
