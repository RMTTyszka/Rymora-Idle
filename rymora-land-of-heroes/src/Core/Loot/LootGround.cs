using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Loot;

/// <summary>A stack of loot lying in a place until <see cref="ExpiresAtSeconds"/> of play time.</summary>
public sealed record GroundLoot(TilePosition Position, Item Item, double ExpiresAtSeconds);

/// <summary>The loot nobody could carry, which stays where it dropped for the configured play time.</summary>
public sealed class LootGround(double lifetimeSeconds = LootGround.LifetimeSeconds)
{
    public const double LifetimeSeconds = 600;

    private readonly List<GroundLoot> _loot = [];

    public IReadOnlyList<GroundLoot> All => _loot;

    public void Drop(TilePosition position, Item item, double nowSeconds) =>
        _loot.Add(new GroundLoot(position, item, nowSeconds + lifetimeSeconds));

    public void Restore(IEnumerable<GroundLoot> loot)
    {
        _loot.Clear();
        _loot.AddRange(loot);
    }

    public IReadOnlyList<GroundLoot> At(TilePosition position, double nowSeconds) =>
        _loot.Where(loot => loot.Position == position && loot.ExpiresAtSeconds > nowSeconds).ToArray();

    public void RemoveExpired(double nowSeconds) => _loot.RemoveAll(loot => loot.ExpiresAtSeconds <= nowSeconds);

    /// <summary>
    /// Offers every stack at <paramref name="position"/> to <paramref name="take"/>, which returns how many units it left
    /// over. What is left over stays on the ground until its original expiry.
    /// </summary>
    public void Collect(TilePosition position, double nowSeconds, Func<Item, int> take)
    {
        RemoveExpired(nowSeconds);
        for (var index = 0; index < _loot.Count; index++)
        {
            var loot = _loot[index];
            if (loot.Position != position)
            {
                continue;
            }

            var left = take(loot.Item);
            if (left <= 0)
            {
                _loot.RemoveAt(index--);
            }
            else if (left < loot.Item.Quantity)
            {
                _loot[index] = loot with { Item = loot.Item.WithQuantity(left) };
            }
        }
    }
}
