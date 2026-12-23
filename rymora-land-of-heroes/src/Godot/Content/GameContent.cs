using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.GodotAdapter.Content;

internal sealed class GameContent
{
    public GameContent(
        GameConfig config,
        RuntimeWeaponCatalog weapons,
        RuntimeMaterialCatalog materials,
        ItemCatalog items,
        RuntimeRegionCatalog regions,
        RuntimeZoneCatalog zones,
        CreatureCatalog creatures,
        TerrainTileCatalog terrainTiles,
        IReadOnlyList<PlaceDefinition> places, PowerCatalog powers, EffectCatalog effects, CombatValueCatalog combatValues,
        IReadOnlyDictionary<PartyActionType, HazardMaterials> hazardMaterials,
        IReadOnlyList<IEquipmentTemplate> otherEquipment,
        IReadOnlyList<CraftingRecipe> recipes,
        IReadOnlyList<Race> races,
        IReadOnlyList<TileEncounterDefinition> tileEncounters)
    {
        TileEncounters = tileEncounters;
        Recipes = recipes;
        Races = races;
        Config = config;
        Weapons = weapons;
        Materials = materials;
        Items = items;
        Regions = regions;
        Zones = zones;
        Creatures = creatures;
        TerrainTiles = terrainTiles;
        Places = places;
        Powers = powers;
        Effects = effects;
        CombatValues = combatValues;
        HazardMaterials = hazardMaterials;
        OtherEquipment = otherEquipment;
    }

    public PowerCatalog Powers { get; }
    public EffectCatalog Effects { get; }
    public CombatValueCatalog CombatValues { get; }
    public IReadOnlyDictionary<PartyActionType, HazardMaterials> HazardMaterials { get; }
    public IReadOnlyList<IEquipmentTemplate> OtherEquipment { get; }
    public IReadOnlyList<CraftingRecipe> Recipes { get; }
    public IReadOnlyList<Race> Races { get; }
    public GameConfig Config { get; }
    public RuntimeWeaponCatalog Weapons { get; }
    public RuntimeMaterialCatalog Materials { get; }
    public ItemCatalog Items { get; }
    public RuntimeRegionCatalog Regions { get; }
    public RuntimeZoneCatalog Zones { get; }
    public CreatureCatalog Creatures { get; }
    public TerrainTileCatalog TerrainTiles { get; }
    public IReadOnlyList<PlaceDefinition> Places { get; }
    public IReadOnlyList<TileEncounterDefinition> TileEncounters { get; }
}

/// <summary>The encounters created for one specific map tile.</summary>
internal sealed record TileEncounterDefinition(
    TilePosition Position,
    double Share,
    IReadOnlyList<EncounterTemplate> Encounters,
    IReadOnlyDictionary<string, double>? EncounterChances);

internal sealed class RuntimeWeaponCatalog : IWeaponCatalog
{
    private readonly Dictionary<string, WeaponTemplate> _weapons;

    public RuntimeWeaponCatalog(IEnumerable<WeaponTemplate> weapons)
    {
        _weapons = weapons.ToDictionary(weapon => string.IsNullOrWhiteSpace(weapon.Id) ? weapon.Name : weapon.Id, StringComparer.OrdinalIgnoreCase);
    }

    public WeaponTemplate GetWeapon(string name)
    {
        return _weapons.TryGetValue(name, out var weapon)
            ? weapon
            : throw new KeyNotFoundException($"Weapon not found: {name}.");
    }

    public IReadOnlyList<WeaponTemplate> GetAllWeapons() => _weapons.Values.ToArray();

    public WeaponTemplate GetRandomWeapon()
    {
        return _weapons.Values.FirstOrDefault()
            ?? throw new InvalidOperationException("Weapon catalog is empty.");
    }
}

internal sealed class RuntimeMaterialCatalog : IMaterialCatalog
{
    private readonly Dictionary<string, MaterialItem> _materials;

    public RuntimeMaterialCatalog(IEnumerable<MaterialItem> materials)
    {
        _materials = materials.ToDictionary(material => string.IsNullOrWhiteSpace(material.Id) ? material.Name : material.Id, StringComparer.OrdinalIgnoreCase);
    }

    public MaterialItem GetMaterial(string name)
    {
        return _materials.TryGetValue(name, out var material)
            ? material
            : throw new KeyNotFoundException($"Material not found: {name}.");
    }

    public IReadOnlyList<MaterialItem> GetAllMaterials() => _materials.Values.ToArray();
}

internal sealed class RuntimeRegionCatalog
{
    private readonly Dictionary<Vector2I, RegionDefinition> _regionsByAtlasCoords;
    private readonly Dictionary<string, RegionDefinition> _regionsById;

    public RuntimeRegionCatalog(IEnumerable<RegionDefinition> regions)
    {
        var regionArray = regions.ToArray();
        _regionsByAtlasCoords = regionArray.ToDictionary(region => region.AtlasCoords);
        _regionsById = regionArray.ToDictionary(region => region.Id, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<RegionDefinition> All => _regionsByAtlasCoords.Values.ToArray();

    public RegionData GetRegion(Vector2I atlasCoords)
    {
        var definition = _regionsByAtlasCoords.TryGetValue(atlasCoords, out var region)
            ? region
            : throw new KeyNotFoundException($"Region not found at atlas coords {atlasCoords}.");

        return new RegionData(definition.Id, definition.Name, definition.EncounterProbabilityModifier, definition.Encounters)
        {
            EncounterChances = definition.EncounterChances
        };
    }

    public RegionDefinition GetDefinition(string id)
    {
        return _regionsById.TryGetValue(id, out var definition)
            ? definition
            : throw new KeyNotFoundException($"Region not found: {id}.");
    }
}

internal sealed record RegionDefinition(
    Vector2I AtlasCoords,
    string Id,
    string Name,
    float EncounterProbabilityModifier,
    IReadOnlyList<EncounterTemplate> Encounters,
    IReadOnlyDictionary<string, double>? EncounterChances,
    Color Color);

internal sealed class RuntimeZoneCatalog
{
    private readonly Dictionary<Vector2I, ZoneDefinition> _zonesByAtlasCoords;
    private readonly Dictionary<string, ZoneDefinition> _zonesById;
    private readonly Dictionary<TilePosition, ZoneData> _paintedZones = new();

    public RuntimeZoneCatalog(IEnumerable<ZoneDefinition> zones)
    {
        var zoneArray = zones.ToArray();
        _zonesByAtlasCoords = zoneArray.ToDictionary(zone => zone.AtlasCoords);
        _zonesById = zoneArray.ToDictionary(zone => zone.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var zone in zoneArray)
        {
            foreach (var position in zone.Cells)
            {
                if (!_paintedZones.TryAdd(position, ToZoneData(zone)))
                {
                    throw new InvalidOperationException($"Multiple zones assign cell {position}.");
                }
            }
        }
    }

    public IReadOnlyList<ZoneDefinition> All => _zonesByAtlasCoords.Values.ToArray();
    public IReadOnlyDictionary<TilePosition, ZoneData> PaintedZones => _paintedZones;

    public ZoneData GetZone(Vector2I atlasCoords)
    {
        var definition = _zonesByAtlasCoords.TryGetValue(atlasCoords, out var zone)
            ? zone
            : throw new KeyNotFoundException($"Zone not found at atlas coords {atlasCoords}.");

        return ToZoneData(definition);
    }

    private static ZoneData ToZoneData(ZoneDefinition definition) => new(
        definition.Id, definition.Name, definition.Level, definition.EncounterProbabilityModifier);

    public ZoneDefinition GetDefinition(string id)
    {
        return _zonesById.TryGetValue(id, out var definition)
            ? definition
            : throw new KeyNotFoundException($"Zone not found: {id}.");
    }
}

internal sealed record ZoneDefinition(
    Vector2I AtlasCoords,
    string Id,
    string Name,
    int Level,
    float EncounterProbabilityModifier,
    Color Color,
    IReadOnlyList<TilePosition> Cells);

internal sealed class TerrainTileCatalog
{
    private readonly Dictionary<Vector2I, TerrainTileDefinition> _tilesByAtlasCoords;
    private readonly Dictionary<TerrainType, TerrainTileDefinition> _tilesByTerrainType;

    public TerrainTileCatalog(IEnumerable<TerrainTileDefinition> tiles)
    {
        All = tiles.ToArray();
        _tilesByAtlasCoords = All.ToDictionary(tile => tile.AtlasCoords);
        _tilesByTerrainType = All.ToDictionary(tile => tile.Terrain.Type);
    }

    public IReadOnlyList<TerrainTileDefinition> All { get; }

    public TerrainTileDefinition GetByAtlasCoords(Vector2I atlasCoords)
    {
        return _tilesByAtlasCoords.TryGetValue(atlasCoords, out var definition)
            ? definition
            : throw new KeyNotFoundException($"Terrain tile not found at atlas coords {atlasCoords}.");
    }

    public TerrainTileDefinition GetByTerrainType(TerrainType terrainType)
    {
        return _tilesByTerrainType.TryGetValue(terrainType, out var definition)
            ? definition
            : throw new KeyNotFoundException($"Terrain tile not found for terrain type {terrainType}.");
    }
}

internal sealed record TerrainTileDefinition(
    Vector2I AtlasCoords,
    TerrainData Terrain,
    Color Color,
    int SourceId,
    IReadOnlyList<EncounterTemplate> Encounters,
    IReadOnlyDictionary<string, double>? EncounterChances,
    IReadOnlyList<SpriteDefinition> Sprites);

internal static class GodotColorParser
{
    public static Color ParseHex(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return Colors.White;
        }

        var normalized = hex.Trim().TrimStart('#');
        if (normalized.Length != 6)
        {
            throw new FormatException($"Unsupported color format: {hex}.");
        }

        var red = int.Parse(normalized[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255f;
        var green = int.Parse(normalized[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255f;
        var blue = int.Parse(normalized[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255f;
        return new Color(red, green, blue);
    }
}
