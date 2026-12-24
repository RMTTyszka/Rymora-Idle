using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Tests.Crafting;

public sealed class JewelrySettingTests
{
    private static readonly CraftingRecipe Ring = CraftingRecipe.Equipment("ring", "Ring", MaterialKind.Gem, 3, 0.75f);
    private static readonly MaterialItem Ruby = new("Ruby", 3, 0.5f, "ruby", MaterialKind.Gem);
    private static readonly MaterialItem SilverIngot = new("Silver", 3, 7.5f, "ingot:silver", MaterialKind.Ingot);
    private static readonly MaterialItem IronIngot = new("Iron", 2, 7.5f, "ingot:iron", MaterialKind.Ingot);

    [Fact]
    public void A_gem_piece_is_set_in_one_ingot()
    {
        Assert.Equal(new CraftingSetting(MaterialKind.Ingot, 1), Ring.Setting);
    }

    [Fact]
    public void The_ingot_must_be_of_the_gems_level_or_higher()
    {
        Assert.True(new CraftingOrder(Ring, Ruby, SilverIngot).IsValid());
        Assert.True(new CraftingOrder(Ring, Ruby, SilverIngot with { Level = 4 }).IsValid());
        Assert.False(new CraftingOrder(Ring, Ruby, IronIngot).IsValid());
        Assert.False(new CraftingOrder(Ring, Ruby).IsValid());
    }

    [Fact]
    public void The_gems_set_the_level_and_the_name_of_the_piece()
    {
        var ring = new CraftingOrder(Ring, Ruby, SilverIngot with { Level = 5 }).CreateItem();

        Assert.Equal(3, ring.Level);
        Assert.Equal("Ruby", ring.Material);
    }

    [Theory]
    [InlineData(9, 5, 3)]
    [InlineData(9, 2, 2)]
    [InlineData(2, 5, 0)]
    [InlineData(9, 0, 0)]
    public void Pieces_are_limited_by_both_the_gems_and_the_ingots(int rubies, int ingots, int expected)
    {
        var order = new CraftingOrder(Ring, Ruby, SilverIngot);
        var inventory = Carrying(rubies, ingots);

        Assert.Equal(expected, order.CountCraftable(inventory));
    }

    [Fact]
    public void One_piece_takes_three_gems_and_one_ingot()
    {
        var order = new CraftingOrder(Ring, Ruby, SilverIngot);
        var inventory = Carrying(rubies: 4, ingots: 2);

        Assert.True(order.TryConsumeMaterial(inventory));

        Assert.Equal(1, inventory.GetQuantity("ruby", 3));
        Assert.Equal(1, inventory.GetQuantity("ingot:silver", 3));
    }

    [Fact]
    public void Nothing_is_taken_when_the_ingot_is_missing()
    {
        var order = new CraftingOrder(Ring, Ruby, SilverIngot);
        var inventory = Carrying(rubies: 3, ingots: 0);

        Assert.False(order.TryConsumeMaterial(inventory));

        Assert.Equal(3, inventory.GetQuantity("ruby", 3));
    }

    [Fact]
    public void The_crafter_gets_lighter_by_the_gems_and_the_ingot_and_heavier_by_the_piece()
    {
        var order = new CraftingOrder(Ring, Ruby, SilverIngot);

        Assert.Equal(0.75f - 3 * 0.5f - 7.5f, order.WeightChange, 3);
    }

    private static Inventory Carrying(int rubies, int ingots)
    {
        var inventory = new Inventory();
        if (rubies > 0) inventory.AddItem(new Item(Ruby.Name, Ruby.Level, Ruby.Weight, rubies, Ruby.Id, Ruby.Kind));
        if (ingots > 0) inventory.AddItem(new Item(SilverIngot.Name, SilverIngot.Level, SilverIngot.Weight, ingots, SilverIngot.Id, SilverIngot.Kind));
        return inventory;
    }
}
