using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

/// <summary>Decides how many creatures of an encounter come out when it starts outside exploration, and which ones.</summary>
public static class EncounterCreatureDraw
{
    /// <summary>
    /// The configured chances select one creature, two, or the whole encounter. Creatures are drawn without picking the
    /// same slot twice, so only an encounter with repeated creatures can bring a creature twice. A draw larger than
    /// the encounter brings every creature it has.
    /// </summary>
    public static EncounterTemplate Draw(EncounterTemplate encounter, IRandomSource random, Action<RollResult>? recordRoll,
        EncounterTuningConfig? tuning = null)
    {
        tuning ??= EncounterTuningConfig.Default;
        var available = encounter.Monsters.Count;
        var roll = random.NextInclusive(1, 100);
        var wanted = roll switch
        {
            _ when roll <= tuning.OneCreatureChance => 1,
            _ when roll <= tuning.OneCreatureChance + tuning.TwoCreaturesChance => 2,
            _ => available
        };
        var count = Math.Min(wanted, available);
        recordRoll?.Invoke(new RollResult(RollKind.EncounterCreatures, roll, 1, 100, Subject: $"{count} of {available}"));
        if (count == available)
        {
            return encounter;
        }

        var slots = Enumerable.Range(0, available).ToList();
        var chosen = new List<int>();
        while (chosen.Count < count)
        {
            var pick = random.NextInclusive(0, slots.Count - 1);
            chosen.Add(slots[pick]);
            slots.RemoveAt(pick);
        }

        return encounter with { Monsters = chosen.Order().Select(slot => encounter.Monsters[slot]).ToArray() };
    }
}
