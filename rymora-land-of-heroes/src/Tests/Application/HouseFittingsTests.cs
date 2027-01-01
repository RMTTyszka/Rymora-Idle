using System.Text.Json;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.Application.HouseTests;

namespace RymoraLandOfHeroes.Core.Tests.Application;

/// <summary>What a finished house holds (Ramiro, 2027-01-01): workstations, and furniture whose bonuses a Rest in the house gives.</summary>
public sealed class HouseFittingsTests
{
    private const int FurnitureSeconds = 600;

    private static readonly EffectDefinition Comfort = new("comfort", "Comfort", 10, [new AttributeModifierPart(AttributeType.Strength, 3)]);
    private static readonly ItemTemplate Chair = new("chair", "Chair", 1, 2, ItemUses.Sellable, furniture: new FurnitureBonus(Comfort.Id, FurnitureSeconds));
    private static readonly ItemTemplate Rock = new("rock", "Rock", 1, 1, ItemUses.Sellable);

    [Fact]
    public void A_workstation_goes_only_into_a_finished_house_up_to_the_limit_of_its_type()
    {
        var (app, party) = CreateApplication();
        app.StartHouse(party.Id, Cottage);
        Assert.False(app.StartWorkstation(party.Id, Workshop.Forge));

        BuildTheCottage(app, party);
        Assert.True(app.StartWorkstation(party.Id, Workshop.Forge));
        Assert.False(app.StartWorkstation(party.Id, Workshop.Sawmill));
        InstallWorkstation(app, party);

        Assert.Equal([Workshop.Forge], app.InstalledWorkstations);
        Assert.False(app.StartWorkstation(party.Id, Workshop.Forge));
        Assert.False(app.StartWorkstation(party.Id, Workshop.Sawmill));
        Assert.NotNull(app.WhyCannotInstallWorkstation(party.Id, Workshop.Sawmill));
    }

    [Fact]
    public void A_workstation_is_built_like_a_house_part_and_then_works_like_the_one_of_a_place()
    {
        var (app, party) = CreateApplication();
        BuildTheCottage(app, party);
        Assert.False(app.World.HasWorkshop(Field, Workshop.Forge));

        app.StartWorkstation(party.Id, Workshop.Forge);

        var parts = app.GetHouseSiteParts();
        Assert.Equal([HousePart.Carpentry, HousePart.Blacksmithing], parts.Select(part => part.Part));
        Assert.All(parts, part => Assert.Equal(app.Config.Houses.WorkstationTotal, part.Requirement.Total));
        Assert.False(app.World.HasWorkshop(Field, Workshop.Forge));
        InstallWorkstation(app, party);
        Assert.True(app.World.HasWorkshop(Field, Workshop.Forge));
        Assert.False(app.World.HasWorkshop(Field, Workshop.Tannery));
        Assert.Equal(Cottage, app.BuiltHouseType?.Id);
    }

    [Fact]
    public void Furniture_goes_into_the_house_only_as_furniture_and_only_up_to_its_slots()
    {
        var (app, party) = CreateApplication(items: new ItemCatalog([Chair, Rock]), effects: new EffectCatalog([Comfort]));
        BuildTheCottage(app, party);
        var hero = party.Leader!;
        hero.Inventory.AddItem(new Item("Chair", 1, 2, 3, Chair.Id), 0);
        hero.Inventory.AddItem(new Item("Rock", 1, 1, 2, Rock.Id), 0);

        Assert.False(app.DepositItem(party.Id, PlaceStep(hero, Rock.Id)));
        Assert.True(app.DepositItem(party.Id, PlaceStep(hero, Chair.Id)));

        Assert.Equal(2, app.House!.Furniture.GetQuantity(Chair.Id, 1));
        Assert.Equal(1, hero.Inventory.GetQuantity(Chair.Id, 1));
        Assert.False(app.DepositItem(party.Id, PlaceStep(hero, Chair.Id)));
        Assert.True(app.TakeFurniture(party.Id, hero, Chair.Id, 1, 1));
        Assert.True(app.DepositItem(party.Id, PlaceStep(hero, Chair.Id)));
    }

    [Fact]
    public void Resting_in_the_house_gives_the_bonus_of_its_furniture_for_its_time()
    {
        var (app, party) = FurnishedHouse();
        var hero = party.Leader!;
        var withoutFurniture = hero.AttributePointsOutOfCombat(AttributeType.Strength);

        Assert.True(app.StartRestingActivity(party.Id));
        app.Update(1);

        var effect = Assert.Single(hero.LastingEffects.All);
        Assert.Equal(BonusType.Furniture, effect.Bonus);
        Assert.Equal(withoutFurniture + 3, hero.AttributePointsOutOfCombat(AttributeType.Strength));
        app.StopActivity(party.Id);
        app.Update(FurnitureSeconds);
        Assert.Empty(hero.LastingEffects.All);
    }

    [Fact]
    public void The_bonus_ends_when_the_hero_rests_again_without_furniture()
    {
        var (app, party) = FurnishedHouse();
        var hero = party.Leader!;
        app.StartRestingActivity(party.Id);
        app.Update(1);
        app.StopActivity(party.Id);
        Assert.NotEmpty(hero.LastingEffects.All);

        Assert.True(app.TakeFurniture(party.Id, hero, Chair.Id, 1, 1));
        app.StartRestingActivity(party.Id);
        app.Update(1);

        Assert.Empty(hero.LastingEffects.All);
    }

    [Fact]
    public void Several_pieces_with_the_same_effect_give_it_once()
    {
        var (app, party) = FurnishedHouse(chairs: 2);
        var hero = party.Leader!;

        app.StartRestingActivity(party.Id);
        app.Update(1);

        Assert.Single(hero.LastingEffects.All);
    }

    [Fact]
    public void The_workstations_and_the_furniture_are_saved()
    {
        var (app, party) = FurnishedHouse();
        app.StartWorkstation(party.Id, Workshop.Tannery);
        InstallWorkstation(app, party);
        app.StartRestingActivity(party.Id);
        app.Update(1);

        var save = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(app.CreateSaveData(DateTimeOffset.UnixEpoch)))!;
        var restored = SaveRestorer.Restore(save, CreateWorld(), app.Config, TestObjectMother.CreateMonster, houseTypes: app.HouseTypes,
            currentItems: new ItemCatalog([Chair, Rock]), effects: new EffectCatalog([Comfort]));

        Assert.Equal([Workshop.Tannery], restored.House!.Workstations);
        Assert.Equal(1, restored.House.Furniture.GetQuantity(Chair.Id, 1));
        Assert.Equal(BonusType.Furniture, restored.Parties.Get(party.Id).Leader!.LastingEffects.All.Single().Bonus);
    }

    private static (Core.Application.GameApplication App, Core.Party.Party Party) FurnishedHouse(int chairs = 1)
    {
        var (app, party) = CreateApplication(items: new ItemCatalog([Chair, Rock]), effects: new EffectCatalog([Comfort]));
        BuildTheCottage(app, party);
        var hero = party.Leader!;
        hero.Inventory.AddItem(new Item("Chair", 1, 2, chairs, Chair.Id), 0);
        Assert.True(app.DepositItem(party.Id, PlaceStep(hero, Chair.Id)));
        return (app, party);
    }

    private static PartyPlanStep PlaceStep(Core.Hero.Creature giver, string itemId) =>
        new(PartyPlanAction.Deposit, TargetId: Core.Application.GameApplication.FurnitureDestination, SubjectId: itemId, ItemLevel: 1, HeroId: giver.Id, Sale: SaleMode.All);

    private static void InstallWorkstation(Core.Application.GameApplication app, Core.Party.Party party)
    {
        Fill(app, party, HousePart.Carpentry, planks: 50);
        Fill(app, party, HousePart.Blacksmithing, ingots: 20);
        BuildUntilDone(app, party, HousePart.Carpentry);
        BuildUntilDone(app, party, HousePart.Blacksmithing);
    }
}
