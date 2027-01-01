using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Economy;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.Core.Tests.Economy;

public sealed class ItemPricingTests
{
    private static readonly MaterialItem RareOre = new("Rare Ore I", 5, 3, "rare-ore", MaterialKind.Ore, IsRare: true);
    private static readonly CraftingRecipe Dagger = new("dagger", "Dagger", MaterialKind.Ingot, MaterialQuantity: 2, Weight: 1);

    private static readonly SellingConfig Selling = new(
        new Dictionary<MaterialKind, long> { [MaterialKind.Ore] = 100, [MaterialKind.Wood] = 50, [MaterialKind.Ingot] = 1000 },
        LevelGrowth: 2, RareMultiplier: 5, EquipmentMultiplier: 1.5);

    private readonly ItemPricing _pricing = new(Selling, [RareOre], [Dagger]);

    [Theory]
    [InlineData(1, 100)]
    [InlineData(2, 200)]
    [InlineData(5, 1600)]
    public void A_material_is_worth_its_kind_base_price_grown_once_per_level_above_the_first(int level, long expected)
    {
        Assert.Equal(expected, _pricing.GetUnitPrice(new Item("Iron", level, 3, 1, "iron", MaterialKind.Ore)));
    }

    [Fact]
    public void Each_kind_of_material_has_its_own_base_price()
    {
        Assert.Equal(50, _pricing.GetUnitPrice(new Item("Oak", 1, 4, 1, "oak", MaterialKind.Wood)));
    }

    [Fact]
    public void A_rare_material_is_worth_the_rare_multiplier_times_a_common_one_of_its_level()
    {
        Assert.Equal(8000, _pricing.GetUnitPrice(new Item(RareOre.Name, RareOre.Level, 3, 1, RareOre.Id, MaterialKind.Ore)));
    }

    [Fact]
    public void An_ingot_of_a_rare_ore_is_rare_too()
    {
        var smelting = CraftingRecipe.Ingot(MaterialProcessingConfig.DefaultSmelting);
        var pricing = new ItemPricing(Selling, [RareOre], [smelting]);
        var rare = new CraftingOrder(smelting, RareOre).CreateItem();
        var common = new CraftingOrder(smelting, RareOre with { Id = "common", IsRare = false }).CreateItem();

        Assert.Equal(Selling.RareMultiplier * pricing.GetUnitPrice(common), pricing.GetUnitPrice(rare));
    }

    [Fact]
    public void Crafted_equipment_is_worth_the_materials_its_recipe_takes_times_the_equipment_multiplier()
    {
        var common = new CraftingOrder(Dagger, new MaterialItem("Iron", 2, 7.5f, "ingot:iron", MaterialKind.Ingot)).CreateItem();
        var rare = new CraftingOrder(Dagger, RareOre with { Id = "ingot:rare-ore", Kind = MaterialKind.Ingot }).CreateItem();

        Assert.Equal(6000, _pricing.GetUnitPrice(common));
        Assert.Equal(240000, _pricing.GetUnitPrice(rare));
    }

    [Fact]
    public void Jewelry_adds_its_ingot_at_the_pieces_level_to_the_worth_of_its_gems()
    {
        var ring = CraftingRecipe.Equipment("ring", "Ring", MaterialKind.Gem, 3, 0.75f);
        var selling = Selling with { BasePrices = new Dictionary<MaterialKind, long> { [MaterialKind.Gem] = 100, [MaterialKind.Ingot] = 1000 } };
        var pricing = new ItemPricing(selling, [], [ring]);
        var gem = new MaterialItem("Ruby", 2, 0.5f, "ruby", MaterialKind.Gem);
        var item = new CraftingOrder(ring, gem, new MaterialItem("Silver", 4, 7.5f, "ingot:silver", MaterialKind.Ingot)).CreateItem();

        Assert.Equal((3 * 200 + 1 * 2000) * 1.5, pricing.GetUnitPrice(item));
    }

    [Theory]
    [InlineData(1, ItemUses.Sellable, 30, 30)]
    [InlineData(3, ItemUses.Sellable | ItemUses.Ingredient, 30, 120)]
    [InlineData(1, ItemUses.Ingredient, 30, 0)]
    [InlineData(1, ItemUses.Sellable, 0, 0)]
    public void A_catalog_item_sells_for_its_own_base_price_grown_by_the_level_curve_when_sellable(
        int level, ItemUses uses, long basePrice, long expected)
    {
        var template = new ItemTemplate("fang", "Fang", level, 1, uses, basePrice);
        var pricing = new ItemPricing(Selling, [], [], new ItemCatalog([template]));

        Assert.Equal(expected, pricing.GetUnitPrice(Item.FromTemplate(template, 1)));
    }

    [Fact]
    public void A_seed_is_worth_twice_its_herb_at_its_level()
    {
        var mint = new MaterialItem("Mint", 0, 0.5f, "mint", MaterialKind.Herb);
        var seed = GardenSeed.TemplateOf(mint);
        var selling = Selling with { BasePrices = new Dictionary<MaterialKind, long> { [MaterialKind.Herb] = 10 }, LevelGrowth = 2 };
        var pricing = new ItemPricing(selling, [], [], new ItemCatalog([seed]), seedPriceMultiplier: 2);

        Assert.Equal(20, pricing.GetUnitPrice(Item.FromTemplate(seed, 1)));
        Assert.Equal(80, pricing.GetUnitPrice(Item.FromTemplate(seed, 1) with { Level = 3 }));
        Assert.Equal(pricing.GetUnitPrice(new Item("Mint", 3, 0.5f, 1, "mint", MaterialKind.Herb)) * 2, pricing.GetUnitPrice(Item.FromTemplate(seed, 1) with { Level = 3 }));
    }

    [Fact]
    public void Items_without_a_priced_kind_or_a_known_recipe_have_no_price()
    {
        var pricing = new ItemPricing(Selling with { BasePrices = new Dictionary<MaterialKind, long> { [MaterialKind.Ore] = 100 } }, [], []);

        Assert.Equal(0, pricing.GetUnitPrice(new Item("Iron", 1, 7.5f, 1, "ingot:iron", MaterialKind.Ingot)));
        Assert.Equal(0, _pricing.GetUnitPrice(new Item("Relic", 1, 1, 1, "relic")));
        Assert.Equal(0, _pricing.GetUnitPrice(new Item("Sword", 1, 1, 1, "sword:iron", Material: "Iron")));
    }

    [Fact]
    public void A_lot_is_worth_the_unit_price_times_its_quantity_and_never_overflows()
    {
        var iron = new Item("Iron", 1, 3, 1, "iron", MaterialKind.Ore);

        Assert.Equal(300, _pricing.GetPrice(iron, 3));
        Assert.Equal(0, _pricing.GetPrice(iron, 0));
        Assert.Equal(long.MaxValue, _pricing.GetPrice(new Item("Iron", 60, 3, 1, "iron", MaterialKind.Ore), int.MaxValue));
    }

    [Fact]
    public void Rare_materials_are_the_gathered_materials_marked_as_rare()
    {
        var iron = new MaterialItem("Iron", 1, 3, "iron", MaterialKind.Ore);
        var world = new WorldState([], hazardMaterials: new Dictionary<PartyActionType, HazardMaterials>
        {
            [PartyActionType.Mine] = HazardMaterials.Everywhere([iron, RareOre], GatheringChances.Default)
        });

        Assert.Equal([RareOre], world.RareMaterials);
    }

    [Theory]
    [InlineData(0, 5, 1.5)]
    [InlineData(1.2, 0, 1.5)]
    [InlineData(1.2, 5, double.NaN)]
    public void Selling_settings_need_positive_finite_multipliers(double growth, double rare, double equipment)
    {
        Assert.False((Selling with { LevelGrowth = growth, RareMultiplier = rare, EquipmentMultiplier = equipment }).IsValid());
    }

    [Fact]
    public void Merchants_buy_crafted_equipment_only_when_marked_to()
    {
        var dagger = new CraftingOrder(Dagger, RareOre).CreateItem();

        Assert.True(new MerchantDefinition("smith", "Smith", BuysEquipment: true).Buys(dagger));
        Assert.False(new MerchantDefinition("miner", "Miner", BuysOre: true, BuysWood: true).Buys(dagger));
    }

    [Theory]
    [InlineData(MaterialKind.Ore, "ore")]
    [InlineData(MaterialKind.Ingot, "ore")]
    [InlineData(MaterialKind.Wood, "wood")]
    [InlineData(MaterialKind.Plank, "wood")]
    [InlineData(MaterialKind.Timber, "wood")]
    [InlineData(MaterialKind.RawLeather, "leather")]
    [InlineData(MaterialKind.Leather, "leather")]
    [InlineData(MaterialKind.Fish, "fish")]
    [InlineData(MaterialKind.Herb, "herbs")]
    [InlineData(MaterialKind.Gem, "gems")]
    public void Each_merchant_mark_covers_a_gathered_material_and_what_it_is_processed_into(MaterialKind kind, string mark)
    {
        var material = new Item("Material", 1, 1, 1, "material", kind);
        var merchant = new MerchantDefinition("merchant", "Merchant",
            BuysOre: mark == "ore", BuysWood: mark == "wood", BuysLeather: mark == "leather",
            BuysFish: mark == "fish", BuysHerbs: mark == "herbs", BuysGems: mark == "gems");
        var everythingElse = new MerchantDefinition("other", "Other",
            BuysOre: mark != "ore", BuysWood: mark != "wood", BuysEquipment: true, BuysLeather: mark != "leather",
            BuysFish: mark != "fish", BuysHerbs: mark != "herbs", BuysGems: mark != "gems");

        Assert.True(merchant.Buys(material));
        Assert.False(everythingElse.Buys(material));
    }
}
