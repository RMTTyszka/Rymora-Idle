using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

public sealed record GatheringBonus(MaterialItem Material, int ChancePercent);

/// <summary>
/// What a gathering action collects on a tile, by the tile's hazard level: the three highest common material levels up
/// to it, plus the rare material that covers it. Materials grow everywhere or only on the terrains each one lists.
/// Materials without a level of their own (herbs) take the three levels the hazard reaches and any of the terrain's
/// common materials can come out at each of them; rare ones come out at the hazard level.
/// </summary>
public sealed class HazardMaterials
{
    private readonly GatheringChances _chances;
    private readonly IReadOnlyList<MaterialItem> _everywhere;
    private readonly IReadOnlyDictionary<TerrainType, IReadOnlyList<MaterialItem>>? _byTerrain;
    private readonly bool _levelFromHazard;
    private readonly Dictionary<(TerrainType?, int), GatheringTable?> _tables = new();

    private HazardMaterials(GatheringChances chances, IReadOnlyList<MaterialItem> everywhere,
        IReadOnlyDictionary<TerrainType, IReadOnlyList<MaterialItem>>? byTerrain = null, bool levelFromHazard = false,
        GatheringBonus? bonus = null)
    {
        if (!chances.IsValid)
            throw new ArgumentException("Gathering chances need one list per level count, each totalling 100 and leaving room for the rare chance.", nameof(chances));

        _chances = chances;
        _everywhere = everywhere;
        _byTerrain = byTerrain;
        _levelFromHazard = levelFromHazard;
        Bonus = bonus;
    }

    public static HazardMaterials Everywhere(IEnumerable<MaterialItem> materials, GatheringChances chances, GatheringBonus? bonus = null) =>
        new(chances, materials.ToArray(), bonus: bonus);

    /// <summary>
    /// Only the materials of the tile's terrain can be collected there, and they have no level of their own: the level
    /// of what is collected comes from the hazard level, following the chances of the three levels it reaches.
    /// </summary>
    public static HazardMaterials ByTerrainAtHazardLevel(IReadOnlyDictionary<TerrainType, IReadOnlyList<MaterialItem>> materials,
        GatheringChances chances, GatheringBonus? bonus = null) =>
        new(chances, [], materials, levelFromHazard: true, bonus: bonus);

    /// <summary>Extra material that can accompany a successful collection.</summary>
    public GatheringBonus? Bonus { get; }

    /// <summary>Every material eligible as a primary reward for this action.</summary>
    public IEnumerable<MaterialItem> Materials => _byTerrain is null ? _everywhere : _byTerrain.Values.SelectMany(materials => materials).Distinct();

    public GatheringTable? GetTable(TerrainType terrain, int hazard)
    {
        var key = (_byTerrain is null ? (TerrainType?)null : terrain, hazard);
        if (!_tables.TryGetValue(key, out var table))
        {
            var candidates = _byTerrain is null ? _everywhere : _byTerrain.GetValueOrDefault(terrain) ?? [];
            table = _levelFromHazard ? BuildTableAtHazardLevel(hazard, candidates) : BuildTable(hazard, candidates);
            _tables[key] = table;
        }

        return table;
    }

    private GatheringTable? BuildTable(int hazard, IReadOnlyList<MaterialItem> candidates)
    {
        var levels = candidates.Where(material => !material.IsRare && material.Level <= hazard)
            .GroupBy(material => material.Level).OrderByDescending(level => level.Key).Take(_chances.LevelChances.Count)
            .OrderBy(level => level.Key).Select(SortByName).ToArray();
        if (levels.Length == 0)
        {
            return null;
        }

        var rare = _chances.RareChance > 0 ? FindRare(hazard, candidates) : null;
        var percentages = _chances.LevelChances[levels.Length - 1];
        var chances = levels.Select((level, index) =>
            new MaterialChance(level, percentages[index] - (rare is not null && index == levels.Length - 1 ? _chances.RareChance : 0))).ToList();
        if (rare is not null)
        {
            chances.Add(new MaterialChance(rare, _chances.RareChance));
        }

        return new GatheringTable(chances);
    }

    /// <summary>
    /// Every common candidate can come out at each of the hazard level and the two below it (fewer near level 1), with
    /// the oldest level taking the first percentage of the list for that many levels. Rare candidates have no level to
    /// cover hazard levels with: they are collected at the hazard level itself, taking the rare chance from that newest
    /// level and splitting it evenly.
    /// </summary>
    private GatheringTable? BuildTableAtHazardLevel(int hazard, IReadOnlyList<MaterialItem> candidates)
    {
        var common = candidates.Where(material => !material.IsRare).ToArray();
        if (common.Length == 0 || hazard < 1)
        {
            return null;
        }

        var levelCount = Math.Min(_chances.LevelChances.Count, hazard);
        var percentages = _chances.LevelChances[levelCount - 1];
        var rare = _chances.RareChance > 0 ? candidates.Where(material => material.IsRare).ToArray() : [];
        var chances = Enumerable.Range(0, levelCount).Select(index =>
        {
            var isNewest = index == levelCount - 1;
            return new MaterialChance(AtLevel(common, hazard - levelCount + 1 + index),
                percentages[index] - (rare.Length > 0 && isNewest ? _chances.RareChance : 0));
        }).ToList();
        if (rare.Length > 0)
        {
            chances.Add(new MaterialChance(AtLevel(rare, hazard), _chances.RareChance));
        }

        return new GatheringTable(chances);
    }

    private static MaterialItem[] AtLevel(IEnumerable<MaterialItem> materials, int level) =>
        SortByName(materials).Select(material => material with { Level = level }).ToArray();

    /// <summary>
    /// A rare material covers the hazard levels from the previous rare level up to its own, so the one for a hazard level
    /// is the lowest rare level at or above it.
    /// </summary>
    private static IReadOnlyList<MaterialItem>? FindRare(int hazard, IReadOnlyList<MaterialItem> candidates) =>
        candidates.Where(material => material.IsRare && material.Level >= hazard)
            .GroupBy(material => material.Level).OrderBy(level => level.Key).Select(SortByName).FirstOrDefault();

    private static MaterialItem[] SortByName(IEnumerable<MaterialItem> materials) =>
        materials.OrderBy(material => material.Name, StringComparer.Ordinal).ToArray();
}
