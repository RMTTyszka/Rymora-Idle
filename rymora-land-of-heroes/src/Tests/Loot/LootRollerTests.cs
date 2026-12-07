using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Loot;

namespace RymoraLandOfHeroes.Core.Tests.Loot;

public sealed class LootRollerTests
{
    private const int RollSteps = 1_000_000;
    private static readonly ItemTemplate Fang = new("fang", "Wolf Fang", 1, 0.1f, ItemUses.Ingredient | ItemUses.Sellable);
    private static readonly ItemTemplate Potion = new("potion", "Potion", 2, 0.5f, ItemUses.Consumable);

    [Fact]
    public void Each_drop_rolls_once_on_its_own_chance()
    {
        var drops = new[] { new ItemDrop(Fang, 50), new ItemDrop(Potion, 50) };
        var roller = new LootRoller(new SequenceRandomSource(RollSteps / 2, RollSteps / 2 + 1));

        var loot = roller.Roll([drops]);

        var item = Assert.Single(loot);
        Assert.Equal("fang", item.Id);
        Assert.Equal(1, item.Quantity);
        Assert.Equal(ItemUses.Ingredient | ItemUses.Sellable, item.Uses);
    }

    [Theory]
    [InlineData(0.5, 5_000, true)]
    [InlineData(0.5, 5_001, false)]
    [InlineData(0.0001, 1, true)]
    [InlineData(0.0001, 2, false)]
    [InlineData(100, RollSteps, true)]
    public void Decimal_chances_keep_their_exact_value(double chance, int roll, bool drops)
    {
        var loot = new LootRoller(new SequenceRandomSource(roll)).Roll([[new ItemDrop(Fang, chance)]]);

        Assert.Equal(drops, loot.Count == 1);
    }

    [Fact]
    public void A_drop_gives_its_configured_quantity_and_the_same_item_from_several_monsters_stacks()
    {
        var roller = new LootRoller(new SequenceRandomSource(1, 1));

        var loot = roller.Roll([[new ItemDrop(Fang, 10, quantity: 3)], [new ItemDrop(Fang, 10)]]);

        Assert.Equal(4, Assert.Single(loot).Quantity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(100.01)]
    [InlineData(double.NaN)]
    public void Drop_chance_must_be_above_zero_and_at_most_one_hundred(double chance)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ItemDrop(Fang, chance));
    }

    [Fact]
    public void Drop_quantity_must_be_positive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ItemDrop(Fang, 10, quantity: 0));
    }
}
