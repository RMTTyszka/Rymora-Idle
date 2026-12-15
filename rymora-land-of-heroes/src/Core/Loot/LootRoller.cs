using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Loot;

/// <summary>Rolls what dead monsters drop: every entry of a drop list rolls once, on its own chance.</summary>
public sealed class LootRoller
{
    /// <summary>Roll steps per percent, so chances with up to four decimals keep their exact value.</summary>
    private const int StepsPerPercent = 10_000;
    private const int RollSteps = (int)(ItemDrop.MaximumChance * StepsPerPercent);

    private readonly IRandomSource _random;

    public LootRoller(IRandomSource random)
    {
        _random = random;
    }

    /// <summary>The items that dropped, one stack per item.</summary>
    public IReadOnlyList<Item> Roll(IEnumerable<IReadOnlyList<ItemDrop>> dropLists) =>
        Roll(dropLists.Select(drops => (Monster: (Creature?)null, Drops: drops)), recordRoll: null);

    /// <summary>The items that dropped, one stack per item, noting every roll of <paramref name="recordRoll"/> with the monster that dropped it.</summary>
    public IReadOnlyList<Item> Roll(IEnumerable<(Creature? Monster, IReadOnlyList<ItemDrop> Drops)> sources, Action<RollResult>? recordRoll)
    {
        var loot = new Inventory();
        foreach (var (monster, drops) in sources)
        {
            foreach (var drop in drops.Where(drop => Drops(drop, monster, recordRoll)))
            {
                loot.AddItem(Item.FromTemplate(drop.Item, drop.Quantity));
            }
        }

        return loot.Items;
    }

    private bool Drops(ItemDrop drop, Creature? monster, Action<RollResult>? recordRoll)
    {
        var roll = _random.NextInclusive(1, RollSteps);
        var threshold = Math.Round(drop.ChancePercent * StepsPerPercent, MidpointRounding.AwayFromZero);
        var dropped = roll <= threshold;
        recordRoll?.Invoke(new RollResult(RollKind.LootDrop, roll, 1, RollSteps, Threshold: (float)threshold, Success: dropped,
            Actor: monster?.Name, Subject: drop.Item.Name,
            Detail: monster is null ? null : RollDetails.Of(monster, null,
                terms: RollDetail.TermsOf(("chancePercent", (float)drop.ChancePercent), ("quantity", drop.Quantity)))));
        return dropped;
    }
}
