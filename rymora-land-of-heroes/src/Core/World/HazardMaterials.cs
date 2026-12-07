using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

/// <summary>
/// What a gathering action collects by the tile's hazard level, everywhere or only on the terrains each material grows on.
/// </summary>
public sealed class HazardMaterials
{
    private readonly Func<int, IReadOnlyList<MaterialItem>, GatheringTable?> _buildTable;
    private readonly IReadOnlyList<MaterialItem> _everywhere;
    private readonly IReadOnlyDictionary<TerrainType, IReadOnlyList<MaterialItem>>? _byTerrain;
    private readonly Dictionary<(TerrainType?, int), GatheringTable?> _tables = new();

    private HazardMaterials(Func<int, IReadOnlyList<MaterialItem>, GatheringTable?> buildTable, IReadOnlyList<MaterialItem> everywhere,
        IReadOnlyDictionary<TerrainType, IReadOnlyList<MaterialItem>>? byTerrain = null)
    {
        _buildTable = buildTable;
        _everywhere = everywhere;
        _byTerrain = byTerrain;
    }

    /// <summary>Each hazard level collects only the materials of its own level, as hunting does.</summary>
    public static HazardMaterials OwnLevel(IEnumerable<MaterialItem> materials) =>
        new((hazard, candidates) => BuildTable(candidates.Where(material => material.Level == hazard), [[100]]), materials.ToArray());

    /// <summary>
    /// Each hazard level collects the three highest material levels up to it, the newest being the rarest, as
    /// <paramref name="levelChances"/> sets for one, two or three levels.
    /// </summary>
    public static HazardMaterials UpToHazard(IEnumerable<MaterialItem> materials, IReadOnlyList<IReadOnlyList<int>> levelChances) =>
        new((hazard, candidates) => BuildUpToHazard(hazard, candidates, levelChances), materials.ToArray());

    /// <summary>As <see cref="UpToHazard"/>, choosing only among the materials of the tile's terrain.</summary>
    public static HazardMaterials UpToHazardByTerrain(IReadOnlyDictionary<TerrainType, IReadOnlyList<MaterialItem>> materials,
        IReadOnlyList<IReadOnlyList<int>> levelChances) =>
        new((hazard, candidates) => BuildUpToHazard(hazard, candidates, levelChances), [], materials);

    public GatheringTable? GetTable(TerrainType terrain, int hazard)
    {
        var key = (_byTerrain is null ? (TerrainType?)null : terrain, hazard);
        if (!_tables.TryGetValue(key, out var table))
        {
            var candidates = _byTerrain is null ? _everywhere : _byTerrain.GetValueOrDefault(terrain) ?? [];
            table = _buildTable(hazard, candidates);
            _tables[key] = table;
        }

        return table;
    }

    private static GatheringTable? BuildUpToHazard(int hazard, IReadOnlyList<MaterialItem> candidates, IReadOnlyList<IReadOnlyList<int>> levelChances) =>
        BuildTable(candidates.Where(material => material.Level <= hazard)
            .GroupBy(material => material.Level).OrderByDescending(level => level.Key).Take(levelChances.Count).SelectMany(level => level),
            levelChances);

    private static GatheringTable? BuildTable(IEnumerable<MaterialItem> materials, IReadOnlyList<IReadOnlyList<int>> levelChances)
    {
        var levels = materials.GroupBy(material => material.Level).OrderBy(level => level.Key)
            .Select(level => level.OrderBy(material => material.Name, StringComparer.Ordinal).ToArray()).ToArray();
        if (levels.Length == 0)
        {
            return null;
        }

        var chances = levelChances[levels.Length - 1];
        return new GatheringTable(levels.Select((level, index) => new MaterialChance(level, chances[index])), RollKind.MaterialSelection);
    }
}
