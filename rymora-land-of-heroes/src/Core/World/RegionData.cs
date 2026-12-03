namespace RymoraLandOfHeroes.Core.World;

public sealed record RegionData(
    string Id,
    string Name,
    bool IsSafeSpot,
    float EncounterProbabilityModifier,
    IReadOnlyDictionary<TerrainType, EncounterTable> EncountersByTerrain);
