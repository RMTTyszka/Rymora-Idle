using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

/// <summary>
/// The chance of mining one ore level. When several ores share that level, a second roll picks one of them evenly.
/// </summary>
public sealed record OreChance
{
    public OreChance(IReadOnlyList<MaterialItem> ores, int percentage, bool isRare = false)
    {
        if (ores.Count == 0 || ores.Any(ore => ore.Level != ores[0].Level))
        {
            throw new ArgumentException("An ore chance requires at least one ore, all of the same level.", nameof(ores));
        }

        Ores = ores;
        Percentage = percentage;
        IsRare = isRare;
    }

    public OreChance(MaterialItem ore, int percentage, bool isRare = false) : this([ore], percentage, isRare)
    {
    }

    public IReadOnlyList<MaterialItem> Ores { get; }
    public int Percentage { get; }
    public bool IsRare { get; }
    public int Level => Ores[0].Level;
    public string Name => string.Join(" / ", Ores.Select(ore => ore.Name));

    /// <summary>The ore this chance yields, rolling between the ores that share its level.</summary>
    public MaterialItem Select(IRandomSource random, Action<RollResult>? recordRoll)
    {
        if (Ores.Count == 1)
        {
            return Ores[0];
        }

        var roll = random.NextInclusive(1, Ores.Count);
        var ore = Ores[roll - 1];
        recordRoll?.Invoke(new RollResult(RollKind.OreSelection, roll, 1, Ores.Count, Subject: ore.Name));
        return ore;
    }
}

public sealed class MiningTable
{
    public MiningTable(IEnumerable<OreChance> chances)
    {
        var entries = chances.ToArray();
        var common = entries.Where(entry => !entry.IsRare).ToArray();
        var ores = entries.SelectMany(entry => entry.Ores).ToArray();
        if (common.Length is < 1 or > 3 || entries.Length - common.Length > 1
            || entries.Any(entry => entry.Percentage is < 1 or > 100 || (entry.IsRare && (entry.Percentage != 1 || entry.Ores.Count != 1)))
            || entries.Sum(entry => entry.Percentage) != 100
            || common.Select(entry => entry.Level).Distinct().Count() != common.Length
            || ores.Select(ore => ore.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != ores.Length)
        {
            throw new ArgumentException("A mining table requires one to three common ore levels, at most one rare ore at 1%, and must total 100%.", nameof(chances));
        }

        Chances = Array.AsReadOnly(entries);
        Materials = Array.AsReadOnly(ores);
    }

    public IReadOnlyList<OreChance> Chances { get; }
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
                recordRoll?.Invoke(new RollResult(RollKind.OreSelection, roll, 1, 100, Subject: entry.Name));
                return entry.Select(random, recordRoll);
            }
        }

        throw new InvalidOperationException($"Ore roll {roll} was outside the percentage table.");
    }
}
