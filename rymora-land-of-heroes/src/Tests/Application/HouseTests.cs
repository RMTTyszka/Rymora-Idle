using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class HouseTests
{
    internal const string Cottage = "cottage";
    internal const string Manor = "manor";
    internal static readonly TilePosition Field = new(0, 0);
    private static readonly TilePosition Town = new(1, 0);
    private static readonly TilePosition Woods = new(2, 0);

    /// <summary>The test hero has 10 points between a skill and its attribute, so a roll of 100 adds 60 progress: 100 + 10 - 50.</summary>
    private const int Passing = 100;
    private const int PassingProgress = 60;
    private const int Failing = 40;

    /// <summary>A cottage part needs 1,000: 20 planks (worth 50) or 8 ingots (worth 125).</summary>
    private const int CottageTotal = 1_000;

    /// <summary>What the test cottage's permit costs; the manor has no price set.</summary>
    private const int CottagePermit = 200;

    [Fact]
    public void A_house_can_start_only_on_a_walkable_tile_outside_every_place_and_region()
    {
        var (app, party) = CreateApplication();

        party.Position = Town;
        Assert.NotNull(app.WhyCannotStartHouse(party.Id, app.HouseTypes[0]));
        party.Position = Woods;
        Assert.NotNull(app.WhyCannotStartHouse(party.Id, app.HouseTypes[0]));
        party.Position = Field;
        Assert.Null(app.WhyCannotStartHouse(party.Id, app.HouseTypes[0]));
    }

    [Fact]
    public void There_is_one_house_per_game()
    {
        var (app, party) = CreateApplication();
        Assert.True(app.StartHouse(party.Id, Cottage));

        party.Position = new TilePosition(3, 0);

        Assert.False(app.CanBuildHouseAt(party.Id));
        Assert.False(app.StartHouse(party.Id, Manor));
        Assert.Same(app.House, app.World.House);
    }

    [Fact]
    public void The_site_has_every_part_of_the_type_and_the_house_is_not_safe_until_it_is_finished()
    {
        var (app, party) = CreateApplication();

        Assert.True(app.StartHouse(party.Id, Cottage));

        Assert.Equal([HousePart.Carpentry, HousePart.Blacksmithing], app.GetHouseSiteParts().Select(part => part.Part));
        Assert.All(app.GetHouseSiteParts(), part => Assert.Equal(CottageTotal, part.Requirement.Total));
        Assert.False(app.World.IsSafe(Field));
        Assert.Null(app.BuiltHouseType);
    }

    [Fact]
    public void A_part_takes_only_its_material_at_the_minimum_level_and_only_what_it_still_needs()
    {
        var (app, party) = CreateApplication(minimumLevel: 2);
        app.StartHouse(party.Id, Cottage);
        var hero = party.Leader!;
        hero.Inventory.AddItem(Plank(level: 1, quantity: 5), 0);
        hero.Inventory.AddItem(Plank(level: 2, quantity: 30), 0);
        hero.Inventory.AddItem(Ingot(level: 2, quantity: 3), 0);

        Assert.False(app.DepositItem(party.Id, Deposit(hero, "plank", 1, HousePart.Carpentry, SaleMode.All)));
        Assert.False(app.DepositItem(party.Id, Deposit(hero, "ingot", 2, HousePart.Carpentry, SaleMode.All)));
        Assert.True(app.DepositItem(party.Id, Deposit(hero, "plank", 2, HousePart.Carpentry, SaleMode.All)));

        Assert.Equal(10, hero.Inventory.GetQuantity("plank", 2));
        Assert.Equal(20, Status(app, HousePart.Carpentry).DepositedUnits);
        Assert.Equal(0, Status(app, HousePart.Carpentry).UnitsStillNeeded);
        Assert.False(app.DepositItem(party.Id, Deposit(hero, "plank", 2, HousePart.Carpentry, SaleMode.All)));
    }

    [Fact]
    public void A_deposit_can_give_units_all_or_everything_above_the_units_to_keep()
    {
        var (app, party) = CreateApplication();
        app.StartHouse(party.Id, Cottage);
        var hero = party.Leader!;
        hero.Inventory.AddItem(Plank(quantity: 12), 0);

        Assert.True(app.DepositItem(party.Id, Deposit(hero, "plank", 1, HousePart.Carpentry, SaleMode.Units, 4)));
        Assert.Equal(8, hero.Inventory.GetQuantity("plank", 1));
        Assert.True(app.DepositItem(party.Id, Deposit(hero, "plank", 1, HousePart.Carpentry, SaleMode.KeepUnits, 3)));
        Assert.Equal(3, hero.Inventory.GetQuantity("plank", 1));
        Assert.Equal(9, Status(app, HousePart.Carpentry).DepositedUnits);
    }

    [Fact]
    public void A_deposit_only_happens_with_the_party_at_the_house_and_never_from_a_locked_stack_into_the_site()
    {
        var (app, party) = CreateApplication();
        app.StartHouse(party.Id, Cottage);
        var hero = party.Leader!;
        hero.Inventory.AddItem(Plank(quantity: 5), 0);
        hero.Inventory.SetLocked("plank", 1, true);

        Assert.False(app.DepositItem(party.Id, Deposit(hero, "plank", 1, HousePart.Carpentry, SaleMode.All)));
        hero.Inventory.SetLocked("plank", 1, false);
        party.Position = Town;
        Assert.False(app.DepositItem(party.Id, Deposit(hero, "plank", 1, HousePart.Carpentry, SaleMode.All)));
        party.Position = Field;
        Assert.True(app.DepositItem(party.Id, Deposit(hero, "plank", 1, HousePart.Carpentry, SaleMode.All)));
    }

    [Fact]
    public void A_test_adds_how_far_the_total_went_past_the_difficulty_and_a_failure_adds_nothing()
    {
        var (app, party) = CreateApplication(sequence: [Failing, Passing]);
        app.StartHouse(party.Id, Cottage);
        Fill(app, party, HousePart.Carpentry, planks: 20);

        Assert.True(app.StartBuilding(party.Id, party.Leader!.Id, HousePart.Carpentry));
        app.Update(10);
        Assert.Equal(0, Status(app, HousePart.Carpentry).Progress);
        app.Update(10);
        Assert.Equal(PassingProgress, Status(app, HousePart.Carpentry).Progress);
    }

    [Fact]
    public void Progress_cannot_pass_what_the_units_in_the_site_are_worth_and_the_action_ends_keeping_it()
    {
        var (app, party) = CreateApplication(Passing);
        app.StartHouse(party.Id, Cottage);
        Fill(app, party, HousePart.Carpentry, planks: 1);

        Assert.True(app.StartBuilding(party.Id, party.Leader!.Id, HousePart.Carpentry));
        app.Update(10);

        var status = Status(app, HousePart.Carpentry);
        Assert.Equal(50, status.Progress);
        Assert.Equal(0, status.DepositedUnits);
        app.Update(10);
        Assert.True(party.ActionQueue.IsIdle);
        Assert.Equal(50, Status(app, HousePart.Carpentry).Progress);
        Assert.NotNull(app.WhyCannotBuild(party.Id, party.Leader!.Id, HousePart.Carpentry));
    }

    [Fact]
    public void Materials_are_used_first_in_first_out_as_the_progress_passes_their_units()
    {
        var (app, party) = CreateApplication(Passing);
        app.StartHouse(party.Id, Cottage);
        var hero = party.Leader!;
        hero.Inventory.AddItem(Plank(level: 1, quantity: 1), 0);
        hero.Inventory.AddItem(Plank(level: 3, quantity: 2), 0);
        Assert.True(app.DepositItem(party.Id, Deposit(hero, "plank", 1, HousePart.Carpentry, SaleMode.All)));
        Assert.True(app.DepositItem(party.Id, Deposit(hero, "plank", 3, HousePart.Carpentry, SaleMode.All)));

        Assert.True(app.StartBuilding(party.Id, hero.Id, HousePart.Carpentry));
        app.Update(10);

        var waiting = app.House!.Site!.Find(HousePart.Carpentry)!.Deposits;
        Assert.Equal([(3, 1)], waiting.Select(item => (item.Level, item.Quantity)));
        Assert.Equal(PassingProgress, Status(app, HousePart.Carpentry).Progress);
    }

    [Fact]
    public void Building_can_stop_and_go_on_with_the_progress_kept()
    {
        var (app, party) = CreateApplication(Passing);
        app.StartHouse(party.Id, Cottage);
        Fill(app, party, HousePart.Carpentry, planks: 20);
        app.StartBuilding(party.Id, party.Leader!.Id, HousePart.Carpentry);
        app.Update(10);

        app.StopActivity(party.Id);
        Assert.Equal(PassingProgress, Status(app, HousePart.Carpentry).Progress);
        app.StartBuilding(party.Id, party.Leader!.Id, HousePart.Carpentry);
        app.Update(10);

        Assert.Equal(PassingProgress * 2, Status(app, HousePart.Carpentry).Progress);
    }

    [Fact]
    public void Every_part_needs_the_full_total_and_the_house_is_finished_when_all_are_full()
    {
        var (app, party) = CreateApplication(Passing);
        app.StartHouse(party.Id, Cottage);
        Fill(app, party, HousePart.Carpentry, planks: 20);
        Fill(app, party, HousePart.Blacksmithing, ingots: 8);

        BuildUntilDone(app, party, HousePart.Carpentry);
        Assert.True(Status(app, HousePart.Carpentry).IsComplete);
        Assert.Null(app.BuiltHouseType);
        Assert.False(app.World.IsSafe(Field));

        BuildUntilDone(app, party, HousePart.Blacksmithing);

        Assert.Equal(Cottage, app.BuiltHouseType?.Id);
        Assert.Null(app.House!.Site);
        Assert.True(app.World.IsSafe(Field));
        Assert.Contains(app.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.HouseBuilt);
    }

    [Fact]
    public void A_finished_house_is_safe_so_the_party_rests_without_a_shelter_and_meets_no_encounter()
    {
        var (app, party) = CreateApplication(Passing);
        Assert.False(app.StartRestingActivity(party.Id));
        BuildTheCottage(app, party);

        Assert.True(app.StartRestingActivity(party.Id));
    }

    [Fact]
    public void An_upgrade_is_a_new_site_on_the_same_tile_at_the_full_cost_while_the_house_keeps_working()
    {
        var (app, party) = CreateApplication(Passing);
        BuildTheCottage(app, party);

        Assert.Null(app.WhyCannotStartHouse(party.Id, app.FindHouseType(Manor)!));
        Assert.NotNull(app.WhyCannotStartHouse(party.Id, app.FindHouseType(Cottage)!));
        Assert.True(app.StartHouse(party.Id, Manor));

        Assert.Equal(Cottage, app.BuiltHouseType?.Id);
        Assert.True(app.World.IsSafe(Field));
        Assert.All(app.GetHouseSiteParts(), part => Assert.Equal(0, part.Progress));
        Assert.Equal([2_000, 2_000, 2_000], app.GetHouseSiteParts().Select(part => part.Requirement.Total));
        Assert.Equal([1, 1, 1], app.GetHouseSiteParts().Select(part => part.Requirement.MinimumLevel));
        Assert.NotNull(app.WhyCannotStartHouse(party.Id, app.FindHouseType(Cottage)!));
    }

    [Fact]
    public void A_part_with_no_material_only_needs_tests()
    {
        var (app, party) = CreateApplication(Passing);
        BuildTheCottage(app, party);
        app.StartHouse(party.Id, Manor);
        var animals = Status(app, HousePart.AnimalTaming);

        Assert.Null(animals.Requirement.Material);
        Assert.True(animals.CanAdvance);
        Assert.True(app.StartBuilding(party.Id, party.Leader!.Id, HousePart.AnimalTaming));
        app.Update(10);

        Assert.Equal(PassingProgress, Status(app, HousePart.AnimalTaming).Progress);
    }

    [Fact]
    public void Two_parties_at_the_house_can_build_different_parts_at_the_same_time()
    {
        var (app, party) = CreateApplication(Passing, withSecondParty: true);
        var second = app.Parties.Get("second");
        app.StartHouse(party.Id, Cottage);
        Fill(app, party, HousePart.Carpentry, planks: 20);
        Fill(app, party, HousePart.Blacksmithing, ingots: 8);

        Assert.True(app.StartBuilding(party.Id, party.Leader!.Id, HousePart.Carpentry));
        Assert.True(app.StartBuilding(second.Id, second.Leader!.Id, HousePart.Blacksmithing));
        app.Update(10);

        Assert.Equal(PassingProgress, Status(app, HousePart.Carpentry).Progress);
        Assert.Equal(PassingProgress, Status(app, HousePart.Blacksmithing).Progress);
    }

    [Fact]
    public void The_storage_holds_the_finished_types_weight_and_heroes_take_items_back()
    {
        var (app, party) = CreateApplication(Passing);
        var hero = party.Leader!;
        hero.Inventory.AddItem(new Item("Rock", 1, 10, 5, "rock"), 0);
        Assert.False(app.DepositItem(party.Id, Deposit(hero, "rock", 1, null, SaleMode.All)));
        BuildTheCottage(app, party);

        Assert.True(app.DepositItem(party.Id, Deposit(hero, "rock", 1, null, SaleMode.Units, 3)));
        Assert.Equal((30f, 100f), app.GetStorageWeight());
        Assert.True(app.DepositItem(party.Id, Deposit(hero, "rock", 1, null, SaleMode.All)));
        Assert.Equal(50f, app.GetStorageWeight().Used);
        hero.Inventory.AddItem(new Item("Rock", 1, 10, 6, "rock"), 0);
        Assert.True(app.DepositItem(party.Id, Deposit(hero, "rock", 1, null, SaleMode.All)));
        Assert.Equal(100f, app.GetStorageWeight().Used);
        hero.Inventory.AddItem(new Item("Rock", 1, 10, 1, "rock"), 0);
        Assert.False(app.DepositItem(party.Id, Deposit(hero, "rock", 1, null, SaleMode.All)));

        Assert.True(app.TakeFromStorage(party.Id, hero, "rock", 1, 4));
        Assert.Equal(60f, app.GetStorageWeight().Used);
        Assert.Equal(6, hero.Inventory.GetQuantity("rock", 1));
    }

    [Fact]
    public void A_locked_stack_can_be_stored_because_nothing_is_lost()
    {
        var (app, party) = CreateApplication(Passing);
        BuildTheCottage(app, party);
        var hero = party.Leader!;
        hero.Inventory.AddItem(new Item("Rock", 1, 1, 2, "rock"), 0);
        hero.Inventory.SetLocked("rock", 1, true);

        Assert.True(app.DepositItem(party.Id, Deposit(hero, "rock", 1, null, SaleMode.All)));
    }

    [Fact]
    public void A_mount_stores_items_from_its_own_backpack()
    {
        var (app, party) = CreateApplication(Passing);
        BuildTheCottage(app, party);
        var mount = TestObjectMother.CreateCreature("Horse");
        party.Leader!.SetMount(mount);
        mount.Inventory.AddItem(new Item("Rock", 1, 1, 4, "rock"), 0);

        Assert.True(app.DepositItem(party.Id, new PartyPlanStep(PartyPlanAction.Deposit, TargetId: "storage", SubjectId: "rock", ItemLevel: 1,
            HeroId: mount.Id, Sale: SaleMode.All)));

        Assert.Equal(0, mount.Inventory.GetQuantity("rock", 1));
        Assert.Equal(4, app.House!.Storage.GetQuantity("rock", 1));
    }

    [Fact]
    public void Animals_and_mounts_kept_at_the_house_count_together_against_the_types_limit()
    {
        var (app, party) = CreateApplication(Passing);
        BuildTheCottage(app, party);
        var second = TestObjectMother.CreateCreature("Second");
        party.AddMember(second);
        var hero = party.Leader!;
        hero.SetCompanion(new TamedAnimal(TestObjectMother.CreateCreature("Wolf"), TerrainType.Plain));
        hero.SetMount(TestObjectMother.CreateCreature("Horse"));
        second.SetMount(TestObjectMother.CreateCreature("Pony"));

        Assert.True(app.KeepAnimal(party.Id, hero.Id));
        Assert.True(app.KeepMount(party.Id, hero.Id));
        Assert.NotNull(app.WhyCannotKeepMount(party.Id, second.Id));
        Assert.False(app.KeepMount(party.Id, second.Id));

        Assert.Equal(2, app.House!.KeptCount);
        Assert.Null(hero.Companion);
        Assert.Null(hero.Mount);
    }

    [Fact]
    public void A_hero_takes_an_animal_back_only_while_the_party_has_no_fighting_animal_and_the_hero_has_none()
    {
        var (app, party) = CreateApplication(Passing);
        BuildTheCottage(app, party);
        var hero = party.Leader!;
        var wolf = new TamedAnimal(TestObjectMother.CreateCreature("Wolf"), TerrainType.Plain);
        hero.SetCompanion(wolf);
        app.KeepAnimal(party.Id, hero.Id);
        hero.SetCompanion(new TamedAnimal(TestObjectMother.CreateCreature("Bear"), TerrainType.Plain));

        Assert.NotNull(app.WhyCannotTakeAnimal(party.Id, hero.Id, wolf));
        hero.SetCompanion(null);
        Assert.True(app.TakeAnimal(party.Id, hero.Id, wolf));

        Assert.Same(wolf, hero.Companion);
        Assert.Equal(0, app.House!.KeptCount);
    }

    [Fact]
    public void A_house_still_being_built_for_the_first_time_keeps_nothing()
    {
        var (app, party) = CreateApplication(Passing);
        app.StartHouse(party.Id, Cottage);
        party.Leader!.SetMount(TestObjectMother.CreateCreature("Horse"));

        Assert.NotNull(app.WhyCannotKeepMount(party.Id, party.Leader!.Id));
    }

    [Fact]
    public void A_plan_deposits_and_builds_and_a_macro_repeats_the_same_steps()
    {
        var (app, party) = CreateApplication(Passing);
        app.StartHouse(party.Id, Cottage);
        var hero = party.Leader!;
        hero.Inventory.AddItem(Plank(quantity: 20), 0);
        Assert.True(app.BeginPlan(party.Id));
        Assert.True(app.AddPlanStep(party.Id, Deposit(hero, "plank", 1, HousePart.Carpentry, SaleMode.All)));
        Assert.True(app.AddPlanStep(party.Id, new PartyPlanStep(PartyPlanAction.Build, Amount: 2, TargetId: nameof(HousePart.Carpentry), HeroId: hero.Id)));
        Assert.True(app.ExecutePlan(party.Id));

        app.Update(1);
        app.Update(20);

        Assert.Equal(PartyPlanStatus.Completed, party.Plan!.Status);
        Assert.Equal(PassingProgress * 2, Status(app, HousePart.Carpentry).Progress);
        Assert.Equal(20 - 3, Status(app, HousePart.Carpentry).DepositedUnits);
    }

    [Fact]
    public void A_step_that_cannot_run_is_skipped_and_the_plan_goes_on()
    {
        var (app, party) = CreateApplication(Passing);
        app.StartHouse(party.Id, Cottage);
        var hero = party.Leader!;
        Assert.True(app.BeginPlan(party.Id));
        Assert.True(app.AddPlanStep(party.Id, Deposit(hero, "plank", 1, HousePart.Carpentry, SaleMode.All)));
        Assert.True(app.AddPlanStep(party.Id, new PartyPlanStep(PartyPlanAction.Build, Amount: 1, TargetId: nameof(HousePart.Carpentry), HeroId: hero.Id)));
        Assert.True(app.ExecutePlan(party.Id));

        app.Update(1);
        app.Update(1);

        Assert.True(party.Plan!.WasSkipped(0));
        Assert.True(party.Plan.WasSkipped(1));
    }

    [Fact]
    public void A_macro_records_each_test_of_a_build_as_a_repeat_of_the_same_step()
    {
        var (app, party) = CreateApplication(Passing);
        app.StartHouse(party.Id, Cottage);
        Fill(app, party, HousePart.Carpentry, planks: 20);
        var hero = party.Leader!;
        app.StartRecordingMacro(party.Id);

        Assert.True(app.StartBuilding(party.Id, hero.Id, HousePart.Carpentry));
        app.Update(20);

        var recorded = party.Automation.Recording!.Actions;
        Assert.Equal(new PartyPlanStep(PartyPlanAction.Build, Amount: 1, TargetId: nameof(HousePart.Carpentry), HeroId: hero.Id), recorded[^1].Step);
        Assert.Equal(RepeatPolicy.Count(2), recorded[^1].Repeat);
    }

    [Fact]
    public void The_house_its_site_its_storage_and_what_it_keeps_survive_a_save()
    {
        var (app, party) = CreateApplication(Passing);
        BuildTheCottage(app, party);
        app.StartHouse(party.Id, Manor);
        var hero = party.Leader!;
        hero.Inventory.AddItem(Plank(level: 2, quantity: 5), 0);
        hero.Inventory.AddItem(new Item("Rock", 1, 1, 7, "rock"), 0);
        app.DepositItem(party.Id, Deposit(hero, "plank", 2, HousePart.Carpentry, SaleMode.All));
        app.DepositItem(party.Id, Deposit(hero, "rock", 1, null, SaleMode.All));
        app.StartBuilding(party.Id, hero.Id, HousePart.AnimalTaming);
        app.Update(10);
        app.StopActivity(party.Id);
        hero.SetMount(TestObjectMother.CreateCreature("Horse"));
        app.KeepMount(party.Id, hero.Id);

        var save = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(app.CreateSaveData(DateTimeOffset.UnixEpoch)))!;
        var restored = SaveRestorer.Restore(save, CreateWorld(), app.Config, TestObjectMother.CreateMonster, houseTypes: app.HouseTypes);

        var house = restored.House!;
        Assert.Equal((Field, Cottage, Manor), (house.Position, house.BuiltTypeId, house.Site?.TypeId));
        Assert.Equal(PassingProgress, house.Site!.Find(HousePart.AnimalTaming)!.Progress);
        Assert.Equal(5, house.Site.Find(HousePart.Carpentry)!.DepositedUnits);
        Assert.Equal(7, house.Storage.GetQuantity("rock", 1));
        Assert.Single(house.KeptMounts);
        Assert.True(restored.World.IsSafe(Field));
    }

    [Fact]
    public void A_saved_build_action_goes_on_after_loading()
    {
        var (app, party) = CreateApplication(Passing);
        app.StartHouse(party.Id, Cottage);
        Fill(app, party, HousePart.Carpentry, planks: 20);
        app.StartBuilding(party.Id, party.Leader!.Id, HousePart.Carpentry);
        app.Update(5);

        var save = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(app.CreateSaveData(DateTimeOffset.UnixEpoch)))!;
        var restored = SaveRestorer.Restore(save, CreateWorld(), app.Config, TestObjectMother.CreateMonster, new FixedRandomSource(Passing), houseTypes: app.HouseTypes);
        restored.Update(5);

        Assert.Equal(PassingProgress, restored.GetHouseSiteParts().First(part => part.Part == HousePart.Carpentry).Progress);
    }

    [Fact]
    public void A_house_needs_the_permit_of_its_size_for_the_first_house_and_for_an_upgrade()
    {
        var (app, party) = CreateApplication(withPermits: false, coins: CottagePermit);
        Assert.False(app.StartHouse(party.Id, Cottage));
        Assert.NotNull(app.WhyCannotStartHouse(party.Id, app.HouseTypes[0]));

        party.Position = Town;
        Assert.True(app.TryBuyPermit(party.Id, Cottage, out _));
        party.Position = Field;
        BuildTheCottage(app, party);

        Assert.False(app.StartHouse(party.Id, Manor));
        app.World.GrantHousePermit(Manor);
        Assert.True(app.StartHouse(party.Id, Manor));
    }

    [Fact]
    public void A_permit_is_bought_once_in_a_place_that_sells_them_with_the_groups_coins()
    {
        var (app, party) = CreateApplication(withPermits: false, coins: CottagePermit + 50);

        Assert.False(app.TryBuyPermit(party.Id, Cottage, out var elsewhere));
        Assert.NotNull(elsewhere);
        party.Position = Town;
        Assert.True(app.TryBuyPermit(party.Id, Cottage, out _));
        Assert.Equal(50, party.Coins);
        Assert.True(app.World.HasHousePermit(Cottage));
        Assert.False(app.TryBuyPermit(party.Id, Cottage, out var again));
        Assert.NotNull(again);
        Assert.Equal(50, party.Coins);
    }

    [Fact]
    public void A_permit_the_group_cannot_pay_or_with_no_price_set_is_not_bought()
    {
        var (app, party) = CreateApplication(withPermits: false, coins: CottagePermit - 1);
        party.Position = Town;

        Assert.False(app.TryBuyPermit(party.Id, Cottage, out var poor));
        Assert.NotNull(poor);
        Assert.False(app.TryBuyPermit(party.Id, Manor, out var unpriced));
        Assert.NotNull(unpriced);
        Assert.Equal(CottagePermit - 1, party.Coins);
        Assert.Empty(app.World.HousePermits);
    }

    [Fact]
    public void Buying_a_permit_is_a_plan_step()
    {
        var (app, party) = CreateApplication(withPermits: false, coins: CottagePermit);
        party.Position = Town;

        Assert.True(app.BeginPlan(party.Id));
        Assert.True(app.AddPlanStep(party.Id, new PartyPlanStep(PartyPlanAction.BuyPermit, TargetId: Cottage)));
        Assert.True(app.ExecutePlan(party.Id));
        app.Update(1);

        Assert.True(app.World.HasHousePermit(Cottage));
        Assert.Equal(PartyPlanStatus.Completed, party.Plan!.Status);
    }

    [Fact]
    public void A_plan_step_that_buys_a_permit_no_one_sells_here_cannot_be_added()
    {
        var (app, party) = CreateApplication(withPermits: false, coins: CottagePermit);

        Assert.True(app.BeginPlan(party.Id));
        Assert.False(app.AddPlanStep(party.Id, new PartyPlanStep(PartyPlanAction.BuyPermit, TargetId: Cottage)));
    }

    [Fact]
    public void A_macro_records_the_purchase_of_a_permit()
    {
        var (app, party) = CreateApplication(withPermits: false, coins: CottagePermit);
        party.Position = Town;
        app.StartRecordingMacro(party.Id);

        Assert.True(app.TryBuyPermit(party.Id, Cottage, out _));

        Assert.Equal(new PartyPlanStep(PartyPlanAction.BuyPermit, TargetId: Cottage), party.Automation.Recording!.Actions[^1].Step);
    }

    [Fact]
    public void The_permits_are_saved()
    {
        var (app, party) = CreateApplication(withPermits: false);
        app.World.GrantHousePermit(Manor);

        var save = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(app.CreateSaveData(DateTimeOffset.UnixEpoch)))!;
        var restored = SaveRestorer.Restore(save, CreateWorld(), app.Config, TestObjectMother.CreateMonster, houseTypes: app.HouseTypes);

        Assert.Equal([Manor], restored.World.HousePermits);
    }

    private static HousePartStatus Status(GameApplication app, HousePart part) => app.GetHouseSiteParts().First(status => status.Part == part);

    internal static Item Plank(int level = 1, int quantity = 1) => new($"Plank {level}", level, 1, quantity, "plank", MaterialKind.Plank);

    internal static Item Ingot(int level = 1, int quantity = 1) => new($"Ingot {level}", level, 1, quantity, "ingot", MaterialKind.Ingot);

    private static PartyPlanStep Deposit(Creature giver, string itemId, int level, HousePart? part, SaleMode mode, int amount = 0) =>
        new(PartyPlanAction.Deposit, TargetId: part?.ToString() ?? GameApplication.StorageDestination, SubjectId: itemId, ItemLevel: level,
            HeroId: giver.Id, Sale: mode, Amount: amount);

    /// <summary>Puts the materials of a whole part in the site, from the hero.</summary>
    internal static void Fill(GameApplication app, GameParty party, HousePart part, int planks = 0, int ingots = 0, int level = 1)
    {
        var hero = party.Leader!;
        hero.Inventory.AddItem(part == HousePart.Carpentry ? Plank(level, planks) : Ingot(level, ingots), 0);
        Assert.True(app.DepositItem(party.Id, Deposit(hero, part == HousePart.Carpentry ? "plank" : "ingot", level, part, SaleMode.All)));
    }

    /// <summary>Builds a part with every roll passing until it is full.</summary>
    internal static void BuildUntilDone(GameApplication app, GameParty party, HousePart part)
    {
        Assert.True(app.StartBuilding(party.Id, party.Leader!.Id, part));
        for (var tests = 0; tests < 100 && !party.ActionQueue.IsIdle; tests++)
        {
            app.Update(10);
        }
    }

    internal static void BuildTheCottage(GameApplication app, GameParty party, int materialLevel = 1)
    {
        app.StartHouse(party.Id, Cottage);
        Fill(app, party, HousePart.Carpentry, planks: 20, level: materialLevel);
        Fill(app, party, HousePart.Blacksmithing, ingots: 8, level: materialLevel);
        BuildUntilDone(app, party, HousePart.Carpentry);
        BuildUntilDone(app, party, HousePart.Blacksmithing);
        Assert.Equal(Cottage, app.BuiltHouseType?.Id);
    }

    internal static WorldState CreateWorld(IReadOnlyDictionary<PartyActionType, HazardMaterials>? hazardMaterials = null)
    {
        var terrain = new TerrainData(TerrainType.Plain, true, 90, 1, 0, false, false, false);
        var zone = new ZoneData("outskirts", "Outskirts", 1, 0);
        var place = new PlaceDefinition("town", "Town", Town, SellsHousePermits: true);
        var region = new RegionData("woods", "Woods", 0, []);
        return new WorldState([
            new WorldTile(Field, terrain, null, zone),
            new WorldTile(Town, terrain, null, zone) { Place = place },
            new WorldTile(Woods, terrain, region, zone),
            new WorldTile(new TilePosition(3, 0), terrain, null, zone)
        ], hazardMaterials: hazardMaterials);
    }

    /// <summary>
    /// A world with a field, a town and woods, and a game with a cottage (two parts, 1,000 each, storage 100, keeps 2) and a manor
    /// (three parts, 2,000 each). Every skill test rolls <paramref name="roll"/>.
    /// </summary>
    internal static (GameApplication App, GameParty Party) CreateApplication(int roll = Passing, int minimumLevel = 1, bool withSecondParty = false, int[]? sequence = null,
        bool withPermits = true, long coins = 0, ItemCatalog? items = null, EffectCatalog? effects = null, int gardenPlots = 0,
        IReadOnlyList<CraftingRecipe>? recipes = null, IReadOnlyDictionary<PartyActionType, HazardMaterials>? hazardMaterials = null,
        Func<string, MonsterTemplate?>? monsterOf = null, SkillTestConfig? skillTests = null, IRandomSource? random = null)
    {
        var party = new GameParty("builders", Field, coins);
        party.AddMember(TestObjectMother.CreateCreature("Builder"));
        var parties = new List<GameParty> { party };
        if (withSecondParty)
        {
            var second = new GameParty("second", Field);
            second.AddMember(TestObjectMother.CreateCreature("Second"));
            parties.Add(second);
        }

        var cottage = new HouseType(Cottage, "Cottage", CottageTotal, minimumLevel, [HousePart.Carpentry, HousePart.Blacksmithing], 100, 1, gardenPlots > 0, false, 2,
            PermitPrice: CottagePermit, FurnitureSlots: 2, GardenPlots: gardenPlots);
        var manor = new HouseType(Manor, "Manor", 2_000, 1, [HousePart.Carpentry, HousePart.Blacksmithing, HousePart.AnimalTaming], 300, 3, true, true, 4);
        var config = TestObjectMother.CreateGameConfig() with { SkillTests = skillTests ?? SkillTestConfig.Default };
        var app = new GameApplication(CreateWorld(hazardMaterials), parties, config, TestObjectMother.CreateMonster, random ?? (sequence is null ? new FixedRandomSource(roll) : new SequenceRandomSource(sequence)),
            progressionRandomSource: new FixedRandomSource(10_000), recipes: recipes, houseTypes: [cottage, manor], items: items, effects: effects, monsterOf: monsterOf);
        if (withPermits)
        {
            app.World.GrantHousePermit(Cottage);
            app.World.GrantHousePermit(Manor);
        }

        return (app, party);
    }
}
