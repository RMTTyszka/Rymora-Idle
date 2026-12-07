using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

/// <summary>
/// The materials a gathering action collects by the tile's hazard level. When several materials share that level, each
/// cycle rolls one of them evenly.
/// </summary>
public sealed class HazardMaterials
{
    private readonly IReadOnlyDictionary<int, IReadOnlyList<MaterialItem>> _byLevel;

    public HazardMaterials(IEnumerable<MaterialItem> materials)
    {
        _byLevel = materials.GroupBy(material => material.Level)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<MaterialItem>)group.OrderBy(material => material.Name, StringComparer.Ordinal).ToArray());
    }

    public IReadOnlyCollection<int> Levels => _byLevel.Keys.ToArray();

    public IReadOnlyList<MaterialItem> GetMaterials(int level) => _byLevel.GetValueOrDefault(level) ?? [];

    public MaterialItem? Select(int level, IRandomSource random, Action<RollResult>? recordRoll = null)
    {
        var materials = GetMaterials(level);
        if (materials.Count <= 1)
        {
            return materials.FirstOrDefault();
        }

        var roll = random.NextInclusive(1, materials.Count);
        var material = materials[roll - 1];
        recordRoll?.Invoke(new RollResult(RollKind.MaterialSelection, roll, 1, materials.Count, Subject: material.Name));
        return material;
    }
}
