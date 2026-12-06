using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

public static class EncounterWeights
{
    public static IReadOnlyList<double> Resolve(
        IReadOnlyList<EncounterTemplate> encounters, IReadOnlyDictionary<string, double>? configured)
    {
        var weights = new Dictionary<string, double>(configured ?? new Dictionary<string, double>(), StringComparer.OrdinalIgnoreCase);
        var ids = encounters.Select(encounter => encounter.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (ids.Count != encounters.Count || weights.Keys.Any(id => !ids.Contains(id))
            || weights.Values.Any(value => !double.IsFinite(value) || value < 0 || value > 100))
            throw new ArgumentException("Invalid or duplicate encounter percentage.");

        var specified = weights.Values.Sum();
        var unspecified = encounters.Count - weights.Count;
        if (specified > 100.0000001 || (encounters.Count > 0 && unspecified == 0 && Math.Abs(specified - 100) > 0.0000001))
            throw new ArgumentException("Encounter percentages must not exceed 100% and must total 100% when all are specified.");

        var remaining = unspecified == 0 ? 0 : Math.Max(0, 100 - specified) / unspecified;
        return encounters.Select(encounter => weights.TryGetValue(encounter.Id, out var value) ? value : remaining).ToArray();
    }

    public static EncounterTemplate Select(IReadOnlyList<EncounterTemplate> encounters,
        IReadOnlyDictionary<string, double>? configured, IRandomSource random, Action<RollResult>? recordRoll)
    {
        var percentages = Resolve(encounters, configured);
        if (configured is null || configured.Count == 0)
        {
            var index = random.NextInclusive(0, encounters.Count - 1);
            var selected = encounters[index];
            recordRoll?.Invoke(new RollResult(RollKind.EncounterSelection, index, 0, encounters.Count - 1, Subject: selected.Name));
            return selected;
        }

        const int maximum = 1_000_000;
        var roll = random.NextInclusive(1, maximum);
        double cumulative = 0;
        for (var i = 0; i < encounters.Count; i++)
        {
            cumulative += percentages[i];
            if (roll <= cumulative * maximum / 100 || i == encounters.Count - 1)
            {
                recordRoll?.Invoke(new RollResult(RollKind.EncounterSelection, roll, 1, maximum, Subject: encounters[i].Name));
                return encounters[i];
            }
        }

        throw new InvalidOperationException("Could not select an encounter.");
    }
}
