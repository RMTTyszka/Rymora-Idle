using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

/// <summary>
/// What a gathering action collects on a tile, by the tile's hazard level: the three highest common material levels up
/// to it, plus the rare material that covers it. Materials grow everywhere or only on the terrains each one lists.
/// </summary>
public sealed class HazardMaterials
{
    private readonly GatheringChances _chances;
    private readonly IReadOnlyList<MaterialItem> _everywhere;
    private readonly IReadOnlyDictionary<TerrainType, IReadOnlyList<MaterialItem>>? _byTerrain;
    private readonly Dictionary<(TerrainType?, int), GatheringTable?> _tables = new();

    private HazardMaterials(GatheringChances chances, IReadOnlyList<MaterialItem> everywhere,
        IReadOnlyDictionary<TerrainType, IReadOnlyList<MaterialItem>>? byTerrain = null)
    {
        if (!chances.IsValid)
            throw new ArgumentException("Gathering chances need one list per level count, each totalling 100 and leaving room for the rare chance.", nameof(chances));

        _chances = chances;
        _everywhere = everywhere;
        _byTerrain = byTerrain;
    }

    public static HazardMaterials Everywhere(IEnumerable<MaterialItem> materials, GatheringChances chances) =>
        new(chances, materials.ToArray());

    /// <summary>Only the materials of the tile's terrain can be collected there.</summary>
    public static HazardMaterials ByTerrain(IReadOnlyDictionary<TerrainType, IReadOnlyList<MaterialItem>> materials, GatheringChances chances) =>
        new(chances, [], materials);

    /// <summary>Every material this action can collect somewhere.</summary>
    public IEnumerable<MaterialItem> Materials => _byTerrain is null ? _everywhere : _byTerrain.Values.SelectMany(materials => materials).Distinct();

    public GatheringTable? GetTable(TerrainType terrain, int hazard)
    {
        var key = (_byTerrain is null ? (TerrainType?)null : terrain, hazard);
        if (!_tables.TryGetValue(key, out var table))
        {
            var candidates = _byTerrain is null ? _everywhere : _byTerrain.GetValueOrDefault(terrain) ?? [];
            table = BuildTable(hazard, candidates);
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
    /// A rare material covers the hazard levels from the previous rare level up to its own, so the one for a hazard level
    /// is the lowest rare level at or above it.
    /// </summary>
    private static IReadOnlyList<MaterialItem>? FindRare(int hazard, IReadOnlyList<MaterialItem> candidates) =>
        candidates.Where(material => material.IsRare && material.Level >= hazard)
            .GroupBy(material => material.Level).OrderBy(level => level.Key).Select(SortByName).FirstOrDefault();

    private static MaterialItem[] SortByName(IEnumerable<MaterialItem> materials) =>
        materials.OrderBy(material => material.Name, StringComparer.Ordinal).ToArray();
}
