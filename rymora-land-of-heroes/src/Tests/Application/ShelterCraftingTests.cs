using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

/// <summary>A sleeping bag takes 1 leather and a tent 5, sewn at the Tannery from leather of any level (Ramiro, 2026-12-27).</summary>
public sealed class ShelterCraftingTests
{
    private static readonly MaterialItem Leather = new("Leather", 4, 7.5f, "leather-4", MaterialKind.Leather);
    private static readonly ItemTemplate SleepingBag = new("sleeping-bag", "Sleeping Bag", 1, 3.75f, ItemUses.Sellable, 1125,
        crafting: new ItemCrafting(MaterialKind.Leather, 1), shelter: new RestShelter(ShelterCoverage.Hero, 0, 60));
    private static readonly ItemTemplate Tent = new("tent", "Tent", 1, 18.75f, ItemUses.Sellable, 5625,
        crafting: new ItemCrafting(MaterialKind.Leather, 5), shelter: new RestShelter(ShelterCoverage.Party, 20, 80));

    [Fact]
    public void The_tannery_offers_each_shelter_with_the_leather_it_takes()
    {
        var (application, _) = Scenario(Stack(quantity: 5));

        var options = application.GetCraftingOptions("party", Workshop.Tannery).Where(option => option.Recipe.ProductItemId is not null).ToArray();

        Assert.Equal([1, 5], options.OrderBy(option => option.Recipe.MaterialQuantity).Select(option => option.Recipe.MaterialQuantity));
        Assert.All(options, option => Assert.Equal(4, option.Material.Level));
    }

    [Fact]
    public void A_tent_takes_five_leathers_and_comes_out_at_the_level_of_the_leather()
    {
        var (application, hero) = Scenario(Stack(quantity: 6));
        var order = application.GetCraftingOptions("party", Workshop.Tannery).Single(option => option.Recipe.ProductItemId == Tent.Id);

        Assert.True(application.StartCrafting("party", order, 1));
        application.Update(application.Config.Crafting.AttemptSeconds);

        var tent = Assert.Single(hero.Inventory.Items, item => item.Id == Tent.Id);
        Assert.Equal((4, 1, Tent.Weight), (tent.Level, tent.Quantity, tent.Weight));
        Assert.Equal(1, hero.Inventory.GetQuantity(Leather.Id, 4));
    }

    private static Item Stack(int quantity) => new(Leather.Name, Leather.Level, Leather.Weight, quantity, Leather.Id, Leather.Kind);

    private static (GameApplication Application, Creature Hero) Scenario(Item carried)
    {
        var position = new TilePosition(0, 0);
        var baseWorld = TestObjectMother.CreateWorld(new SequenceRandomSource(), encounters: []);
        var world = new WorldState(baseWorld.Tiles.Select(tile => tile.Position == position
            ? tile with { Place = new PlaceDefinition("shop", "Shop", position, Workshops: [new WorkshopDefinition("tannery", "Tannery", Workshop.Tannery)]) }
            : tile));
        var party = new GameParty("party", position);
        var hero = TestObjectMother.CreateCreature("Hero");
        hero.Inventory.AddItem(carried);
        party.AddMember(hero);
        var application = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster,
            new FixedRandomSource(100), recipes: [CraftingRecipe.Item(SleepingBag, SleepingBag.Crafting!), CraftingRecipe.Item(Tent, Tent.Crafting!)],
            items: new ItemCatalog([SleepingBag, Tent]));
        return (application, hero);
    }
}
