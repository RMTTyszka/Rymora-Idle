using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

/// <summary>
/// The chance of collecting one material level, common or rare. When several materials share that level, a second roll
/// picks one of them evenly.
/// </summary>
public sealed record MaterialChance
{
    public MaterialChance(IReadOnlyList<MaterialItem> materials, int percentage)
    {
        if (materials.Count == 0
            || materials.Any(material => material.Level != materials[0].Level || material.IsRare != materials[0].IsRare))
        {
            throw new ArgumentException("A material chance requires at least one material, all of the same level and rarity.", nameof(materials));
        }

        Materials = materials;
        Percentage = percentage;
    }

    public MaterialChance(MaterialItem material, int percentage) : this([material], percentage)
    {
    }

    public IReadOnlyList<MaterialItem> Materials { get; }
    public int Percentage { get; }
    public bool IsRare => Materials[0].IsRare;
    public int Level => Materials[0].Level;
    public string Name => string.Join(" / ", Materials.Select(material => material.Name));

    /// <summary>The material this chance yields, rolling between the materials that share its level.</summary>
    public MaterialItem Select(IRandomSource random, Action<RollResult>? recordRoll)
    {
        if (Materials.Count == 1)
        {
            return Materials[0];
        }

        var roll = random.NextInclusive(1, Materials.Count);
        var material = Materials[roll - 1];
        recordRoll?.Invoke(new RollResult(RollKind.MaterialSelection, roll, 1, Materials.Count, Subject: material.Name));
        return material;
    }
}

/// <summary>
/// What one cycle of a gathering action collects: one to three common material levels and at most one rare level,
/// totalling 100%.
/// </summary>
public sealed class GatheringTable
{
    public GatheringTable(IEnumerable<MaterialChance> chances)
    {
        var entries = chances.ToArray();
        var common = entries.Where(entry => !entry.IsRare).ToArray();
        var materials = entries.SelectMany(entry => entry.Materials).ToArray();
        if (common.Length is < 1 or > 3 || entries.Length - common.Length > 1
            || entries.Any(entry => entry.Percentage is < 1 or > 100)
            || entries.Sum(entry => entry.Percentage) != 100
            || common.Select(entry => entry.Level).Distinct().Count() != common.Length
            || materials.Select(material => (material.Name.ToUpperInvariant(), material.Level)).Distinct().Count() != materials.Length)
        {
            throw new ArgumentException("A gathering table requires one to three common material levels, at most one rare level, and must total 100%.", nameof(chances));
        }

        Chances = Array.AsReadOnly(entries);
        Materials = Array.AsReadOnly(materials);
    }

    public IReadOnlyList<MaterialChance> Chances { get; }
    public IReadOnlyList<MaterialItem> Materials { get; }

    public MaterialItem Select(IRandomSource random, Action<RollResult>? recordRoll = null)
    {
        if (Chances.Count == 1)
        {
            return Chances[0].Select(random, recordRoll);
        }

        var roll = random.NextInclusive(1, 100);
        var upperBound = 0;
        foreach (var entry in Chances)
        {
            upperBound += entry.Percentage;
            if (roll <= upperBound)
            {
                recordRoll?.Invoke(new RollResult(RollKind.MaterialSelection, roll, 1, 100, Subject: entry.Name));
                return entry.Select(random, recordRoll);
            }
        }

        throw new InvalidOperationException($"Material roll {roll} was outside the percentage table.");
    }
}
