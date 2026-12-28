using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Loot;

/// <summary>How many units of a stack one hero took.</summary>
public readonly record struct LootShare(Creature Hero, int Quantity);

/// <summary>What a distribution gave to the heroes and how many units nobody could take.</summary>
public readonly record struct LootDistribution(IReadOnlyList<LootShare> Shares, int Leftover);

/// <summary>
/// Hands loot to heroes in order, unit by unit: each hero takes units until the next one would slow them down, then the
/// next hero takes over. Units nobody can take without being slowed are left over.
/// </summary>
public sealed class LootDistributor
{
    private readonly CarryingConfig _carrying;

    public LootDistributor(CarryingConfig carrying)
    {
        _carrying = carrying;
    }

    /// <summary>
    /// Puts as much of <paramref name="stack"/> as fits into the inventories of <paramref name="heroes"/>, which get the
    /// units at <paramref name="nowSeconds"/> of play time.
    /// </summary>
    public LootDistribution Give(IEnumerable<Creature> heroes, Item stack, double nowSeconds) =>
        Give(heroes, hero => [hero], stack, nowSeconds);

    /// <summary>
    /// Like <see cref="Give(IEnumerable{Creature}, Item, double)"/>, but each hero's share goes into the inventories
    /// <paramref name="holdersOf"/> gives for them, in that order, such as their mount's before their own.
    /// </summary>
    public LootDistribution Give(IEnumerable<Creature> heroes, Func<Creature, IReadOnlyList<Creature>> holdersOf, Item stack, double nowSeconds)
    {
        var left = stack.Quantity;
        var shares = new List<LootShare>();
        foreach (var hero in heroes)
        foreach (var holder in holdersOf(hero))
        {
            if (left == 0)
            {
                break;
            }

            var quantity = Math.Min(left, _carrying.GetUnitsWithoutSlowing(holder, stack.Weight));
            if (quantity == 0)
            {
                continue;
            }

            holder.Inventory.AddItem(stack.WithQuantity(quantity), nowSeconds);
            shares.Add(new LootShare(hero, quantity));
            left -= quantity;
        }

        return new LootDistribution(shares, left);
    }
}
