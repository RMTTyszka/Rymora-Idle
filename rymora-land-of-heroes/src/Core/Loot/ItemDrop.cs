using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Loot;

/// <summary>An item a monster can drop when it dies, the percent chance of dropping it and how many units drop.</summary>
public sealed record ItemDrop
{
    public const double MaximumChance = 100;

    public ItemDrop(ItemTemplate item, double chancePercent, int quantity = 1)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!double.IsFinite(chancePercent) || chancePercent <= 0 || chancePercent > MaximumChance)
        {
            throw new ArgumentOutOfRangeException(nameof(chancePercent), "Drop chance must be above 0 and at most 100 percent.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);
        Item = item;
        ChancePercent = chancePercent;
        Quantity = quantity;
    }

    public ItemTemplate Item { get; }
    public double ChancePercent { get; }
    public int Quantity { get; }
}
