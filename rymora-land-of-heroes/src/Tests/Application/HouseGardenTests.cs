using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using static RymoraLandOfHeroes.Core.Tests.Application.HouseTests;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

/// <summary>The garden of the house (Ramiro, 2027-01-01): seeds made from a herb, planted, ripening with play time and harvested as herb gathering.</summary>
public sealed class HouseGardenTests
{
    private const int Plots = 2;

    private static readonly MaterialItem Mint = new("Mint", 0, 0.5f, "mint", MaterialKind.Herb);
    private static readonly MaterialItem MoonBloom = new("Moon Bloom", 0, 0.5f, "moon-bloom", MaterialKind.Herb, IsRare: true);
    private static readonly ItemTemplate MintSeed = new("mint-seed", "Mint Seed", 1, 0.1f, ItemUses.Seed | ItemUses.Sellable);
    private static readonly ItemTemplate MoonSeed = new("moon-seed", "Moon Seed", 1, 0.1f, ItemUses.Seed);
    private static readonly ItemTemplate Pebble = new("pebble", "Pebble", 1, 0.1f, ItemUses.Sellable);

    private static readonly Dictionary<PartyActionType, HazardMaterials> Herbs = new()
    {
        [PartyActionType.GatherHerbs] = HazardMaterials.ByTerrainAtHazardLevel(
            new Dictionary<TerrainType, IReadOnlyList<MaterialItem>> { [TerrainType.Plain] = [Mint, MoonBloom] }, GatheringChances.Default)
    };

    [Fact]
    public void A_seed_grows_the_herb_that_the_apothecary_makes_it_from()
    {
        var (app, _) = Garden();

        Assert.Equal(Mint.Id, app.GetSeedHerb(new Item("Mint Seed", 3, 0.1f, 1, MintSeed.Id))?.Id);
        Assert.Null(app.GetSeedHerb(new Item("Pebble", 1, 0.1f, 1, Pebble.Id)));
        Assert.Equal(AlchemyConfigSeedHerbs, app.Recipes.Single(recipe => recipe.ProductItemId == MintSeed.Id).MaterialQuantity);
    }

    [Fact]
    public void Seeds_are_planted_with_a_deposit_one_per_plot_and_only_in_a_house_with_a_garden()
    {
        var (app, party) = Garden();
        var hero = party.Leader!;
        hero.Inventory.AddItem(Seeds(MintSeed, level: 3, quantity: 5), 0);
        Assert.False(app.DepositItem(party.Id, Plant(hero, MintSeed.Id, 3)));

        BuildTheCottage(app, party);
        Assert.True(app.DepositItem(party.Id, Plant(hero, MintSeed.Id, 3)));

        Assert.Equal(Plots, app.GetGarden().Count);
        Assert.Equal(5 - Plots, hero.Inventory.GetQuantity(MintSeed.Id, 3));
        Assert.False(app.DepositItem(party.Id, Plant(hero, MintSeed.Id, 3)));
        Assert.Equal(Plots, app.GetGarden().Count);
    }

    [Fact]
    public void A_house_without_garden_plots_plants_nothing()
    {
        var (app, party) = Garden(plots: 0);
        BuildTheCottage(app, party);
        party.Leader!.Inventory.AddItem(Seeds(MintSeed, level: 1, quantity: 1), 0);

        Assert.False(app.DepositItem(party.Id, Plant(party.Leader!, MintSeed.Id, 1)));
        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(MintSeed.Id, 1));
    }

    [Fact]
    public void Only_seeds_of_herbs_that_are_not_rare_are_planted()
    {
        var (app, party) = Garden();
        BuildTheCottage(app, party);
        var hero = party.Leader!;
        hero.Inventory.AddItem(Seeds(MoonSeed, level: 1, quantity: 1), 0);
        hero.Inventory.AddItem(new Item("Pebble", 1, 0.1f, 1, Pebble.Id), 0);

        Assert.False(app.DepositItem(party.Id, Plant(hero, MoonSeed.Id, 1)));
        Assert.False(app.DepositItem(party.Id, Plant(hero, Pebble.Id, 1)));
        Assert.Empty(app.GetGarden());
    }

    [Fact]
    public void Herbs_can_be_harvested_only_after_the_seed_ripens_and_there_are_ten_of_them()
    {
        var (app, party) = Garden();
        var hero = PlantedGarden(app, party, seedLevel: 1, seeds: 1);
        Assert.False(app.StartGatheringActivity(party.Id, hero.Id, PartyActionType.GatherHerbs, null));
        Assert.False(app.GetGarden().Single().IsRipe);

        app.Update(app.Config.Houses.GardenGrowthSeconds);

        Assert.True(app.GetGarden().Single().IsRipe);
        Assert.Equal(app.Config.Houses.GardenYield, app.GetGarden().Single().HerbsLeft);
        Assert.True(app.StartGatheringActivity(party.Id, hero.Id, PartyActionType.GatherHerbs, null));
        Harvest(app);

        Assert.Equal(app.Config.Houses.GardenYield, hero.Inventory.GetQuantity(Mint.Id, 1));
        Assert.Empty(app.GetGarden());
    }

    [Fact]
    public void The_harvested_herb_has_the_seed_level_limited_by_the_level_of_the_house()
    {
        var (app, party) = Garden();
        var hero = PlantedGarden(app, party, seedLevel: 5, seeds: 1);
        app.Update(app.Config.Houses.GardenGrowthSeconds);

        Assert.Equal(1, app.GetGarden().Single().Level);
        app.StartGatheringActivity(party.Id, hero.Id, PartyActionType.GatherHerbs, null);
        Harvest(app);

        Assert.Equal(app.Config.Houses.GardenYield, hero.Inventory.GetQuantity(Mint.Id, 1));
        Assert.Equal(0, hero.Inventory.GetQuantity(Mint.Id, 5));
    }

    [Fact]
    public void A_seed_of_a_lower_level_than_the_house_keeps_its_own_level()
    {
        var (app, party) = Garden(minimumLevel: 2);
        PlantedGarden(app, party, seedLevel: 1, seeds: 1, materialLevel: 2);

        Assert.Equal(1, app.GetGarden().Single().Level);
    }

    [Fact]
    public void A_failed_test_takes_nothing_from_the_plot()
    {
        var (app, party) = Garden(roll: 1);
        app.World.RestoreHouse(new PlayerHouse(Field, null, Cottage));
        var hero = party.Leader!;
        app.World.House!.Plant(new GardenPlot(Mint.Id, 1, 0));
        app.Update(app.Config.Houses.GardenGrowthSeconds);

        app.StartGatheringActivity(party.Id, hero.Id, PartyActionType.GatherHerbs, null);
        app.Update(app.Config.Collection.GetGatheringActionTime(PartyActionType.GatherHerbs) * 3);

        Assert.Equal(0, hero.Inventory.GetQuantity(Mint.Id, 1));
        Assert.Equal(app.Config.Houses.GardenYield, app.GetGarden().Single().HerbsLeft);
    }

    [Fact]
    public void A_harvested_plot_is_free_to_plant_again()
    {
        var (app, party) = Garden();
        var hero = PlantedGarden(app, party, seedLevel: 1, seeds: Plots);
        Assert.False(app.DepositItem(party.Id, Plant(hero, MintSeed.Id, 1)));
        app.Update(app.Config.Houses.GardenGrowthSeconds);
        app.StartGatheringActivity(party.Id, hero.Id, PartyActionType.GatherHerbs, null);
        Harvest(app);
        Assert.Empty(app.GetGarden());

        hero.Inventory.AddItem(Seeds(MintSeed, level: 1, quantity: 1), 0);

        Assert.True(app.DepositItem(party.Id, Plant(hero, MintSeed.Id, 1)));
        Assert.Single(app.GetGarden());
    }

    [Fact]
    public void Harvesting_ends_when_no_ripe_herb_is_left()
    {
        var (app, party) = Garden();
        var hero = PlantedGarden(app, party, seedLevel: 1, seeds: 1);
        app.Update(app.Config.Houses.GardenGrowthSeconds);
        app.StartGatheringActivity(party.Id, hero.Id, PartyActionType.GatherHerbs, null);

        Harvest(app);

        Assert.True(party.ActionQueue.IsIdle);
        Assert.False(app.StartGatheringActivity(party.Id, hero.Id, PartyActionType.GatherHerbs, null));
    }

    [Fact]
    public void The_garden_is_saved_with_the_time_each_seed_was_planted()
    {
        var (app, party) = Garden();
        PlantedGarden(app, party, seedLevel: 3, seeds: 1);
        app.Update(10);

        var save = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(app.CreateSaveData(DateTimeOffset.UnixEpoch)))!;
        var restored = SaveRestorer.Restore(save, CreateWorld(Herbs), app.Config, TestObjectMother.CreateMonster, houseTypes: app.HouseTypes,
            currentItems: new ItemCatalog([MintSeed, MoonSeed, Pebble]), recipes: app.Recipes);

        var plot = Assert.Single(restored.House!.Garden);
        Assert.Equal((Mint.Id, 3), (plot.HerbId, plot.SeedLevel));
        Assert.Equal(app.House!.Garden.Single().PlantedAtSeconds, plot.PlantedAtSeconds);
    }

    private const int AlchemyConfigSeedHerbs = 1;

    private static (GameApplication App, GameParty Party) Garden(int plots = Plots, int roll = 100, int minimumLevel = 1)
    {
        var (app, party) = CreateApplication(roll, minimumLevel, items: new ItemCatalog([MintSeed, MoonSeed, Pebble]), gardenPlots: plots,
            recipes: [CraftingRecipe.Brew(MintSeed, Mint, AlchemyConfigSeedHerbs)], hazardMaterials: Herbs);
        return (app, party);
    }

    /// <summary>Builds the house and plants <paramref name="seeds"/> seeds of the level with the leader, who is returned.</summary>
    private static Creature PlantedGarden(GameApplication app, GameParty party, int seedLevel, int seeds, int materialLevel = 1)
    {
        BuildTheCottage(app, party, materialLevel);
        var hero = party.Leader!;
        hero.Inventory.AddItem(Seeds(MintSeed, seedLevel, seeds), 0);
        Assert.True(app.DepositItem(party.Id, Plant(hero, MintSeed.Id, seedLevel)));
        return hero;
    }

    private static void Harvest(GameApplication app)
    {
        for (var cycles = 0; cycles < 40; cycles++)
        {
            app.Update(app.Config.Collection.GetGatheringActionTime(PartyActionType.GatherHerbs));
        }
    }

    private static Item Seeds(ItemTemplate seed, int level, int quantity) => new(seed.Name, level, seed.Weight, quantity, seed.Id);

    private static PartyPlanStep Plant(Creature giver, string seedId, int level) =>
        new(PartyPlanAction.Deposit, TargetId: GameApplication.GardenDestination, SubjectId: seedId, ItemLevel: level, HeroId: giver.Id, Sale: SaleMode.All);
}
