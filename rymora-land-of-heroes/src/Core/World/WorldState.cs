using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Training;

namespace RymoraLandOfHeroes.Core.World;

public sealed class WorldState
{
    private static readonly TilePosition[] NeighborOffsets =
    {
        new(1, 0),
        new(1, -1),
        new(0, -1),
        new(-1, 0),
        new(-1, 1),
        new(0, 1)
    };

    private readonly Dictionary<TilePosition, WorldTile> _tiles;
    private readonly IRandomSource _randomSource;
    private readonly IReadOnlyDictionary<int, MiningTable>? _oreTables;
    private readonly IReadOnlyDictionary<PartyActionType, HazardMaterials> _hazardMaterials;

    /// <param name="hazardMaterials">
    /// What each gathering action that depends on the hazard level collects, such as raw leather for hunting.
    /// </param>
    public WorldState(IEnumerable<WorldTile> tiles, IRandomSource? randomSource = null,
        IReadOnlyDictionary<TilePosition, ZoneData>? zoneOverrides = null,
        IReadOnlyDictionary<int, MiningTable>? oreTables = null,
        IReadOnlyDictionary<PartyActionType, HazardMaterials>? hazardMaterials = null)
    {
        _oreTables = oreTables;
        _hazardMaterials = hazardMaterials ?? new Dictionary<PartyActionType, HazardMaterials>();
        _tiles = new Dictionary<TilePosition, WorldTile>();
        foreach (var tile in tiles)
        {
            var zone = zoneOverrides?.GetValueOrDefault(tile.Position);
            if (!_tiles.TryAdd(tile.Position, zone is null ? tile : tile with { Zone = zone }))
            {
                throw new ArgumentException($"Duplicate world tile at {tile.Position}.", nameof(tiles));
            }
        }

        if (zoneOverrides is not null && zoneOverrides.Keys.Any(position => !_tiles.ContainsKey(position)))
        {
            throw new ArgumentException("A painted zone refers to a cell outside the map.", nameof(zoneOverrides));
        }

        _randomSource = randomSource ?? new SystemRandomSource();
    }

    public IReadOnlyCollection<WorldTile> Tiles => _tiles.Values;

    /// <summary>The ores that mining tables list in their rare slot.</summary>
    public IReadOnlyList<MaterialItem> RareMaterials => (_oreTables?.Values ?? [])
        .SelectMany(table => table.Chances).Where(chance => chance.IsRare).SelectMany(chance => chance.Ores).Distinct().ToArray();

    public TerrainData GetTerrain(TilePosition position) => GetTile(position).Terrain;
    public IReadOnlyList<MasterDefinition> GetMasters(TilePosition position) => FindPlace(position)?.Masters ?? [];
    public IReadOnlyList<MerchantDefinition> GetMerchants(TilePosition position) => FindPlace(position)?.Merchants ?? [];
    public IReadOnlyList<ChurchDefinition> GetChurches(TilePosition position) => FindPlace(position)?.Churches ?? [];
    public bool HasMerchant(TilePosition position) => GetMerchants(position).Count > 0;
    public MerchantDefinition? FindBuyer(TilePosition position, Item item) =>
        GetMerchants(position).FirstOrDefault(merchant => merchant.Buys(item));
    public bool HasChurch(TilePosition position) => GetChurches(position).Count > 0;
    public IReadOnlyList<WorkshopDefinition> GetWorkshops(TilePosition position, Workshop kind) =>
        FindPlace(position)?.Workshops?.Where(workshop => workshop.Kind == kind).ToArray() ?? [];
    public bool HasWorkshop(TilePosition position, Workshop kind) => GetWorkshops(position, kind).Count > 0;

    /// <summary>Safe tiles never roll encounters: a place marked as safe or a safe-spot region.</summary>
    public bool IsSafe(TilePosition position) => _tiles.TryGetValue(position, out var tile) && IsSafe(tile);

    private static bool IsSafe(WorldTile tile) => tile.Place?.IsSafe == true || tile.Region?.IsSafeSpot == true;

    private PlaceDefinition? FindPlace(TilePosition position) => _tiles.TryGetValue(position, out var tile) ? tile.Place : null;

    public RegionData? GetRegion(TilePosition position) => GetTile(position).Region;

    public ZoneData? GetZone(TilePosition position) => GetTile(position).Zone;
    public bool UsesOreTables => _oreTables is not null;

    public MiningTable? GetMiningTable(TilePosition position)
    {
        var tile = GetTile(position);
        return tile.Terrain.AllowsMining && tile.Zone is { } zone
            ? _oreTables?.GetValueOrDefault(zone.Level)
            : null;
    }

    public int GetLocationLevel(TilePosition position)
    {
        var tile = GetTile(position);
        var level = tile.Place?.Level ?? tile.Zone?.Level;
        return level is > 0 ? level.Value : throw new InvalidOperationException($"Location {position} has no valid level.");
    }

    /// <summary>
    /// What <paramref name="action"/> collects on a tile by its hazard level, when the action depends on it and the
    /// tile's terrain allows it.
    /// </summary>
    public IReadOnlyList<MaterialItem> GetHazardMaterials(TilePosition position, PartyActionType action)
    {
        var tile = GetTile(position);
        return _hazardMaterials.TryGetValue(action, out var materials) && GatheringAction.For(action).IsAllowedOn(tile.Terrain)
            && tile.Zone is { } zone
            ? materials.GetMaterials(zone.Level)
            : [];
    }

    /// <summary>
    /// Whether the tile decides what <paramref name="action"/> collects on every cycle, as mining tables and hazard
    /// materials do, instead of the player choosing one of the tile's materials.
    /// </summary>
    public bool DecidesGatheredMaterial(PartyActionType action) =>
        _hazardMaterials.ContainsKey(action) || (action == PartyActionType.Mine && UsesOreTables);

    /// <summary>The material one cycle of <paramref name="action"/> collects on a tile that decides it.</summary>
    public MaterialItem? SelectGatheredMaterial(TilePosition position, PartyActionType action, IRandomSource random,
        Action<RollResult>? recordRoll = null)
    {
        if (action == PartyActionType.Mine && UsesOreTables)
        {
            return GetMiningTable(position)?.Select(random, recordRoll);
        }

        var tile = GetTile(position);
        return _hazardMaterials.TryGetValue(action, out var materials) && GetHazardMaterials(position, action).Count > 0
            ? materials.Select(tile.Zone!.Level, random, recordRoll)
            : null;
    }

    public IReadOnlyList<MaterialItem>? GetGatheringMaterials(TilePosition position, PartyActionType action)
    {
        if (action == PartyActionType.Mine && UsesOreTables)
        {
            return GetMiningTable(position)?.Materials ?? [];
        }

        if (_hazardMaterials.ContainsKey(action))
        {
            return GetHazardMaterials(position, action);
        }

        var tile = GetTile(position);
        return tile.Place?.GetGatheringMaterials(action) ?? (action switch
        {
            PartyActionType.Mine => tile.TerrainMiningMaterials,
            PartyActionType.CutWood => tile.TerrainWoodcuttingMaterials,
            _ => null
        });
    }

    public IReadOnlyList<EncounterTemplate> GetEncounters(TilePosition position, EncounterContext? context = null)
    {
        var tile = GetTile(position);
        return context is { } selected
            ? GetEncountersForTile(tile, selected)
            : GetEncountersForTile(tile, EncounterContext.Travel).Concat(GetEncountersForTile(tile, EncounterContext.Exploration))
                .DistinctBy(encounter => encounter.Id, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public bool IsWalkable(TilePosition position)
    {
        return _tiles.TryGetValue(position, out var tile) && tile.Terrain.IsWalkable && !tile.IsBlocked;
    }

    public IReadOnlyList<TilePosition> FindPath(TilePosition from, TilePosition to)
    {
        if (from == to)
        {
            return Array.Empty<TilePosition>();
        }

        if (!IsWalkable(from) || !IsWalkable(to))
        {
            return Array.Empty<TilePosition>();
        }

        var open = new PriorityQueue<TilePosition, int>();
        var cameFrom = new Dictionary<TilePosition, TilePosition>();
        var gScore = new Dictionary<TilePosition, int>
        {
            [from] = 0
        };
        var closed = new HashSet<TilePosition>();

        open.Enqueue(from, HexDistance(from, to));

        while (open.TryDequeue(out var current, out _))
        {
            if (current == to)
            {
                return ReconstructPath(from, to, cameFrom);
            }

            if (!closed.Add(current))
            {
                continue;
            }

            foreach (var neighbor in GetWalkableNeighbors(current))
            {
                var tentativeScore = gScore[current] + 1;
                if (gScore.TryGetValue(neighbor, out var knownScore) && tentativeScore >= knownScore)
                {
                    continue;
                }

                cameFrom[neighbor] = current;
                gScore[neighbor] = tentativeScore;
                open.Enqueue(neighbor, tentativeScore + HexDistance(neighbor, to));
            }
        }

        return Array.Empty<TilePosition>();
    }

    public RegionData FindNearestSafeSpot(TilePosition position)
    {
        return GetNearestSafeSpotTile(position).Region!;
    }

    public TilePosition FindNearestSafeSpotPosition(TilePosition position)
    {
        return GetNearestSafeSpotTile(position).Position;
    }

    private WorldTile GetNearestSafeSpotTile(TilePosition position)
    {
        return _tiles.Values
            .Where(tile => tile.Region?.IsSafeSpot == true)
            .OrderBy(tile => HexDistance(position, tile.Position))
            .ThenBy(tile => tile.Position.X)
            .ThenBy(tile => tile.Position.Y)
            .FirstOrDefault() ?? throw new InvalidOperationException("World has no safe spot region.");
    }

    public EncounterTemplate? SelectRandomEncounter(TilePosition position, Action<RollResult>? recordRoll = null,
        EncounterContext context = EncounterContext.Travel)
    {
        var tile = GetTile(position);
        var encounters = GetEncounters(position, context);
        IReadOnlyDictionary<string, double>? chances = context == EncounterContext.Exploration
            ? tile.Place?.ExplorationEncounterChances
            : tile.Place?.TravelEncounters is not null ? tile.Place.TravelEncounterChances : tile.TerrainTravelChances;
        if (context == EncounterContext.Travel && tile.Region is not null && tile.Place?.TravelEncounters is null
            && tile.Region.EncountersByTerrain.TryGetValue(tile.Terrain.Type, out var regionTable)
            && !(tile.TerrainTravelEncounters.SequenceEqual(regionTable.Travel)
                && ChancesEqual(tile.TerrainTravelChances, regionTable.TravelChances)))
        {
            var sourceRoll = _randomSource.NextInclusive(1, 100);
            var useTerrain = sourceRoll <= 10;
            recordRoll?.Invoke(new RollResult(RollKind.EncounterSource, sourceRoll, 1, 100,
                Threshold: 10, Success: useTerrain, Subject: useTerrain ? "Terrain" : "Region"));
            encounters = useTerrain ? tile.TerrainTravelEncounters : regionTable.Travel;
            chances = useTerrain ? tile.TerrainTravelChances : regionTable.TravelChances;
        }

        if (encounters.Count == 0)
        {
            return null;
        }

        return EncounterWeights.Select(encounters, chances, _randomSource, recordRoll);
    }

    private static bool ChancesEqual(IReadOnlyDictionary<string, double>? first, IReadOnlyDictionary<string, double>? second)
    {
        if (first is null || first.Count == 0) return second is null || second.Count == 0;
        if (second is null || first.Count != second.Count) return false;
        return first.All(entry => second.TryGetValue(entry.Key, out var value) && value == entry.Value);
    }

    public float GetEncounterProbability(TilePosition position, float baseProbability, EncounterPolicy policy,
        EncounterContext context = EncounterContext.Travel)
    {
        var tile = GetTile(position);
        if (GetEncountersForTile(tile, context).Count == 0)
        {
            return 0;
        }

        var effectiveProbability = ApplyEncounterModifier(baseProbability, tile.Terrain.EncounterRateModifier, policy)
            + (tile.Region?.EncounterProbabilityModifier ?? 0)
            + tile.Zone!.EncounterProbabilityModifier;
        return Math.Clamp(effectiveProbability, 0, 100);
    }

    public bool ShouldTriggerEncounter(TilePosition position, float baseProbability, EncounterPolicy policy,
        Action<RollResult>? recordRoll = null, EncounterContext context = EncounterContext.Travel, float chanceMultiplier = 1)
    {
        if (!float.IsFinite(chanceMultiplier) || chanceMultiplier is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(chanceMultiplier), "Chance multiplier must be between zero and one.");
        }

        var effectiveProbability = GetEncounterProbability(position, baseProbability, policy, context) * chanceMultiplier;
        if (effectiveProbability <= 0)
        {
            return false;
        }

        const int rollMaximum = 10_000;
        var threshold = effectiveProbability * 100;
        var value = _randomSource.NextInclusive(1, rollMaximum);
        var triggered = value <= threshold;
        recordRoll?.Invoke(new RollResult(RollKind.EncounterCheck, value, 1, rollMaximum, Threshold: threshold, Success: triggered));
        return triggered;
    }

    public static IReadOnlyList<TilePosition> GetNeighbors(TilePosition position)
    {
        return NeighborOffsets
            .Select(offset => new TilePosition(position.X + offset.X, position.Y + offset.Y))
            .ToArray();
    }

    public static int HexDistance(TilePosition from, TilePosition to)
    {
        var dx = from.X - to.X;
        var dy = from.Y - to.Y;
        return (Math.Abs(dx) + Math.Abs(dy) + Math.Abs(dx + dy)) / 2;
    }

    private WorldTile GetTile(TilePosition position)
    {
        if (!_tiles.TryGetValue(position, out var tile))
        {
            throw new KeyNotFoundException($"World tile not found at {position}.");
        }

        return tile;
    }

    private static IReadOnlyList<EncounterTemplate> GetEncountersForTile(WorldTile tile, EncounterContext context)
    {
        if (tile.Zone is null || IsSafe(tile))
        {
            return Array.Empty<EncounterTemplate>();
        }

        if (context == EncounterContext.Exploration)
        {
            return tile.Place?.ExplorationEncounters ?? Array.Empty<EncounterTemplate>();
        }

        if (context != EncounterContext.Travel)
            throw new ArgumentOutOfRangeException(nameof(context));
        if (tile.Place?.TravelEncounters is { } local)
            return local;
        if (tile.Region?.EncountersByTerrain.GetValueOrDefault(tile.Terrain.Type) is not { } region)
            return tile.TerrainTravelEncounters;
        return region.Travel.Concat(tile.TerrainTravelEncounters)
            .DistinctBy(encounter => encounter.Id, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private IEnumerable<TilePosition> GetWalkableNeighbors(TilePosition position)
    {
        return GetNeighbors(position).Where(IsWalkable);
    }

    private static IReadOnlyList<TilePosition> ReconstructPath(
        TilePosition from,
        TilePosition to,
        IReadOnlyDictionary<TilePosition, TilePosition> cameFrom)
    {
        var path = new List<TilePosition>();
        var current = to;

        while (current != from)
        {
            path.Add(current);
            current = cameFrom[current];
        }

        path.Reverse();
        return path;
    }

    private static float ApplyEncounterModifier(
        float baseProbability,
        int terrainModifier,
        EncounterPolicy policy)
    {
        return policy.TerrainModifierMode switch
        {
            EncounterModifierMode.None => baseProbability,
            EncounterModifierMode.AddToProbability => baseProbability + terrainModifier,
            EncounterModifierMode.SubtractFromProbability => baseProbability - terrainModifier,
            _ => throw new ArgumentOutOfRangeException(nameof(policy), "Unknown encounter modifier mode.")
        };
    }
}
