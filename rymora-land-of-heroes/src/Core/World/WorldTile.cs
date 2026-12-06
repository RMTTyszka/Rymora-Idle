using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

public sealed record WorldTile(TilePosition Position, TerrainData Terrain, RegionData? Region, ZoneData? Zone)
{
    public PlaceDefinition? Place { get; init; }
    public bool IsBlocked { get; init; }
    public IReadOnlyList<EncounterTemplate> TerrainTravelEncounters { get; init; } = [];
    public IReadOnlyDictionary<string, double>? TerrainTravelChances { get; init; }
    public IReadOnlyList<MaterialItem>? TerrainMiningMaterials { get; init; }
    public IReadOnlyList<MaterialItem>? TerrainWoodcuttingMaterials { get; init; }
}
