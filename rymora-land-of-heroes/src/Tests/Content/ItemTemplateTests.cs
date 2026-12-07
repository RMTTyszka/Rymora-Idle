using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.Core.Tests.Content;

public sealed class ItemTemplateTests
{
    [Fact]
    public void An_item_can_have_every_use_at_once()
    {
        var item = new ItemTemplate("herb", "Herb", 1, 0.1f, ItemUses.Ingredient | ItemUses.Sellable | ItemUses.Consumable);

        Assert.True(item.Has(ItemUses.Ingredient));
        Assert.True(item.Has(ItemUses.Sellable));
        Assert.True(item.Has(ItemUses.Consumable));
    }

    [Theory]
    [InlineData(0, 1f)]
    [InlineData(1, -1f)]
    [InlineData(1, float.NaN)]
    public void Items_need_a_positive_level_and_a_non_negative_weight(int level, float weight)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ItemTemplate("item", "Item", level, weight, ItemUses.None));
    }

    [Fact]
    public void The_catalog_rejects_repeated_ids()
    {
        var item = new ItemTemplate("item", "Item", 1, 1, ItemUses.None);

        Assert.Throws<ArgumentException>(() => new ItemCatalog([item, item with { }]));
    }

    [Theory]
    [InlineData(ItemUses.Sellable, true, true)]
    [InlineData(ItemUses.Ingredient | ItemUses.Sellable, true, true)]
    [InlineData(ItemUses.Ingredient, true, false)]
    [InlineData(ItemUses.Sellable, false, false)]
    public void Only_merchants_marked_to_buy_items_buy_sellable_items(ItemUses uses, bool buysItems, bool buys)
    {
        var item = Item.FromTemplate(new ItemTemplate("item", "Item", 1, 1, uses), 1);
        var merchant = new MerchantDefinition("merchant", "Merchant", BuysOre: true, BuysWood: true, BuysEquipment: true,
            BuysLeather: true, BuysItems: buysItems);

        Assert.Equal(buys, merchant.Buys(item));
    }
}
