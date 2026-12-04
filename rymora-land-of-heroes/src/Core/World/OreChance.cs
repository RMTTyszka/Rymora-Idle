using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

public sealed record OreChance(MaterialItem Material, int Percentage, bool IsRare = false);

public sealed class MiningTable
{
    public MiningTable(IEnumerable<OreChance> chances)
    {
        var entries = chances.ToArray();
        var common = entries.Where(entry => !entry.IsRare).ToArray();
        if (common.Length is < 1 or > 3 || entries.Length - common.Length > 1
            || entries.Any(entry => entry.Percentage is < 1 or > 100 || (entry.IsRare && entry.Percentage != 1))
            || entries.Sum(entry => entry.Percentage) != 100
            || common.Select(entry => entry.Material.Level).Distinct().Count() != common.Length
            || entries.Select(entry => entry.Material.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != entries.Length)
        {
            throw new ArgumentException("A mining table requires one to three common ores of distinct levels, at most one rare ore at 1%, and must total 100%.", nameof(chances));
        }

        Chances = Array.AsReadOnly(entries);
        Materials = Array.AsReadOnly(entries.Select(entry => entry.Material).ToArray());
    }

    public IReadOnlyList<OreChance> Chances { get; }
    public IReadOnlyList<MaterialItem> Materials { get; }

    public MaterialItem Select(IRandomSource random, Action<RollResult>? recordRoll = null)
    {
        if (Chances.Count == 1)
        {
            return Chances[0].Material;
        }

        var roll = random.NextInclusive(1, 100);
        var upperBound = 0;
        foreach (var entry in Chances)
        {
            upperBound += entry.Percentage;
            if (roll <= upperBound)
            {
                recordRoll?.Invoke(new RollResult(RollKind.OreSelection, roll, 1, 100, Subject: entry.Material.Name));
                return entry.Material;
            }
        }

        throw new InvalidOperationException($"Ore roll {roll} was outside the percentage table.");
    }
}
