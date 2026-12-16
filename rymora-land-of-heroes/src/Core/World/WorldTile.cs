using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

public sealed record WorldTile(TilePosition Position, TerrainData Terrain, RegionData? Region, ZoneData? Zone)
{
    public PlaceDefinition? Place { get; init; }
    public bool IsBlocked { get; init; }
    public IReadOnlyList<EncounterTemplate> TerrainEncounters { get; init; } = [];
    public IReadOnlyDictionary<string, double>? TerrainEncounterChances { get; init; }

    /// <summary>Encounters created for this exact tile on the map, on top of its region's and terrain's.</summary>
    public IReadOnlyList<EncounterTemplate> TileEncounters { get; init; } = [];

    public IReadOnlyDictionary<string, double>? TileEncounterChances { get; init; }

    /// <summary>The percentage of the draws, among travel and gathering encounters on this tile, that use <see cref="TileEncounters"/>.</summary>
    public double TileEncounterShare { get; init; }
}
