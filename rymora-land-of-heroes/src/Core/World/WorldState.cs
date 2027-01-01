using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Housing;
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
    private readonly IReadOnlyDictionary<PartyActionType, HazardMaterials> _hazardMaterials;

    /// <param name="hazardMaterials">What each gathering action collects by the tile's hazard level.</param>
    public WorldState(IEnumerable<WorldTile> tiles, IRandomSource? randomSource = null,
        IReadOnlyDictionary<TilePosition, ZoneData>? zoneOverrides = null,
        IReadOnlyDictionary<PartyActionType, HazardMaterials>? hazardMaterials = null)
    {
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

    /// <summary>The materials marked as rare that gathering can collect.</summary>
    public IReadOnlyList<MaterialItem> RareMaterials => _hazardMaterials.Values.SelectMany(materials => materials.Materials)
        .Where(material => material.IsRare).Distinct().ToArray();

    /// <summary>The herb of <paramref name="herbId"/> that gathering herbs can collect, or null when none is.</summary>
    public MaterialItem? FindHerb(string herbId) => _hazardMaterials.GetValueOrDefault(PartyActionType.GatherHerbs)?.Materials
        .FirstOrDefault(herb => string.Equals(herb.Id, herbId, StringComparison.OrdinalIgnoreCase));

    public TerrainData GetTerrain(TilePosition position) => GetTile(position).Terrain;
    public IReadOnlyList<MasterDefinition> GetMasters(TilePosition position) => FindPlace(position)?.Masters ?? [];
    public IReadOnlyList<MerchantDefinition> GetMerchants(TilePosition position) => FindPlace(position)?.Merchants ?? [];
    public IReadOnlyList<ChurchDefinition> GetChurches(TilePosition position) => FindPlace(position)?.Churches ?? [];
    public IReadOnlyList<TavernDefinition> GetTaverns(TilePosition position) => FindPlace(position)?.Taverns ?? [];
    public bool HasMerchant(TilePosition position) => GetMerchants(position).Count > 0;
    public MerchantDefinition? FindBuyer(TilePosition position, Item item) =>
        GetMerchants(position).FirstOrDefault(merchant => merchant.Buys(item));
    public bool HasChurch(TilePosition position) => GetChurches(position).Count > 0;
    public IReadOnlyList<WorkshopDefinition> GetWorkshops(TilePosition position, Workshop kind) =>
        (FindPlace(position)?.Workshops?.Where(workshop => workshop.Kind == kind) ?? [])
        .Concat(IsHouseAt(position) && House!.Workstations.Contains(kind) ? [new WorkshopDefinition($"house-{kind}", $"{kind}", kind)] : [])
        .ToArray();
    public bool HasWorkshop(TilePosition position, Workshop kind) => GetWorkshops(position, kind).Count > 0;

    /// <summary>The player's house, or null while nobody started one. There is one for the whole game.</summary>
    public PlayerHouse? House { get; private set; }

    /// <summary>
    /// Whether the house can be started on <paramref name="position"/> (Ramiro, 2027-01-01): a walkable tile outside every place and
    /// outside every region, while the game has no house yet.
    /// </summary>
    public bool CanBuildHouseAt(TilePosition position) =>
        House is null && IsWalkable(position) && _tiles[position] is { Place: null, Region: null };

    private readonly HashSet<string> _housePermits = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The ids of the house types the player holds the kingdom's permission for (Ramiro, 2027-01-01). It belongs to the player, like the house.</summary>
    public IReadOnlyCollection<string> HousePermits => _housePermits;

    public bool HasHousePermit(string typeId) => _housePermits.Contains(typeId);

    public void GrantHousePermit(string typeId) => _housePermits.Add(typeId);

    /// <summary>Whether the kingdom sells house permits in the place on <paramref name="position"/>.</summary>
    public bool SellsHousePermits(TilePosition position) => FindPlace(position)?.SellsHousePermits == true;

    /// <summary>Puts the game's house on the map.</summary>
    public void PlaceHouse(PlayerHouse house)
    {
        if (House is not null || !CanBuildHouseAt(house.Position))
        {
            throw new InvalidOperationException($"A house cannot be placed at {house.Position}.");
        }

        House = house;
    }

    /// <summary>Puts back the house a save held, wherever its tile is now on the map.</summary>
    public void RestoreHouse(PlayerHouse house) => House = house;

    /// <summary>Whether the finished house stands on <paramref name="position"/>.</summary>
    public bool IsHouseAt(TilePosition position) => House is { IsBuilt: true } house && house.Position == position;

    /// <summary>Safe tiles never roll encounters: a place marked as safe, and the tile of a finished house.</summary>
    public bool IsSafe(TilePosition position) => _tiles.TryGetValue(position, out var tile) && (IsSafe(tile) || IsHouseAt(position));

    private static bool IsSafe(WorldTile tile) => tile.Place?.IsSafe == true;

    /// <summary>The place the game starts at, which every hero knows from the beginning.</summary>
    internal PlaceDefinition? StartPlace => _tiles.Values.Select(tile => tile.Place).FirstOrDefault(place => place?.IsStart == true);

    internal PlaceDefinition? FindPlace(TilePosition position) => _tiles.TryGetValue(position, out var tile) ? tile.Place : null;

    public RegionData? GetRegion(TilePosition position) => GetTile(position).Region;

    public ZoneData? GetZone(TilePosition position) => GetTile(position).Zone;

    public int GetLocationLevel(TilePosition position)
    {
        var tile = GetTile(position);
        var level = tile.Zone?.Level;
        return level is > 0 ? level.Value : throw new InvalidOperationException($"Location {position} has no valid level.");
    }

    /// <summary>What <paramref name="action"/> collects on a tile by its hazard level, when the tile's terrain allows it.</summary>
    public GatheringTable? GetHazardTable(TilePosition position, PartyActionType action)
    {
        var tile = GetTile(position);
        return _hazardMaterials.TryGetValue(action, out var materials) && GatheringAction.For(action).IsAllowedOn(tile.Terrain)
            && tile.Zone is { } zone
            ? materials.GetTable(tile.Terrain.Type, zone.Level)
            : null;
    }

    public IReadOnlyList<MaterialItem> GetHazardMaterials(TilePosition position, PartyActionType action) =>
        GetHazardTable(position, action)?.Materials ?? [];

    /// <summary>
    /// Whether the tile decides what <paramref name="action"/> collects on every cycle by its hazard level, instead of
    /// the player choosing one of the tile's materials.
    /// </summary>
    public bool DecidesGatheredMaterial(PartyActionType action) => _hazardMaterials.ContainsKey(action);

    internal GatheringBonus? GetGatheringBonus(PartyActionType action) => _hazardMaterials.GetValueOrDefault(action)?.Bonus;

    /// <summary>The material one cycle of <paramref name="action"/> collects on a tile that decides it.</summary>
    public MaterialItem? SelectGatheredMaterial(TilePosition position, PartyActionType action, IRandomSource random,
        Action<RollResult>? recordRoll = null)
    {
        return GetHazardTable(position, action)?.Select(random, recordRoll);
    }

    public IReadOnlyList<MaterialItem>? GetGatheringMaterials(TilePosition position, PartyActionType action)
    {
        return DecidesGatheredMaterial(action) ? GetHazardMaterials(position, action) : null;
    }

    public IReadOnlyList<EncounterTemplate> GetEncounters(TilePosition position, EncounterContext? context = null)
    {
        if (IsHouseAt(position))
        {
            return [];
        }

        var tile = GetTile(position);
        var contexts = context is { } selected ? new[] { selected } : Enum.GetValues<EncounterContext>();
        return contexts.SelectMany(option => GetEncountersForTile(tile, option))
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

    public EncounterTemplate? SelectRandomEncounter(TilePosition position, Action<RollResult>? recordRoll = null,
        EncounterContext context = EncounterContext.Travel, int? secondaryPoolChance = null)
    {
        var tile = GetTile(position);
        var pools = GetEncounterPools(tile, context);
        var tilePool = GetTilePool(tile, context);
        if (tilePool is not null && (pools.Count == 0 || RollTileShare(tile, tilePool, recordRoll)))
        {
            return EncounterWeights.Select(tilePool.Encounters, tilePool.Chances, _randomSource, recordRoll);
        }

        if (pools.Count == 0)
        {
            return null;
        }

        var pool = pools[0];
        if (pools.Count > 1)
        {
            var secondaryChance = secondaryPoolChance ?? EncounterTuningConfig.Default.SecondaryPoolChance;
            var sourceRoll = _randomSource.NextInclusive(1, 100);
            var useSecondary = sourceRoll <= secondaryChance;
            pool = useSecondary ? pools[1] : pools[0];
            recordRoll?.Invoke(new RollResult(RollKind.EncounterSource, sourceRoll, 1, 100,
                Threshold: secondaryChance, Success: useSecondary, Subject: pool.Source));
        }

        return EncounterWeights.Select(pool.Encounters, pool.Chances, _randomSource, recordRoll);
    }

    /// <summary>Whether a hero can tame at <paramref name="position"/>: the tile has a level and its region or terrain lists animals.</summary>
    public bool HasTamableAnimals(TilePosition position) => GetTile(position).Zone is not null && GetTamablePools(GetTile(position)).Count > 0;

    /// <summary>
    /// The id of the animal a successful taming at <paramref name="position"/> brings, or null when nothing can be tamed there.
    /// The region's list and the terrain's are picked as the encounter lists are: with both, the terrain's is used
    /// <paramref name="secondaryPoolChance"/>% of the time; then one animal is drawn by the chances of the picked list.
    /// </summary>
    public string? SelectTamableCreature(TilePosition position, int secondaryPoolChance, Action<RollResult>? recordRoll = null)
    {
        var pools = GetTamablePools(GetTile(position));
        if (pools.Count == 0)
        {
            return null;
        }

        var pool = pools[0];
        if (pools.Count > 1)
        {
            var sourceRoll = _randomSource.NextInclusive(1, 100);
            var useSecondary = sourceRoll <= secondaryPoolChance;
            pool = useSecondary ? pools[1] : pools[0];
            recordRoll?.Invoke(new RollResult(RollKind.EncounterSource, sourceRoll, 1, 100,
                Threshold: secondaryPoolChance, Success: useSecondary, Subject: useSecondary ? "Terrain" : "Region"));
        }

        var ids = pool.CreatureIds;
        return ids[EncounterWeights.SelectIndex(ids, pool.Chances, _randomSource, RollKind.AnimalSelection, recordRoll, index => ids[index])];
    }

    /// <summary>The region's animals first and the terrain's second, leaving out a list that is empty.</summary>
    private static IReadOnlyList<TamableAnimals> GetTamablePools(WorldTile tile) =>
        new[] { tile.Region?.Tamables ?? TamableAnimals.None, tile.Terrain.Tamables }.Where(pool => !pool.IsEmpty).ToArray();

    /// <summary>The encounter exploring <paramref name="level"/> of a place meets, honoring the chance of each one.</summary>
    public EncounterTemplate SelectExplorationEncounter(PlaceLevel level, Action<RollResult>? recordRoll = null) =>
        EncounterWeights.Select(level.Encounters, level.EncounterChances, _randomSource, recordRoll);

    /// <summary>Picks which creatures of <paramref name="encounter"/> take part when it starts outside exploration.</summary>
    public EncounterTemplate DrawCreatures(EncounterTemplate encounter, Action<RollResult>? recordRoll = null,
        EncounterTuningConfig? tuning = null) => EncounterCreatureDraw.Draw(encounter, _randomSource, recordRoll, tuning);

    public float GetEncounterProbability(TilePosition position, float baseProbability, EncounterPolicy policy,
        EncounterContext context = EncounterContext.Travel)
    {
        var tile = GetTile(position);
        if (IsHouseAt(position) || GetEncountersForTile(tile, context).Count == 0)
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

    private bool RollTileShare(WorldTile tile, EncounterPool tilePool, Action<RollResult>? recordRoll)
    {
        var roll = _randomSource.NextInclusive(1, 100);
        var useTile = roll <= tile.TileEncounterShare;
        recordRoll?.Invoke(new RollResult(RollKind.EncounterSource, roll, 1, 100,
            Threshold: (float)tile.TileEncounterShare, Success: useTile, Subject: tilePool.Source));
        return useTile;
    }

    private static IReadOnlyList<EncounterTemplate> GetEncountersForTile(WorldTile tile, EncounterContext context)
    {
        var pools = GetEncounterPools(tile, context).ToList();
        if (GetTilePool(tile, context) is { } tilePool)
        {
            pools.Add(tilePool);
        }

        return pools.SelectMany(pool => pool.Encounters)
            .DistinctBy(encounter => encounter.Id, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// <summary>
    /// The encounter lists that can start on <paramref name="tile"/>, the main one first and the one used 10% of the time
    /// second. A place without encounters is treated as having no list. Exploring only happens at a place and uses only the
    /// place's own encounters (its first level stands for all of them here: see <see cref="SelectExplorationEncounter"/>);
    /// elsewhere a place with encounters replaces the others, and without one the region's list and the terrain's apply.
    /// With a single list, that list is always used.
    /// </summary>
    private static IReadOnlyList<EncounterPool> GetEncounterPools(WorldTile tile, EncounterContext context)
    {
        if (tile.Zone is null || IsSafe(tile))
        {
            return [];
        }

        var place = tile.Place?.Encounters is { Count: > 0 } placeEncounters
            ? new EncounterPool("Place", placeEncounters, tile.Place.EncounterChances)
            : null;
        var region = tile.Region is { Encounters.Count: > 0 }
            ? new EncounterPool("Region", tile.Region.Encounters, tile.Region.EncounterChances)
            : null;
        var terrain = tile.TerrainEncounters.Count > 0
            ? new EncounterPool("Terrain", tile.TerrainEncounters, tile.TerrainEncounterChances)
            : null;
        if (place is not null)
        {
            return [place];
        }

        return context == EncounterContext.Exploration ? [] : DistinctPools(region, terrain);
    }

    /// <summary>
    /// The encounters created for this exact tile. They take part only in travel and gathering draws and only when the tile has
    /// no place: a place always wins. They are drawn <see cref="WorldTile.TileEncounterShare"/>% of the time; the rest of the
    /// draws follow the region and terrain lists, and with neither of them the tile's list is always used.
    /// </summary>
    private static EncounterPool? GetTilePool(WorldTile tile, EncounterContext context) =>
        context == EncounterContext.Travel && tile.Place is null && tile.Zone is not null && tile.TileEncounters.Count > 0
            ? new EncounterPool("Tile", tile.TileEncounters, tile.TileEncounterChances)
            : null;

    private static IReadOnlyList<EncounterPool> DistinctPools(EncounterPool? main, EncounterPool? secondary) =>
        (main, secondary) switch
        {
            (null, null) => [],
            (null, _) => [secondary],
            (_, null) => [main],
            _ => main.SameAs(secondary) ? [main] : [main, secondary]
        };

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
