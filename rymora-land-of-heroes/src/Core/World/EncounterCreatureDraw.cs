using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

/// <summary>Decides how many creatures of an encounter come out when it starts outside exploration, and which ones.</summary>
public static class EncounterCreatureDraw
{
    public const int OneCreatureChance = 94;
    public const int TwoCreaturesChance = 5;

    /// <summary>
    /// 94% one creature, 5% two, 1% all of them. Creatures are drawn at random from the encounter without picking the
    /// same slot twice, so only an encounter with repeated creatures can bring a creature twice. A draw larger than
    /// the encounter brings every creature it has.
    /// </summary>
    public static EncounterTemplate Draw(EncounterTemplate encounter, IRandomSource random, Action<RollResult>? recordRoll)
    {
        var available = encounter.Monsters.Count;
        var roll = random.NextInclusive(1, 100);
        var wanted = roll switch
        {
            <= OneCreatureChance => 1,
            <= OneCreatureChance + TwoCreaturesChance => 2,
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
