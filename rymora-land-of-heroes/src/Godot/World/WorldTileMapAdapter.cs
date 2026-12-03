using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;
using RymoraLandOfHeroes.GodotAdapter.Content;

namespace RymoraLandOfHeroes.GodotAdapter.World;

public partial class WorldTileMapAdapter : Node
{
    [Export]
    public TileMapLayer? TerrainLayer { get; set; }

    [Export]
    public TileMapLayer? RegionLayer { get; set; }

    [Export]
    public TileMapLayer? ZoneLayer { get; set; }

    private TerrainTileCatalog? _terrainTiles;
    private RuntimeRegionCatalog? _regions;
    private RuntimeZoneCatalog? _zones;
    private IMaterialCatalog? _materials;
    private IReadOnlyDictionary<TilePosition, PlaceDefinition> _places = new Dictionary<TilePosition, PlaceDefinition>();
    private WorldState? _world;

    internal void Configure(TerrainTileCatalog terrainTiles, RuntimeRegionCatalog regions, RuntimeZoneCatalog zones,
        IReadOnlyList<PlaceDefinition> places, IMaterialCatalog materials)
    {
        _terrainTiles = terrainTiles;
        _regions = regions;
        _zones = zones;
        _materials = materials;
        _places = places.ToDictionary(place => place.Position);
        _world = null;
    }

    public WorldState CreateWorld(IRandomSource? randomSource = null)
    {
        var tiles = ReadTiles();
        _world = new WorldState(tiles, randomSource, GetZoneCatalog().PaintedZones);
        return _world;
    }

    public TilePosition FindFirstPosition(TerrainType terrainType)
    {
        foreach (var cell in GetTerrainLayer().GetUsedCells())
        {
            var currentTerrainType = GetTerrainTileDefinition(cell).Terrain.Type;
            if (currentTerrainType == terrainType)
            {
                return ToTilePosition(cell);
            }
        }

        throw new InvalidOperationException($"Terrain not found in TileMapLayer: {terrainType}.");
    }

    public Vector2 ToLocalPosition(TilePosition position)
    {
        return GetTerrainLayer().MapToLocal(new Vector2I(position.X, position.Y));
    }

    public TilePosition ToTilePosition(Vector2 worldPosition)
    {
        var cell = GetTerrainLayer().LocalToMap(GetTerrainLayer().ToLocal(worldPosition));
        return ToTilePosition(cell);
    }

    public bool HasTile(TilePosition position)
    {
        return GetTerrainLayer().GetCellSourceId(new Vector2I(position.X, position.Y)) != -1;
    }

    internal TerrainTileDefinition GetTerrainTileDefinition(TilePosition position)
    {
        return GetTerrainTileDefinition(new Vector2I(position.X, position.Y));
    }

    internal MaterialItem? GetMaterialForAction(TilePosition position, PartyActionType actionType, IMaterialCatalog materials)
    {
        var available = _world?.GetGatheringMaterials(position, actionType)
            ?? _places.GetValueOrDefault(position)?.GetGatheringMaterials(actionType);
        if (available is not null)
        {
            return available.FirstOrDefault();
        }

        return GetTerrainTileDefinition(position).GetMaterialForAction(actionType, materials);
    }

    private IReadOnlyList<WorldTile> ReadTiles()
    {
        var layer = GetTerrainLayer();
        var usedCells = layer.GetUsedCells();
        if (usedCells.Count == 0)
        {
            throw new InvalidOperationException("TerrainLayer has no cells.");
        }

        foreach (var place in _places.Values)
        {
            if (!HasTile(place.Position))
            {
                throw new InvalidOperationException($"Place {place.Id} is outside the terrain at {place.Position}.");
            }
        }

        var materials = _materials ?? throw new InvalidOperationException("Material catalog is not configured.");
        var terrainMaterials = GetTerrainTiles().All.ToDictionary(
            definition => definition.Terrain.Type,
            definition => (
                Mining: GetTerrainMaterials(definition, PartyActionType.Mine, materials, definition.Terrain.AllowsMining),
                Woodcutting: GetTerrainMaterials(definition, PartyActionType.CutWood, materials, definition.Terrain.AllowsWoodcutting)));

        var tiles = new List<WorldTile>(usedCells.Count);
        foreach (var cell in usedCells)
        {
            var definition = GetTerrainTileDefinition(cell);
            var region = GetRegionTile(cell);
            var zone = GetZoneTile(cell);
            var position = ToTilePosition(cell);
            var place = _places.GetValueOrDefault(position);
            if (place is not null)
            {
                ValidatePlace(place, definition.Terrain, region);
            }

            var defaults = terrainMaterials[definition.Terrain.Type];
            tiles.Add(new WorldTile(position, definition.Terrain, region, zone)
            {
                Place = place,
                TerrainMiningMaterials = defaults.Mining,
                TerrainWoodcuttingMaterials = defaults.Woodcutting
            });
        }

        return tiles;
    }

    private static IReadOnlyList<MaterialItem> GetTerrainMaterials(
        TerrainTileDefinition definition, PartyActionType action, IMaterialCatalog materials, bool allowsAction) =>
        allowsAction && definition.GetMaterialForAction(action, materials) is { } material ? [material] : [];

    private static void ValidatePlace(PlaceDefinition place, TerrainData terrain, RegionData region)
    {
        if (!terrain.IsWalkable)
        {
            throw new InvalidOperationException($"Place {place.Id} is on unwalkable terrain at {place.Position}.");
        }
        if (!terrain.AllowsMining && place.MiningMaterials is { Count: > 0 })
        {
            throw new InvalidOperationException($"Place {place.Id} assigns mining materials to terrain that does not allow mining.");
        }
        if (!terrain.AllowsWoodcutting && place.WoodcuttingMaterials is { Count: > 0 })
        {
            throw new InvalidOperationException($"Place {place.Id} assigns woodcutting materials to terrain that does not allow woodcutting.");
        }
        if ((terrain.IsCity || region.IsSafeSpot)
            && (place.TravelEncounters is { Count: > 0 } || place.ExplorationEncounters is { Count: > 0 }))
        {
            throw new InvalidOperationException($"Place {place.Id} assigns encounters to a city or safe region.");
        }
    }

    private TileMapLayer GetTerrainLayer()
    {
        return TerrainLayer ?? throw new InvalidOperationException("TerrainLayer is not assigned.");
    }

    private TileMapLayer GetRegionLayer()
    {
        return RegionLayer ?? throw new InvalidOperationException("RegionLayer is not assigned.");
    }

    private TileMapLayer GetZoneLayer()
    {
        return ZoneLayer ?? throw new InvalidOperationException("ZoneLayer is not assigned.");
    }

    private TerrainTileCatalog GetTerrainTiles()
    {
        return _terrainTiles ?? throw new InvalidOperationException("Terrain tile catalog is not configured.");
    }

    private RuntimeRegionCatalog GetRegionCatalog()
    {
        return _regions ?? throw new InvalidOperationException("Region catalog is not configured.");
    }

    private RuntimeZoneCatalog GetZoneCatalog()
    {
        return _zones ?? throw new InvalidOperationException("Zone catalog is not configured.");
    }

    private TerrainTileDefinition GetTerrainTileDefinition(Vector2I cell)
    {
        return GetTerrainTiles().GetByAtlasCoords(GetTerrainLayer().GetCellAtlasCoords(cell));
    }

    private RegionData GetRegionTile(Vector2I cell)
    {
        if (GetRegionLayer().GetCellSourceId(cell) == -1)
        {
            throw new InvalidOperationException($"RegionLayer has no cell at {cell}.");
        }

        return GetRegionCatalog().GetRegion(GetRegionLayer().GetCellAtlasCoords(cell));
    }

    private ZoneData GetZoneTile(Vector2I cell)
    {
        if (GetZoneLayer().GetCellSourceId(cell) == -1)
        {
            throw new InvalidOperationException($"ZoneLayer has no cell at {cell}.");
        }

        return GetZoneCatalog().GetZone(GetZoneLayer().GetCellAtlasCoords(cell));
    }

    private static TilePosition ToTilePosition(Vector2I cell) => new(cell.X, cell.Y);
}
