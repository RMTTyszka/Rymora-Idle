using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class HeroActivityTests
{
    private static readonly TilePosition Mine = new(0, 0);
    private static readonly TilePosition Forest = new(1, 0);
    private static readonly TilePosition Plain = new(2, 0);
    private static readonly TilePosition Town = new(3, 0);
    private static readonly MaterialItem Iron = new("Iron", 1, 3, Kind: MaterialKind.Ore);
    private static readonly MaterialItem Oak = new("Oak", 1, 4, Kind: MaterialKind.Wood);
    private static readonly EncounterTemplate Goblin = new(
        "plain-encounter", "Goblin",
        [new CreatureTemplate("Goblin")]);

    [Fact]
    public void Gatherers_continue_working_after_selecting_a_hero_in_combat()
    {
        var application = CreateApplication();

        Assert.True(application.StartGatheringActivity("miner", PartyActionType.Mine, Iron));
        Assert.True(application.StartGatheringActivity("woodcutter", PartyActionType.CutWood, Oak));
        Assert.True(application.StartCombatActivity("fighter", Goblin));
        application.SelectParty("fighter");
        application.Update(1);

        var miner = application.Parties.Get("miner");
        var woodcutter = application.Parties.Get("woodcutter");
        Assert.Equal(1, miner.Leader!.Inventory.GetQuantity("Iron", 1));
        Assert.Equal(1, woodcutter.Leader!.Inventory.GetQuantity("Oak", 1));
        Assert.Equal(Mine, miner.Position);
        Assert.Equal(Forest, woodcutter.Position);
        Assert.Contains("fighter", application.ActiveCombats.Keys);
    }

    [Fact]
    public void Traveling_replaces_only_the_selected_heros_work()
    {
        var application = CreateApplication();
        application.StartGatheringActivity("miner", PartyActionType.Mine, Iron);
        application.StartGatheringActivity("woodcutter", PartyActionType.CutWood, Oak);
        application.Update(1);

        Assert.True(application.StartTravelActivity("miner", Forest));
        Assert.False(application.StartGatheringActivity("miner", PartyActionType.Mine, Iron));
        Assert.False(application.StartGatheringActivity("miner", PartyActionType.CutWood, Oak));
        Assert.False(application.StartCombatActivity("miner", Goblin));
        application.Update(2);
        Assert.True(application.StartGatheringActivity("miner", PartyActionType.CutWood, Oak));
        application.Update(1);
        application.StopActivity("miner");
        application.Update(1);

        var miner = application.Parties.Get("miner");
        Assert.True(miner.ActionQueue.IsIdle);
        Assert.Equal(1, miner.Leader!.Inventory.GetQuantity("Iron", 1));
        Assert.Equal(1, miner.Leader!.Inventory.GetQuantity("Oak", 1));
        Assert.Equal(5, application.Parties.Get("woodcutter").Leader!.Inventory.GetQuantity("Oak", 1));
    }

    [Fact]
    public void Retreat_ends_combat_without_restoring_life_or_resuming_old_work()
    {
        var application = CreateApplication();
        application.Parties.Get("fighter").Position = Mine;
        Assert.True(application.StartGatheringActivity("fighter", PartyActionType.Mine, Iron));
        Assert.True(application.StartCombatActivity("fighter", Goblin));
        Assert.False(application.StartCombatActivity("fighter", Goblin));
        Assert.False(application.StartGatheringActivity("fighter", PartyActionType.Mine, Iron));
        var fighter = application.Parties.Get("fighter");
        fighter.Leader!.TakeDamage(10);

        application.StopActivity("fighter");
        application.Update(1);

        Assert.Empty(application.ActiveCombats);
        Assert.False(fighter.IsInCombat);
        Assert.Equal(fighter.Leader.MaxLife - 10, fighter.Leader.Life);
        Assert.True(fighter.ActionQueue.IsIdle);
    }

    [Fact]
    public void Direct_collection_keeps_its_progress_and_repeats_after_loading()
    {
        var application = CreateApplication();
        application.StartGatheringActivity("miner", PartyActionType.Mine, Iron);
        application.Update(0.5f);
        var save = application.CreateSaveData(DateTimeOffset.UtcNow);

        var restored = SaveRestorer.Restore(
            save, application.World, application.Config, TestObjectMother.CreateMonster,
            new SequenceRandomSource(1, 1));
        restored.Update(0.5f);
        restored.Update(1);

        Assert.Equal(2, restored.Parties.Get("miner").Leader!.Inventory.GetQuantity("Iron", 1));
    }

    [Fact]
    public void The_chosen_hero_gathers_and_keeps_gathering_after_loading()
    {
        var application = CreateApplication();
        var party = application.Parties.Get("miner");
        var companion = TestObjectMother.CreateCreature("Bram");
        party.AddMember(companion);
        Assert.True(application.StartGatheringActivity("miner", companion.Id, PartyActionType.Mine, Iron));
        application.Update(1);
        var save = application.CreateSaveData(DateTimeOffset.UtcNow);

        var restored = SaveRestorer.Restore(
            save, application.World, application.Config, TestObjectMother.CreateMonster,
            new SequenceRandomSource(1, 1));
        restored.Update(1);

        var restoredParty = restored.Parties.Get("miner");
        Assert.Equal(2, restoredParty.Members.Single(member => member.Id == companion.Id).Inventory.GetQuantity("Iron", 1));
        Assert.Equal(0, restoredParty.Leader!.Inventory.GetQuantity("Iron", 1));
    }

    [Fact]
    public void A_recorded_gathering_remembers_which_hero_gathered()
    {
        var application = CreateApplication();
        var party = application.Parties.Get("miner");
        var companion = TestObjectMother.CreateCreature("Bram");
        party.AddMember(companion);
        application.StartRecordingMacro("miner");

        application.StartGatheringActivity("miner", companion.Id, PartyActionType.Mine, Iron);
        application.Update(1);

        var gather = Assert.Single(party.Automation.Recording!.Actions.OfType<GatherMacroAction>());
        Assert.Equal(companion.Id, gather.HeroId);
    }

    [Fact]
    public void A_dead_or_unknown_hero_cannot_start_gathering()
    {
        var application = CreateApplication();
        var party = application.Parties.Get("miner");
        var companion = TestObjectMother.CreateCreature("Bram");
        party.AddMember(companion);
        companion.TakeDamage(companion.MaxLife);

        Assert.False(application.StartGatheringActivity("miner", companion.Id, PartyActionType.Mine, Iron));
        Assert.False(application.StartGatheringActivity("miner", "nobody", PartyActionType.Mine, Iron));
    }

    [Theory]
    [InlineData(PartyActionType.Mine, 3)]
    [InlineData(PartyActionType.CutWood, 2)]
    public void Restored_direct_collection_uses_current_duration_and_keeps_cycle_progress(PartyActionType action, float duration)
    {
        var application = CreateApplication(miningActionTime: 0.1f, woodcuttingActionTime: 0.1f);
        var material = action == PartyActionType.Mine ? Iron : Oak;
        var site = action == PartyActionType.Mine ? Mine : Forest;
        application.Parties.Get("miner").Position = site;
        application.Parties.Get("woodcutter").Position = site;
        application.StartGatheringActivity("miner", action, material);
        application.Update(0.05f);
        application.StartGatheringActivity("woodcutter", action, material);
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var config = application.Config with
        {
            Collection = application.Config.Collection with { MiningActionTime = 3, WoodcuttingActionTime = 2 }
        };

        var restored = SaveRestorer.Restore(
            save, application.World, config, TestObjectMother.CreateMonster, new SequenceRandomSource(1));

        var miner = restored.Parties.Get("miner");
        Assert.Equal(duration, miner.ActionQueue.Current!.Request.TimeToExecute);
        Assert.Equal(duration / 2, miner.ActionQueue.Current.CurrentTime);
        Assert.Equal(duration, Assert.Single(restored.Parties.Get("woodcutter").ActionQueue.PendingRequests).TimeToExecute);
        restored.Update(duration / 2);
        Assert.Equal(1, miner.Leader!.Inventory.GetQuantity(material.Name, material.Level));
    }

    [Fact]
    public void Map_collection_still_requires_the_correct_terrain()
    {
        var application = CreateApplication();
        application.EnqueueAction("woodcutter", new PartyActionRequest(
            PartyActionType.Mine, PartyActionEndType.ByCount, 1,
            LimitCount: 1, ItemName: Iron.Name, ItemLevel: Iron.Level, ItemWeight: Iron.Weight));

        application.Update(1);

        Assert.Empty(application.Parties.Get("woodcutter").Leader!.Inventory.Items);
    }

    [Fact]
    public void Defeated_hero_can_revive_and_resume_activities()
    {
        var application = CreateApplication();
        var hero = application.Parties.Get("fighter").Leader!;
        Assert.False(application.ReviveHero("fighter"));
        hero.TakeDamage(hero.MaxLife);
        Assert.True(application.StartTravelActivity("fighter", Town));
        application.Update(0.75f);
        Assert.False(application.ReviveHero("fighter"));
        Assert.False(application.StartGatheringActivity("fighter", PartyActionType.Mine, Iron));
        application.Update(0.25f);

        Assert.True(application.ReviveHero("fighter"));

        Assert.Collection(application.ActivityHistory.Entries,
            entry => Assert.Equal(ActivityEventKind.SpiritTravelStarted, entry.Kind),
            entry => Assert.Equal(ActivityEventKind.SpiritArrived, entry.Kind),
            entry => Assert.Equal(ActivityEventKind.HeroRevived, entry.Kind));

        Assert.Equal(1, hero.Life);
        Assert.Equal(1, hero.SpiritPoints);
        Assert.True(application.StartTravelActivity("fighter", Mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Revival_requires_a_church_even_when_a_nearer_location_is_safe(bool townRegionIsSafe)
    {
        var original = CreateApplication();
        var townRegion = original.World.GetRegion(Town);
        var wildRegion = original.World.GetRegion(Mine);
        var world = new WorldState(original.World.Tiles.Select(tile =>
            tile.Position == Plain ? tile with { Region = townRegion }
            : tile.Position == Town && !townRegionIsSafe ? tile with { Region = wildRegion }
            : tile));
        var heroParty = original.Parties.Get("fighter");
        var application = new GameApplication(world, [heroParty], original.Config, TestObjectMother.CreateMonster);
        var hero = heroParty.Leader!;
        hero.TakeDamage(hero.MaxLife);

        Assert.Equal(Plain, heroParty.Position);
        Assert.False(application.CanReviveHero(heroParty.Id));
        Assert.False(application.ReviveHero(heroParty.Id));
        Assert.Equal(0, hero.Life);

        application.Update(0);

        Assert.Equal(Plain, heroParty.Position);
        Assert.False(application.CanReviveHero(heroParty.Id));
        Assert.False(application.StartTravelActivity(heroParty.Id, Mine));
        Assert.True(application.StartTravelActivity(heroParty.Id, Town));
        application.Update(1);

        Assert.Equal(Town, heroParty.Position);
        Assert.True(application.CanReviveHero(heroParty.Id));
        Assert.True(application.ReviveHero(heroParty.Id));
        Assert.Equal(1, hero.Life);
        Assert.Equal(1, hero.SpiritPoints);
    }

    [Fact]
    public void Spirit_travel_resumes_after_loading_without_encounters_or_early_resurrection()
    {
        var original = CreateApplication();
        var miner = original.Parties.Get("miner");
        var config = original.Config with { EncounterProbability = 100 };
        var application = new GameApplication(original.World, [miner], config, TestObjectMother.CreateMonster);
        Assert.True(application.StartCombatActivity(miner.Id, Goblin));
        miner.Leader!.TakeDamage(miner.Leader.MaxLife);
        application.Update(0);
        Assert.Equal(Mine, miner.Position);
        Assert.False(application.ReviveHero(miner.Id));
        application.Update(10);
        Assert.Equal(Mine, miner.Position);
        Assert.True(miner.ActionQueue.IsIdle);
        Assert.False(application.StartTravelActivity(miner.Id, Forest));
        Assert.True(application.StartTravelActivity(miner.Id, Town));

        application.Update(2);
        Assert.Equal(Forest, miner.Position);
        Assert.False(miner.IsInCombat);
        Assert.False(application.ReviveHero(miner.Id));

        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, application.World, config, TestObjectMother.CreateMonster);
        restored.StopActivity(miner.Id);
        restored.Update(1.75f);
        var spirit = restored.Parties.Get(miner.Id);
        Assert.Equal(Plain, spirit.Position);
        Assert.False(spirit.IsInCombat);
        Assert.False(restored.ReviveHero(miner.Id));

        restored.Update(0.25f);
        Assert.Equal(Town, spirit.Position);
        Assert.True(spirit.ActionQueue.IsIdle);
        Assert.True(restored.ReviveHero(miner.Id));
    }

    [Fact]
    public void Safe_town_has_no_gathering_or_combat_and_mine_has_no_woodcutting()
    {
        var application = CreateApplication();
        Assert.False(application.StartGatheringActivity("miner", PartyActionType.CutWood, Oak));
        application.Parties.Get("miner").Position = Town;

        Assert.False(application.StartGatheringActivity("miner", PartyActionType.Mine, Iron));
        Assert.False(application.StartGatheringActivity("miner", PartyActionType.CutWood, Oak));
        Assert.False(application.StartCombatActivity("miner", Goblin));
        Assert.False(application.StartTravelActivity("miner", Town));
        Assert.False(application.StartTravelActivity("miner", new TilePosition(99, 99)));
        Assert.True(application.Parties.Get("miner").ActionQueue.IsIdle);
    }

    [Fact]
    public void Selling_to_a_merchant_exchanges_only_the_requested_stock_and_saves_the_coins()
    {
        var application = CreateApplication();
        var miner = application.Parties.Get("miner");
        miner.Position = Town;
        miner.Leader!.Inventory.AddItem(new Item("Iron", 1, 3, 5, Kind: MaterialKind.Ore));
        miner.Leader!.Inventory.AddItem(new Item("Oak", 1, 4, 2, Kind: MaterialKind.Wood));

        Assert.True(application.SellItem("miner", application.Parties.Get("miner").Leader!, "Iron", 1, 3));
        Assert.False(application.SellItem("miner", application.Parties.Get("miner").Leader!, "Iron", 1, 3));
        Assert.False(application.SellItem("miner", application.Parties.Get("miner").Leader!, "Oak", 1, 0));
        Assert.Equal(2, miner.Leader!.Inventory.GetQuantity("Iron", 1));
        Assert.Equal(2, miner.Leader!.Inventory.GetQuantity("Oak", 1));
        Assert.Equal(3, miner.Coins);
        Assert.Equal(0, application.Parties.Get("woodcutter").Coins);

        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster);
        Assert.Equal(3, restored.Parties.Get("miner").Coins);
    }

    [Fact]
    public void Merchants_buy_only_their_marked_kinds_and_churches_serve_any_place_while_a_safe_place_alone_offers_neither()
    {
        var original = CreateApplication();
        var world = new WorldState(original.World.Tiles.Select(tile =>
            tile.Position == Mine ? tile with
            {
                Place = new PlaceDefinition("cave", "Cave", Mine,
                    Merchants: [new MerchantDefinition("hermit", "Hermit", BuysOre: true)], Churches: [new ChurchDefinition("shrine", "Shrine")])
            }
            : tile.Position == Town ? tile with { Place = new PlaceDefinition("camp", "Camp", Town, IsSafe: true) }
            : tile));
        var miner = original.Parties.Get("miner");
        var application = new GameApplication(world, [miner], original.Config, TestObjectMother.CreateMonster);
        miner.Leader!.Inventory.AddItem(new Item("Iron", 1, 3, 2, Kind: MaterialKind.Ore));
        miner.Leader!.Inventory.AddItem(new Item("Oak", 1, 4, 1, Kind: MaterialKind.Wood));

        Assert.False(application.SellItem("miner", application.Parties.Get("miner").Leader!, "Oak", 1, 1));
        Assert.True(application.SellItem("miner", application.Parties.Get("miner").Leader!, "Iron", 1, 1));
        miner.Position = Town;
        Assert.False(application.SellItem("miner", application.Parties.Get("miner").Leader!, "Iron", 1, 1));
        miner.Position = Mine;
        miner.Leader!.TakeDamage(miner.Leader.MaxLife);
        Assert.True(application.CanReviveHero("miner"));
        Assert.True(application.ReviveHero("miner"));
        Assert.Equal(1, miner.Coins);
    }

    [Fact]
    public void Selling_requires_a_living_hero_at_a_merchant_who_is_not_traveling()
    {
        var application = CreateApplication();
        var miner = application.Parties.Get("miner");
        miner.Leader!.Inventory.AddItem(new Item("Iron", 1, 3, 5, Kind: MaterialKind.Ore));
        Assert.False(application.SellItem("miner", application.Parties.Get("miner").Leader!, "Iron", 1, 1));

        miner.Position = Town;
        Assert.True(application.StartTravelActivity("miner", Forest));
        Assert.False(application.SellItem("miner", application.Parties.Get("miner").Leader!, "Iron", 1, 1));
        application.StopActivity("miner");
        miner.Leader!.TakeDamage(miner.Leader.MaxLife);
        Assert.False(application.SellItem("miner", application.Parties.Get("miner").Leader!, "Iron", 1, 1));
        Assert.Equal(5, miner.Leader!.Inventory.GetQuantity("Iron", 1));
        Assert.Equal(0, miner.Coins);
    }

    [Fact]
    public void Recorded_town_mine_sale_program_resumes_terrain_travel_and_sells_only_the_chosen_item()
    {
        var application = CreateApplication();
        var party = application.Parties.Get("miner");
        party.Position = Town;
        party.Leader!.Inventory.AddItem(new Item("Oak", 1, 4, 1, Kind: MaterialKind.Wood));
        application.StartRecordingMacro("miner");
        application.RecordMoveAction("miner", Mine, useTerrainTiming: true);
        application.RecordLocalGatherAction("miner", MacroActionKind.Mine, Iron, RepeatPolicy.Count(10));
        application.RecordMoveAction("miner", Town, useTerrainTiming: true);
        application.RecordSellAction("miner", Iron);
        var macro = application.SaveRecordingMacro("miner", "Sell iron");
        application.AddMacroToProgram("miner", macro.Id, RepeatPolicy.Once);
        application.PlayProgram("miner");
        application.Update(0.5f);
        Assert.NotNull(party.ActionQueue.Current!.Request.TravelStepTimes);

        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            new SequenceRandomSource(Enumerable.Repeat(1, 10).ToArray()));
        for (var cycle = 0; cycle < 30; cycle++)
        {
            restored.Update(1);
        }

        var miner = restored.Parties.Get("miner");
        Assert.Equal(ProgramRunnerState.Idle, miner.Automation.Runner.State);
        Assert.Equal(Town, miner.Position);
        Assert.Equal(10, miner.Coins);
        Assert.Equal(0, miner.Leader!.Inventory.GetQuantity("Iron", 1));
        Assert.Equal(1, miner.Leader!.Inventory.GetQuantity("Oak", 1));
        Assert.Equal(0, restored.Parties.Get("woodcutter").Coins);
        var history = restored.ActivityHistory.Entries.ToArray();
        Assert.Equal(ActivityEventKind.ProgramStarted, history[0].Kind);
        Assert.Equal(ActivityEventKind.ProgramEnded, history[^1].Kind);
        Assert.Contains(history, entry => entry.Kind == ActivityEventKind.ItemSold && entry.Quantity == 10 && entry.Coins == 10);
        Assert.Equal(10, history.Where(entry => entry.Kind == ActivityEventKind.ItemGathered).Sum(entry => entry.Quantity));
    }

    [Fact]
    public void Automated_sale_reports_an_error_away_from_a_merchant()
    {
        var application = CreateApplication();
        var miner = application.Parties.Get("miner");
        miner.Leader!.Inventory.AddItem(new Item("Iron", 1, 3, 2, Kind: MaterialKind.Ore));
        application.StartRecordingMacro("miner");
        application.RecordSellAction("miner", Iron);
        var macro = application.SaveRecordingMacro("miner", "Sale");
        application.AddMacroToProgram("miner", macro.Id, RepeatPolicy.Once);
        application.PlayProgram("miner");

        application.Update(1);

        Assert.Equal(ProgramRunnerState.Error, miner.Automation.Runner.State);
        Assert.Equal(0, miner.Coins);
        Assert.Equal(2, miner.Leader!.Inventory.GetQuantity("Iron", 1));
    }

    [Fact]
    public void Recording_captures_executed_travel_collection_and_sale_and_resumes_with_the_save()
    {
        var application = CreateApplication();
        var miner = application.Parties.Get("miner");
        miner.Position = Town;
        application.StartRecordingMacro("miner");

        Assert.True(application.StartTravelActivity("miner", Mine));
        application.Update(1);
        Assert.Empty(miner.Automation.Recording!.Actions);
        application.Update(3);
        Assert.Equal(Mine, miner.Position);
        Assert.Single(miner.Automation.Recording.Actions);
        Assert.True(application.StartGatheringActivity("miner", PartyActionType.Mine, Iron));
        application.Update(2.25f);
        Assert.Equal(2, miner.Leader!.Inventory.GetQuantity(Iron.Name, Iron.Level));

        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            new SequenceRandomSource(1, 1));
        restored.Update(1.75f);
        Assert.True(restored.StartTravelActivity("miner", Town));
        restored.Update(4);
        Assert.False(restored.SellItem("miner", restored.Parties.Get("miner").Leader!, Oak.Name, Oak.Level, 1));
        Assert.True(restored.SellItem("miner", restored.Parties.Get("miner").Leader!, Iron.Name, Iron.Level, 4));

        miner = restored.Parties.Get("miner");
        Assert.Equal(4, miner.Coins);
        Assert.Equal(0, miner.Leader!.Inventory.GetQuantity(Iron.Name, Iron.Level));
        var macro = restored.SaveRecordingMacro("miner", "Mining and selling");
        Assert.Collection(macro.Actions,
            action => Assert.Equal(Mine, Assert.IsType<MoveToMacroAction>(action).Destination),
            action => Assert.Equal(RepeatPolicy.Count(4), Assert.IsType<GatherMacroAction>(action).Repeat),
            action => Assert.Equal(Town, Assert.IsType<MoveToMacroAction>(action).Destination),
            action => Assert.Equal(Iron.Name, Assert.IsType<SellMacroAction>(action).ItemName));
    }

    [Fact]
    public void A_macro_sells_what_it_can_and_skips_locked_stacks()
    {
        var application = CreateApplication();
        var party = application.Parties.Get("miner");
        party.Position = Town;
        party.AddMember(TestObjectMother.CreateCreature("carrier"));
        var (keeper, seller) = (party.Members[0], party.Members[1]);
        foreach (var hero in party.Members)
        {
            hero.Inventory.AddItem(new Item(Iron.Name, Iron.Level, Iron.Weight, 2, Kind: MaterialKind.Ore));
        }

        application.SetItemLocked(keeper, Iron.Name, Iron.Level, true);
        party.Automation.AddMacro(new PartyMacro("sell", "Sell", [new SellMacroAction("sell-iron", Iron.Name, Iron.Level)]));
        party.Automation.Program.AddStep("sell", RepeatPolicy.Once);
        party.Automation.Runner.Play();

        application.Update(0.1f);

        Assert.NotEqual(ProgramRunnerState.Error, party.Automation.Runner.State);
        Assert.Equal(2, keeper.Inventory.GetQuantity(Iron.Name, Iron.Level));
        Assert.Equal(0, seller.Inventory.GetQuantity(Iron.Name, Iron.Level));
    }

    [Fact]
    public void Canceling_travel_does_not_record_an_arrival()
    {
        var application = CreateApplication();
        var miner = application.Parties.Get("miner");
        miner.Position = Town;
        application.StartRecordingMacro("miner");
        Assert.True(application.StartTravelActivity("miner", Mine));
        application.Update(1.25f);
        application.StopActivity("miner");
        application.Update(4);

        Assert.Equal(Town, miner.Position);
        Assert.Empty(miner.Automation.Recording!.Actions);
        Assert.Collection(application.ActivityHistory.Entries,
            entry => Assert.Equal(ActivityEventKind.TravelStarted, entry.Kind),
            entry => Assert.Equal(ActivityEventKind.TravelReturning, entry.Kind),
            entry => Assert.Equal(ActivityEventKind.TravelReturned, entry.Kind));
    }

    [Fact]
    public void Activity_history_records_actual_results_for_each_hero_in_order()
    {
        var application = CreateApplication();
        Assert.True(application.StartGatheringActivity("miner", PartyActionType.Mine, Iron));
        Assert.True(application.StartGatheringActivity("woodcutter", PartyActionType.CutWood, Oak));
        Assert.False(application.SellItem("miner", application.Parties.Get("miner").Leader!, Iron.Name, Iron.Level, 1));
        application.Update(0);
        application.Update(2);

        var history = application.ActivityHistory.Entries.Where(entry => !IsStatIncrease(entry)).ToArray();
        Assert.Equal(new[] { "miner", "woodcutter", "miner", "woodcutter" }, history.Select(entry => entry.PartyId));
        Assert.Equal(new double[] { 0, 0, 2, 2 }, history.Select(entry => entry.PlayTimeSeconds));
        Assert.Equal(ActivityEventKind.ItemGathered, history[2].Kind);
        Assert.Equal(2, history[2].Quantity);
        Assert.Equal(Iron.Name, history[2].Subject);
        Assert.Equal(Mine, history[2].Position);
    }

    [Fact]
    public void Activity_history_does_not_report_a_departure_for_a_trip_canceled_before_it_begins()
    {
        var application = CreateApplication();
        Assert.True(application.StartTravelActivity("miner", Town));
        application.StopActivity("miner");
        application.Update(1);

        Assert.Equal(ActivityEventKind.TravelCanceled, Assert.Single(application.ActivityHistory.Entries).Kind);
    }

    [Fact]
    public void Activity_history_groups_each_heros_collection_within_the_same_time_window()
    {
        var application = CreateApplication(miningActionTime: 10, woodcuttingActionTime: 10);
        Assert.True(application.StartGatheringActivity("miner", PartyActionType.Mine, Iron));
        Assert.True(application.StartGatheringActivity("woodcutter", PartyActionType.CutWood, Oak));
        application.Update(0);
        application.Update(10);
        application.Update(10);

        var history = application.ActivityHistory.Entries.Where(entry => entry.Kind == ActivityEventKind.ItemGathered).ToArray();
        Assert.Equal(new[] { "miner", "woodcutter" }, history.Select(entry => entry.PartyId));
        Assert.All(history, entry => Assert.Equal(2, entry.Quantity));
        Assert.All(history, entry => Assert.Equal(20f, entry.PlayTimeSeconds));

        application.Update(10);

        history = application.ActivityHistory.Entries.Where(entry => entry.Kind == ActivityEventKind.ItemGathered).ToArray();
        Assert.Equal(new[] { 2, 2, 1, 1 }, history.Select(entry => entry.Quantity));
    }

    [Fact]
    public void Activity_history_keeps_its_latest_entries_after_saving()
    {
        var application = CreateApplication();
        var miner = application.Parties.Get("miner");
        miner.Position = Town;
        var sales = ActivityHistory.Capacity + 5;
        miner.Leader!.Inventory.AddItem(new Item(Iron.Name, Iron.Level, Iron.Weight, sales, Kind: Iron.Kind));
        for (var sale = 0; sale < sales; sale++)
        {
            application.Update(1);
            Assert.True(application.SellItem(miner.Id, application.Parties.Get(miner.Id).Leader!, Iron.Name, Iron.Level, 1));
        }

        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster);
        var history = restored.ActivityHistory.Entries.ToArray();
        Assert.Equal(ActivityHistory.Capacity, history.Length);
        Assert.Equal(6f, history[0].PlayTimeSeconds);
        Assert.Equal((float)sales, history[^1].PlayTimeSeconds);
        Assert.Equal(application.ActivityHistory.Entries.ToArray(), history);
        var oldSave = SaveRestorer.Restore(save with { ActivityHistory = null }, application.World, application.Config, TestObjectMother.CreateMonster);
        Assert.Empty(oldSave.ActivityHistory.Entries);
    }

    [Theory]
    [InlineData(0.25f, 0)]
    [InlineData(1f, 1)]
    [InlineData(1.25f, 1)]
    [InlineData(2.75f, 2)]
    public void Canceling_a_saved_journey_retraces_only_the_distance_already_traveled(float elapsed, int tilesReached)
    {
        var application = CreateApplication();
        var miner = application.Parties.Get("miner");
        miner.Position = Town;
        Assert.True(application.StartTravelActivity(miner.Id, Mine));
        application.Update(elapsed);
        Assert.Equal(tilesReached, miner.ActionQueue.Current!.ExecutedCount);
        var outbound = new OutboundTravelProgress(miner.ActionQueue.Current.Request.TravelDuration, elapsed);

        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster);
        var returning = restored.Parties.Get(miner.Id);
        restored.StopActivity(miner.Id);
        Assert.Equal(outbound, returning.ActionQueue.CurrentOrNextRequest!.OutboundProgress);
        restored.Update(elapsed - 0.125f);
        Assert.False(returning.ActionQueue.IsIdle);
        Assert.False(restored.StartTravelActivity(miner.Id, Mine));

        var returnSave = restored.CreateSaveData(DateTimeOffset.UnixEpoch);
        restored = SaveRestorer.Restore(returnSave, application.World, application.Config, TestObjectMother.CreateMonster);
        Assert.Equal(outbound, restored.Parties.Get(miner.Id).ActionQueue.CurrentOrNextRequest!.OutboundProgress);
        restored.StopActivity(miner.Id);
        restored.Update(0.125f);
        returning = restored.Parties.Get(miner.Id);
        Assert.Equal(Town, returning.Position);
        Assert.True(returning.ActionQueue.IsIdle);
    }

    [Fact]
    public void Playing_a_program_cannot_replace_an_outbound_or_return_journey()
    {
        var application = CreateApplication();
        var miner = application.Parties.Get("miner");
        miner.Position = Town;
        application.StartRecordingMacro(miner.Id);
        application.RecordMoveAction(miner.Id, Forest, useTerrainTiming: true);
        var macro = application.SaveRecordingMacro(miner.Id, "Forest");
        application.AddMacroToProgram(miner.Id, macro.Id, RepeatPolicy.Once);

        Assert.True(application.StartTravelActivity(miner.Id, Mine));
        application.Update(1.25f);
        application.PlayProgram(miner.Id, replaceManualAction: true);
        Assert.Equal(ProgramRunnerState.Idle, miner.Automation.Runner.State);

        application.StopActivity(miner.Id);
        application.PlayProgram(miner.Id, replaceManualAction: true);
        Assert.Equal(ProgramRunnerState.Idle, miner.Automation.Runner.State);
        application.Update(1.25f);
        Assert.Equal(Town, miner.Position);

        application.PlayProgram(miner.Id, replaceManualAction: true);
        Assert.Equal(ProgramRunnerState.Running, miner.Automation.Runner.State);
    }

    [Fact]
    public void A_canceled_draft_does_not_capture_old_collection_into_a_new_recording_after_loading()
    {
        var application = CreateApplication();
        application.StartRecordingMacro("miner");
        application.StartGatheringActivity("miner", PartyActionType.Mine, Iron);
        application.Update(0.5f);
        application.CancelRecordingMacro("miner");
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            new SequenceRandomSource(1));

        restored.StartRecordingMacro("miner");
        restored.Update(0.5f);

        var miner = restored.Parties.Get("miner");
        Assert.Equal(1, miner.Leader!.Inventory.GetQuantity(Iron.Name, Iron.Level));
        Assert.Empty(miner.Automation.Recording!.Actions);
    }

    [Fact]
    public void Journey_uses_distance_and_terrain_speed_and_resumes_after_loading()
    {
        var application = CreateApplication();
        application.Parties.Get("miner").Position = Town;
        var route = application.PlanTravelActivity("miner", Forest);
        Assert.NotNull(route);
        Assert.Equal(new[] { Plain, Forest }, route.Path);
        Assert.Equal(new[] { 1f, 1.5f }, route.TravelStepTimes);
        Assert.True(application.StartTravelActivity("miner", Forest));
        application.Update(1.25f);

        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster);
        var miner = restored.Parties.Get("miner");
        Assert.Equal(Plain, miner.Position);
        Assert.Equal(0.25f, miner.ActionQueue.Current!.CurrentTime, 5);
        restored.Update(1);
        Assert.Equal(Plain, miner.Position);
        Assert.False(restored.StartGatheringActivity("miner", PartyActionType.CutWood, Oak));
        restored.Update(0.25f);
        Assert.Equal(Forest, miner.Position);
        Assert.True(restored.StartGatheringActivity("miner", PartyActionType.CutWood, Oak));
    }

    [Fact]
    public void Faster_base_movement_halves_the_same_route_duration()
    {
        var application = CreateApplication(movementSpeed: 2);
        application.Parties.Get("miner").Position = Town;

        var route = application.PlanTravelActivity("miner", Forest);

        Assert.NotNull(route);
        Assert.Equal(new[] { 0.5f, 0.75f }, route.TravelStepTimes);
    }

    [Theory]
    [InlineData(10, 10f)]
    [InlineData(100, 1f)]
    [InlineData(110, 100f / 110f)]
    public void Travel_applies_terrain_speed_including_percentages_above_one_hundred(float speed, float expectedSeconds)
    {
        var original = TestObjectMother.CreateWorld(new SequenceRandomSource());
        var world = new WorldState(original.Tiles.Select(tile => tile with { Terrain = tile.Terrain with { MoveSpeed = speed } }));
        var party = new GameParty("traveler", Mine);
        party.AddMember(TestObjectMother.CreateCreature("Traveler"));
        var app = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster);

        var route = app.PlanTravelActivity(party.Id, Forest);

        Assert.NotNull(route);
        Assert.Equal(expectedSeconds, Assert.Single(route.TravelStepTimes!), 4);
    }

    [Fact]
    public void Reusing_a_route_recalculates_its_steps_from_the_heros_new_position()
    {
        var application = CreateApplication();
        var miner = application.Parties.Get("miner");
        miner.Position = Town;
        var route = application.PlanTravelActivity("miner", Mine);
        Assert.NotNull(route);
        Assert.Equal(3, route.TravelStepTimes!.Count);
        miner.Position = Plain;

        Assert.True(application.EnqueueAction("miner", route));

        var queued = Assert.Single(miner.ActionQueue.PendingRequests);
        Assert.Equal(new[] { Forest, Mine }, queued.Path);
        Assert.Equal(new[] { 1.5f, 1.5f }, queued.TravelStepTimes);
        SaveValidation.Validate(application.CreateSaveData(DateTimeOffset.UnixEpoch));
    }

    [Fact]
    public void Restore_rejects_a_zero_duration_for_a_saved_gathering_cycle()
    {
        var application = CreateApplication();
        application.StartGatheringActivity("miner", PartyActionType.Mine, Iron);
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var invalidConfig = application.Config with { Collection = application.Config.Collection with { MiningActionTime = 0 } };

        Assert.Throws<InvalidOperationException>(() =>
            SaveRestorer.Restore(save, application.World, invalidConfig, TestObjectMother.CreateMonster));
    }

    [Theory]
    [InlineData(0.02f, 50)]
    [InlineData(0.25f, 4)]
    public void A_second_of_direct_gathering_completes_ten_cycles(float frameSeconds, int frames)
    {
        var application = CreateApplication(miningActionTime: 0.1f);
        application.StartGatheringActivity("miner", PartyActionType.Mine, Iron);
        for (var frame = 0; frame < frames; frame++)
        {
            application.Update(frameSeconds);
        }

        Assert.Equal(10, application.Parties.Get("miner").Leader!.Inventory.GetQuantity("Iron", 1));
    }

    private static GameApplication CreateApplication(
        float miningActionTime = 1, float woodcuttingActionTime = 1, float movementSpeed = 1)
    {
        var parties = new[] { ("miner", Mine), ("woodcutter", Forest), ("fighter", Plain) }.Select(entry =>
        {
            var party = new GameParty(entry.Item1, entry.Item2);
            party.AddMember(TestObjectMother.CreateCreature(entry.Item1));
            return party;
        });
        var config = TestObjectMother.CreateGameConfig();
        return new GameApplication(
            TestObjectMother.CreateWorld(new SequenceRandomSource(1),
                minePositions: [Mine], forestPositions: [Forest], forestMoveSpeed: 50),
            parties,
            config with
            {
                Collection = config.Collection with { MiningActionTime = miningActionTime, WoodcuttingActionTime = woodcuttingActionTime },
                Travel = config.Travel with { MovementSpeed = movementSpeed }
            },
            (template, _) => TestObjectMother.CreateCreature(template.CreatureName, new LifeConfig(28, 0)),
            new SequenceRandomSource(Enumerable.Repeat(1, 24).ToArray()));
    }

    private static bool IsStatIncrease(ActivityHistoryEntry entry) =>
        entry.Kind is ActivityEventKind.SkillIncreased or ActivityEventKind.AttributeIncreased;
}
