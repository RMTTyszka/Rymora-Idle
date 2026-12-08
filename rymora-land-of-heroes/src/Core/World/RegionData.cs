namespace RymoraLandOfHeroes.Core.World;

public sealed record RegionData(
    string Id,
    string Name,
    float EncounterProbabilityModifier,
    IReadOnlyDictionary<TerrainType, EncounterTable> EncountersByTerrain);
