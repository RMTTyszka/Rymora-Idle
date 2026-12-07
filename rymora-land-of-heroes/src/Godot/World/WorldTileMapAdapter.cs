using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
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
    private IReadOnlyDictionary<int, GatheringTable>? _oreTables;
    private IReadOnlyDictionary<PartyActionType, HazardMaterials>? _hazardMaterials;
    private IReadOnlyDictionary<TilePosition, PlaceDefinition> _places = new Dictionary<TilePosition, PlaceDefinition>();
    private WorldState? _world;
    private bool _additionalTilesApplied;
    private readonly Dictionary<TilePosition, ZoneData> _additionalZones = new();

    internal void Configure(TerrainTileCatalog terrainTiles, RuntimeRegionCatalog regions, RuntimeZoneCatalog zones,
        IReadOnlyList<PlaceDefinition> places, IMaterialCatalog materials, IReadOnlyDictionary<int, GatheringTable> oreTables,
        IReadOnlyDictionary<PartyActionType, HazardMaterials> hazardMaterials)
    {
        _hazardMaterials = hazardMaterials;
        _terrainTiles = terrainTiles;
        _regions = regions;
        _zones = zones;
        _materials = materials;
        _oreTables = oreTables;
        _places = places.ToDictionary(place => place.Position);
        _world = null;
    }

    public WorldState CreateWorld(IRandomSource? randomSource = null)
    {
        ApplyAdditionalTiles();
        var tiles = ReadTiles();
        var zones = new Dictionary<TilePosition, ZoneData>(_additionalZones);
        foreach (var (position, zone) in GetZoneCatalog().PaintedZones)
            zones[position] = zone;
        _world = new WorldState(tiles, randomSource, zones, _oreTables, _hazardMaterials);
        return _world;
    }

    private sealed record AdditionalTile(int X, int Y, string Terrain, string? Region, string? Zone);
    private sealed record TerrainOverride(int X, int Y, string Terrain);
    private sealed record RegionOverride(int X, int Y, string Region);
    private sealed record BlockedTile(int X, int Y);

    private void ApplyAdditionalTiles()
    {
        if (_additionalTilesApplied)
            return;
        const string path = "res://assets/data/world/additional_tiles.json";
        if (!Godot.FileAccess.FileExists(path))
            return;
        var entries = JsonSerializer.Deserialize<List<AdditionalTile>>(Godot.FileAccess.GetFileAsString(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("The additional tile list is invalid.");
        var resolved = new List<(Vector2I Cell, TerrainTileDefinition Terrain, Vector2I? Region)>();
        var occupied = new HashSet<Vector2I>(GetTerrainLayer().GetUsedCells());
        foreach (var entry in entries)
        {
            var cell = new Vector2I(entry.X, entry.Y);
            if (!occupied.Add(cell)
                || !Enum.TryParse<TerrainType>(entry.Terrain, true, out var terrain)
                || !Enum.IsDefined(terrain))
                throw new InvalidOperationException($"Invalid or duplicate additional tile at {cell}.");
            var terrainTile = GetTerrainTiles().GetByTerrainType(terrain);
            var region = string.IsNullOrWhiteSpace(entry.Region) ? null : GetRegionCatalog().GetDefinition(entry.Region);
            var zone = string.IsNullOrWhiteSpace(entry.Zone) ? null : GetZoneCatalog().GetDefinition(entry.Zone);
            resolved.Add((cell, terrainTile, region?.AtlasCoords));
            if (zone is not null)
                _additionalZones.Add(ToTilePosition(cell), GetZoneCatalog().GetZone(zone.AtlasCoords));
        }
        var terrains = ReadOverrides<TerrainOverride>("res://assets/data/world/terrain_overrides.json");
        var regions = ReadOverrides<RegionOverride>("res://assets/data/world/region_overrides.json");
        var terrainChanges = new Dictionary<Vector2I, TerrainTileDefinition>();
        foreach (var entry in terrains)
        {
            var cell = new Vector2I(entry.X, entry.Y);
            if (!occupied.Contains(cell) || !Enum.TryParse<TerrainType>(entry.Terrain, true, out var terrain)
                || !Enum.IsDefined(terrain) || !terrainChanges.TryAdd(cell, GetTerrainTiles().GetByTerrainType(terrain)))
                throw new InvalidOperationException($"Invalid terrain override at {cell}.");
        }
        var regionChanges = new Dictionary<Vector2I, Vector2I>();
        foreach (var entry in regions)
        {
            var cell = new Vector2I(entry.X, entry.Y);
            if (!occupied.Contains(cell) || !regionChanges.TryAdd(cell, GetRegionCatalog().GetDefinition(entry.Region).AtlasCoords))
                throw new InvalidOperationException($"Invalid region override at {cell}.");
        }
        foreach (var tile in resolved)
        {
            SetTerrainCell(tile.Cell, tile.Terrain);
            if (tile.Region is { } region)
                GetRegionLayer().SetCell(tile.Cell, TerrainTileCodes.SourceId, region);
        }
        foreach (var (cell, terrain) in terrainChanges)
            SetTerrainCell(cell, terrain);
        foreach (var (cell, atlas) in regionChanges)
            GetRegionLayer().SetCell(cell, TerrainTileCodes.SourceId, atlas);
        _additionalTilesApplied = true;
    }

    private static List<T> ReadOverrides<T>(string path) => Godot.FileAccess.FileExists(path)
        ? JsonSerializer.Deserialize<List<T>>(Godot.FileAccess.GetFileAsString(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException($"Invalid tile overrides in {path}.")
        : [];

    private void SetTerrainCell(Vector2I cell, TerrainTileDefinition terrain)
    {
        var layer = GetTerrainLayer();
        var sourceId = terrain.SourceId;
        if (!layer.TileSet.HasSource(sourceId))
        {
            // A map generated at runtime keeps all terrain tiles in its single generated atlas.
            if (layer.TileSet.HasSource(TerrainTileCodes.SourceId)
                && layer.TileSet.GetSource(TerrainTileCodes.SourceId) is TileSetAtlasSource generated
                && generated.HasTile(terrain.AtlasCoords))
                sourceId = TerrainTileCodes.SourceId;
            else
                throw new InvalidOperationException($"Terrain atlas source {sourceId} is missing for {terrain.Terrain.Type}.");
        }
        layer.SetCell(cell, sourceId, terrain.AtlasCoords);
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
            definition => GetTerrainMaterials(definition, PartyActionType.CutWood, materials, definition.Terrain.AllowsWoodcutting));

        var tiles = new List<WorldTile>(usedCells.Count);
        var blocked = new HashSet<TilePosition>();
        foreach (var entry in ReadOverrides<BlockedTile>("res://assets/data/world/blocked_tiles.json"))
        {
            var position = new TilePosition(entry.X, entry.Y);
            if (!HasTile(position) || !blocked.Add(position))
                throw new InvalidOperationException($"Invalid or duplicate blocked tile at {position}.");
        }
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
                IsBlocked = blocked.Contains(position),
                TerrainTravelEncounters = definition.TravelEncounters,
                TerrainTravelChances = definition.TravelEncounterChances,
                TerrainWoodcuttingMaterials = defaults
            });
        }

        return tiles;
    }

    private static IReadOnlyList<MaterialItem> GetTerrainMaterials(
        TerrainTileDefinition definition, PartyActionType action, IMaterialCatalog materials, bool allowsAction) =>
        allowsAction && definition.GetMaterialForAction(action, materials) is { } material ? [material] : [];

    private static void ValidatePlace(PlaceDefinition place, TerrainData terrain, RegionData? region)
    {
        if (!terrain.IsWalkable)
        {
            throw new InvalidOperationException($"Place {place.Id} is on unwalkable terrain at {place.Position}.");
        }
        if (!terrain.AllowsWoodcutting && place.WoodcuttingMaterials is { Count: > 0 })
        {
            throw new InvalidOperationException($"Place {place.Id} assigns woodcutting materials to terrain that does not allow woodcutting.");
        }
        if ((place.IsSafe || region?.IsSafeSpot == true)
            && (place.TravelEncounters is { Count: > 0 } || place.ExplorationEncounters is { Count: > 0 }))
        {
            throw new InvalidOperationException($"Place {place.Id} assigns encounters to a safe place or region.");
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

    private RegionData? GetRegionTile(Vector2I cell)
    {
        if (GetRegionLayer().GetCellSourceId(cell) == -1)
        {
            return null;
        }

        return GetRegionCatalog().GetRegion(GetRegionLayer().GetCellAtlasCoords(cell));
    }

    private ZoneData? GetZoneTile(Vector2I cell)
    {
        if (GetZoneLayer().GetCellSourceId(cell) == -1)
        {
            return null;
        }

        return GetZoneCatalog().GetZone(GetZoneLayer().GetCellAtlasCoords(cell));
    }

    private static TilePosition ToTilePosition(Vector2I cell) => new(cell.X, cell.Y);
}
