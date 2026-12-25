using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

/// <summary>Alchemy brews catalog items from herbs with the crafting rules of every workshop (Ramiro, 2026-12-24).</summary>
public sealed class AlchemyTests
{
    private static readonly MaterialItem Mint = new("Mint", 0, 0.5f, "mint", MaterialKind.Herb);
    private static readonly MaterialItem Sage = new("Sage", 0, 0.5f, "sage", MaterialKind.Herb);
    private static readonly ItemTemplate Potion = new("mint-potion", "Mint Potion", 1, 0.25f, ItemUses.Consumable | ItemUses.Sellable);
    private static readonly ItemTemplate Elixir = new("mint-elixir", "Mint Elixir", 1, 0.25f, ItemUses.Consumable | ItemUses.Sellable);
    private static readonly CraftingRecipe PotionRecipe = CraftingRecipe.Brew(Potion, Mint, AlchemyConfig.Default.PotionHerbs);
    private static readonly CraftingRecipe ElixirRecipe = CraftingRecipe.Brew(Elixir, Mint, AlchemyConfig.Default.ElixirHerbs);

    [Fact]
    public void A_potion_takes_five_of_its_herb_and_is_the_catalog_item_at_the_herb_level()
    {
        var (application, hero) = Scenario(Herbs(Mint, level: 3, quantity: 6));
        var order = application.GetCraftingOptions("party", Workshop.Apothecary).Single(option => option.Recipe == PotionRecipe);

        Assert.True(application.StartCrafting("party", order, 1));
        application.Update(application.Config.Crafting.AttemptSeconds);

        var potion = Assert.Single(hero.Inventory.Items, item => item.Id == Potion.Id);
        Assert.Equal((Potion.Name, 3, 1, Potion.Weight, Potion.Uses), (potion.Name, potion.Level, potion.Quantity, potion.Weight, potion.Uses));
        Assert.Equal(1, hero.Inventory.GetQuantity(Mint.Id, 3));
        Assert.Contains(application.ActivityHistory.Entries, entry => entry is { Kind: ActivityEventKind.ItemCrafted, Subject: "Mint Potion", Material: null });
    }

    [Fact]
    public void An_elixir_takes_twenty_of_its_herb()
    {
        var (application, hero) = Scenario(Herbs(Mint, level: 1, quantity: 19));
        var order = application.GetCraftingOptions("party", Workshop.Apothecary).Single(option => option.Recipe == ElixirRecipe);

        Assert.Equal(CraftingAvailability.NotEnoughMaterial, application.GetCraftingAvailability("party", order));

        hero.Inventory.AddItem(Herbs(Mint, level: 1, quantity: 1));
        Assert.Equal(CraftingAvailability.Available, application.GetCraftingAvailability("party", order));
    }

    [Fact]
    public void A_recipe_brews_only_from_its_own_herb()
    {
        var (application, _) = Scenario(Herbs(Sage, level: 1, quantity: 20));

        Assert.Empty(application.GetCraftingOptions("party", Workshop.Apothecary));
    }

    [Fact]
    public void Each_level_of_a_herb_is_its_own_order_and_the_test_uses_alchemy_and_wisdom_against_the_herb_level()
    {
        var (application, hero) = Scenario(SkillTestConfig.Default, Herbs(Mint, level: 1, quantity: 5), Herbs(Mint, level: 2, quantity: 5));
        var levels = application.GetCraftingOptions("party", Workshop.Apothecary).Where(option => option.Recipe == PotionRecipe)
            .Select(option => option.Material.Level).Order();
        var chance = application.GetCraftingSuccessChance("party", Workshop.Apothecary, Herb(Mint, 1));

        Assert.Equal([1, 2], levels);
        Assert.True(application.GetCraftingSuccessChance("party", Workshop.Apothecary, Herb(Mint, 2)) < chance);
        hero.Attributes[AttributeType.Wisdom].AddPoints(5);
        Assert.True(application.GetCraftingSuccessChance("party", Workshop.Apothecary, Herb(Mint, 1)) > chance);
        Assert.Equal(SkillType.Alchemy, Workshop.Apothecary.Skill());
    }

    private static MaterialItem Herb(MaterialItem herb, int level) => herb with { Level = level };

    private static Item Herbs(MaterialItem herb, int level, int quantity) =>
        new(herb.Name, level, herb.Weight, quantity, herb.Id, herb.Kind);

    private static (GameApplication Application, Creature Hero) Scenario(params Item[] carried) =>
        Scenario(TestObjectMother.CreateGameConfig().SkillTests, carried);

    private static (GameApplication Application, Creature Hero) Scenario(SkillTestConfig skillTests, params Item[] carried)
    {
        var position = new TilePosition(0, 0);
        var baseWorld = TestObjectMother.CreateWorld(new SequenceRandomSource(), encounters: []);
        var world = new WorldState(baseWorld.Tiles.Select(tile => tile.Position == position
            ? tile with { Place = new PlaceDefinition("lab", "Lab", position, Workshops: [new WorkshopDefinition("apothecary", "Apothecary", Workshop.Apothecary)]) }
            : tile));
        var hero = TestObjectMother.CreateCreature("Hero");
        foreach (var item in carried)
        {
            hero.Inventory.AddItem(item);
        }

        var party = new GameParty("party", position);
        party.AddMember(hero);
        var application = new GameApplication(world, [party], TestObjectMother.CreateGameConfig() with { SkillTests = skillTests }, TestObjectMother.CreateMonster,
            new FixedRandomSource(100), recipes: [PotionRecipe, ElixirRecipe], items: new ItemCatalog([Potion, Elixir]));
        application.SetAdvancedHistoryEnabled(true);
        return (application, hero);
    }
}
