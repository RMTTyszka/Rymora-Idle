using RymoraLandOfHeroes.Core.Common;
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
    public IReadOnlyList<Item> Roll(IEnumerable<IReadOnlyList<ItemDrop>> dropLists)
    {
        var loot = new Inventory();
        foreach (var drop in dropLists.SelectMany(drops => drops))
        {
            if (Drops(drop))
            {
                loot.AddItem(Item.FromTemplate(drop.Item, drop.Quantity));
            }
        }

        return loot.Items;
    }

    private bool Drops(ItemDrop drop) =>
        _random.NextInclusive(1, RollSteps) <= Math.Round(drop.ChancePercent * StepsPerPercent, MidpointRounding.AwayFromZero);
}
