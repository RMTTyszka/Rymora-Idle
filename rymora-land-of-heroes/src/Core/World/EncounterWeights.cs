using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

/// <summary>
/// The chance each entry of a list has to be picked: the configured percentages, with whatever is left shared equally by the
/// entries that have none. Encounter lists and the animals a terrain lets a hero tame follow the same rule.
/// </summary>
public static class EncounterWeights
{
    public static IReadOnlyList<double> Resolve(
        IReadOnlyList<EncounterTemplate> encounters, IReadOnlyDictionary<string, double>? configured) =>
        Resolve(encounters.Select(encounter => encounter.Id).ToArray(), configured);

    public static IReadOnlyList<double> Resolve(IReadOnlyList<string> entryIds, IReadOnlyDictionary<string, double>? configured)
    {
        var weights = new Dictionary<string, double>(configured ?? new Dictionary<string, double>(), StringComparer.OrdinalIgnoreCase);
        var ids = entryIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (ids.Count != entryIds.Count || weights.Keys.Any(id => !ids.Contains(id))
            || weights.Values.Any(value => !double.IsFinite(value) || value < 0 || value > 100))
            throw new ArgumentException("Invalid or duplicate encounter percentage.");

        var specified = weights.Values.Sum();
        var unspecified = entryIds.Count - weights.Count;
        if (specified > 100.0000001 || (entryIds.Count > 0 && unspecified == 0 && Math.Abs(specified - 100) > 0.0000001))
            throw new ArgumentException("Encounter percentages must not exceed 100% and must total 100% when all are specified.");

        var remaining = unspecified == 0 ? 0 : Math.Max(0, 100 - specified) / unspecified;
        return entryIds.Select(id => weights.TryGetValue(id, out var value) ? value : remaining).ToArray();
    }

    public static EncounterTemplate Select(IReadOnlyList<EncounterTemplate> encounters,
        IReadOnlyDictionary<string, double>? configured, IRandomSource random, Action<RollResult>? recordRoll)
    {
        var index = SelectIndex(encounters.Select(encounter => encounter.Id).ToArray(), configured, random, RollKind.EncounterSelection,
            recordRoll, position => encounters[position].Name);
        return encounters[index];
    }

    /// <summary>Picks one entry of <paramref name="entryIds"/>: by the configured percentages, or evenly when none is configured.</summary>
    public static int SelectIndex(IReadOnlyList<string> entryIds, IReadOnlyDictionary<string, double>? configured, IRandomSource random,
        RollKind kind, Action<RollResult>? recordRoll, Func<int, string?> nameOf)
    {
        var percentages = Resolve(entryIds, configured);
        if (configured is null || configured.Count == 0)
        {
            var index = random.NextInclusive(0, entryIds.Count - 1);
            recordRoll?.Invoke(new RollResult(kind, index, 0, entryIds.Count - 1, Subject: nameOf(index)));
            return index;
        }

        const int maximum = 1_000_000;
        var roll = random.NextInclusive(1, maximum);
        double cumulative = 0;
        for (var i = 0; i < entryIds.Count; i++)
        {
            cumulative += percentages[i];
            if (roll <= cumulative * maximum / 100 || i == entryIds.Count - 1)
            {
                recordRoll?.Invoke(new RollResult(kind, roll, 1, maximum, Subject: nameOf(i)));
                return i;
            }
        }

        throw new InvalidOperationException("Could not select an entry.");
    }
}
