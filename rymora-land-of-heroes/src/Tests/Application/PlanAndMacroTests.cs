using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

/// <summary>
/// The same action has the same result whether a plan or a macro runs it, and one that doesn't work out is passed over
/// (Ramiro, 2026-12-28).
/// </summary>
public sealed class PlanAndMacroTests
{
    private static readonly TilePosition Mine = new(0, 0);
    private static readonly TilePosition Away = new(1, 0);
    private static readonly MaterialItem Iron = new("Iron", 1, 1, Kind: MaterialKind.Ore);
    private static readonly PartyPlanStep MineOnce = new(PartyPlanAction.Gather, Gathering: PartyActionType.Mine, Amount: 1);
    private const int FullBackpack = 60;
    private static readonly PartyPlanStep TravelAway = new(PartyPlanAction.Travel, Destination: Away);

    /// <summary>The step, how much iron the hero carries, whether it is locked, whether the step works out and the iron left.</summary>
    public static TheoryData<string, PartyPlanStep, int, bool, bool, int> Steps => new()
    {
        { "mine", MineOnce, 0, false, true, 1 },
        { "mine with a full backpack", MineOnce, FullBackpack, false, false, FullBackpack },
        { "sell units", Sell(SaleMode.Units, 3), 5, false, true, 2 },
        { "sell more units than there are", Sell(SaleMode.Units, 3), 2, false, true, 0 },
        { "sell all", Sell(SaleMode.All), 5, false, true, 0 },
        { "sell until keeping", Sell(SaleMode.KeepUnits, 2), 5, false, true, 2 },
        { "sell with less than what to keep", Sell(SaleMode.KeepUnits, 5), 3, false, false, 3 },
        { "sell nothing", Sell(SaleMode.All), 0, false, false, 0 },
        { "sell a locked stack", Sell(SaleMode.All), 3, true, false, 3 },
        { "rest", new(PartyPlanAction.Rest, Amount: 2), 0, false, true, 0 },
        { "loot with nothing on the ground", new(PartyPlanAction.Loot), 0, false, false, 0 },
        { "use an item nobody carries", new(PartyPlanAction.UseItem, SubjectId: "potion", ItemLevel: 1), 0, false, false, 0 },
        { "empty the backpack", new(PartyPlanAction.EmptyBackpack, Discards: [new BackpackCondition(BackpackConditionKind.UnitsAbove, 1)]), 4, false, true, 1 },
    };

    [Theory]
    [MemberData(nameof(Steps))]
    public void A_step_ends_the_same_way_in_a_plan_and_in_a_macro_and_the_next_one_runs(
        string name, PartyPlanStep step, int iron, bool locked, bool worksOut, int ironLeft)
    {
        var plan = RunPlan(iron, locked, step, TravelAway);
        var macro = RunMacro(name, iron, locked, new MacroAction("a", step, step.RunsForTime ? RepeatPolicy.Duration(step.Amount) : null),
            new MacroAction("b", TravelAway));

        Assert.Equal(PartyPlanStatus.Completed, plan.Plan!.Status);
        Assert.Equal(ProgramRunnerState.Idle, macro.Automation.Runner.State);
        Assert.Equal(worksOut, !plan.Plan.WasSkipped(0));
        Assert.Equal(macro.Automation.Runner.SkipReason is { } reason ? $"Step 1 skipped: {reason}" : null, plan.Plan.Message);
        Assert.Equal((Away, Away), (plan.Position, macro.Position));
        Assert.Equal(plan.Coins, macro.Coins);
        Assert.Equal((ironLeft, ironLeft), (IronOf(plan), IronOf(macro)));
    }

    [Fact]
    public void Gathering_with_no_limit_goes_on_until_the_backpack_is_full_and_then_the_next_step_runs()
    {
        var mineForever = MineOnce with { Amount = 0 };

        var plan = RunPlan(iron: 58, locked: false, mineForever, TravelAway);
        var macro = RunMacro("mine", iron: 58, locked: false, new MacroAction("a", mineForever, RepeatPolicy.Forever), new MacroAction("b", TravelAway));

        Assert.Equal((Away, Away), (plan.Position, macro.Position));
        Assert.Equal((FullBackpack, FullBackpack), (IronOf(plan), IronOf(macro)));
    }

    [Fact]
    public void A_program_that_can_do_nothing_still_ends_when_its_time_is_over()
    {
        var (application, party) = CreateParty(iron: 0, locked: false);
        party.Automation.AddMacro(new PartyMacro("macro", "Sell", [new MacroAction("a", Sell(SaleMode.All) with { TargetId = party.Leader!.Id })]));
        party.Automation.Program.AddStep("macro", RepeatPolicy.Duration(3));
        party.Automation.Runner.Play();

        Advance(application, seconds: 5);

        Assert.Equal(ProgramRunnerState.Idle, party.Automation.Runner.State);
    }

    [Fact]
    public void Pausing_a_rest_ends_it_at_once_and_resuming_rests_only_the_time_left()
    {
        var (application, party) = CreateParty(iron: 0, locked: false);
        party.Automation.AddMacro(new PartyMacro("macro", "Rest", [new MacroAction("a", new(PartyPlanAction.Rest), RepeatPolicy.Duration(10))]));
        party.Automation.Program.AddStep("macro", RepeatPolicy.Once);
        party.Automation.Runner.Play();
        Advance(application, seconds: 4);

        application.PauseProgram(party.Id);
        Advance(application, seconds: 1);

        Assert.Equal(ProgramRunnerState.Paused, party.Automation.Runner.State);

        application.PlayProgram(party.Id);
        application.Update(1);

        Assert.Equal(6, party.ActionQueue.Current!.Request.EndTime);
    }

    [Fact]
    public void What_the_player_does_while_recording_becomes_the_same_steps()
    {
        var (application, party) = CreateParty(iron: 5, locked: false);
        var sale = Sell(SaleMode.KeepUnits, 2) with { TargetId = party.Leader!.Id };
        application.StartRecordingMacro(party.Id);

        Assert.True(application.SellItem(party.Id, sale));
        Assert.True(application.StartRestingActivity(party.Id));
        Advance(application, seconds: 3);
        application.StopActivity(party.Id);

        Assert.Equal(
            [new(PartyPlanAction.Travel, Destination: Mine), sale, new(PartyPlanAction.Rest)],
            party.Automation.Recording!.Actions.Select(action => action.Step));
        Assert.Equal(RepeatPolicy.Duration(3), party.Automation.Recording.Actions[^1].Repeat);
    }

    [Fact]
    public void Macros_of_former_saves_become_the_same_steps()
    {
        var (application, party) = CreateParty(iron: 0, locked: false);
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var macro = new PartyMacroSaveData("macro", "Old", [
            new MacroActionSaveData("a", null, Kind: "MoveTo", Destination: new TilePositionSaveData(1, 0), Cautious: true),
            new MacroActionSaveData("b", new RepeatPolicySaveData("Count", 4, null), Kind: "Mine", HeroId: "hero"),
            new MacroActionSaveData("c", null, Kind: "Sell", ItemName: Iron.Name, ItemLevel: Iron.Level),
            new MacroActionSaveData("d", null, Kind: "UseItem", ItemName: "Potion", ItemLevel: 2, ItemId: "potion", HeroId: "hero")
        ]);
        save = save with
        {
            Parties = [save.Parties.Single() with { Automation = AutomationSaveData.Empty with { Macros = [macro] } }]
        };

        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster)
            .Parties.Get(party.Id).Automation.GetMacro("macro").Actions;

        Assert.Equal(
            [
                TravelAway with { Cautious = true },
                MineOnce with { HeroId = "hero" },
                Sell(SaleMode.All),
                new(PartyPlanAction.UseItem, SubjectId: "potion", ItemLevel: 2, HeroId: "hero")
            ],
            restored.Select(action => action.Step));
        Assert.Equal(RepeatPolicy.Count(4), restored[1].Repeat);
    }

    private static PartyPlanStep Sell(SaleMode mode, int amount = 0) =>
        new(PartyPlanAction.Sell, Amount: amount, SubjectId: Iron.Name, ItemLevel: Iron.Level, Sale: mode);

    private static int IronOf(GameParty party) => party.Leader!.Inventory.GetQuantity(Iron.Name, Iron.Level);

    private static GameParty RunPlan(int iron, bool locked, params PartyPlanStep[] steps)
    {
        var (application, party) = CreateParty(iron, locked);
        application.BeginPlan(party.Id);
        foreach (var step in steps)
        {
            Assert.True(application.AddPlanStep(party.Id, step));
        }

        Assert.True(application.ExecutePlan(party.Id));
        Advance(application, seconds: 20);
        return party;
    }

    private static GameParty RunMacro(string name, int iron, bool locked, params MacroAction[] actions)
    {
        var (application, party) = CreateParty(iron, locked);
        party.Automation.AddMacro(new PartyMacro("macro", name, actions));
        party.Automation.Program.AddStep("macro", RepeatPolicy.Once);
        party.Automation.Runner.Play();
        Advance(application, seconds: 20);
        return party;
    }

    private static void Advance(GameApplication application, int seconds)
    {
        for (var second = 0; second < seconds; second++)
        {
            application.Update(1);
        }
    }

    private static (GameApplication Application, GameParty Party) CreateParty(int iron, bool locked)
    {
        var random = new FixedRandomSource(100);
        var source = TestObjectMother.CreateWorld(random, minePositions: [Mine]);
        var place = new PlaceDefinition("camp", "Camp", Mine, IsSafe: true, IsStart: true,
            Merchants: [new MerchantDefinition("merchant", "Merchant", BuysOre: true)]);
        var world = new WorldState(source.Tiles.Select(tile => tile.Position == Mine ? tile with { Place = place } : tile), random,
            hazardMaterials: new Dictionary<PartyActionType, HazardMaterials>
            {
                [PartyActionType.Mine] = HazardMaterials.Everywhere([Iron], GatheringChances.Default)
            });
        var party = new GameParty("party", Mine);
        var hero = TestObjectMother.CreateCreature("Hero");
        if (iron > 0)
        {
            hero.Inventory.AddItem(new Item(Iron.Name, Iron.Level, Iron.Weight, iron, Kind: Iron.Kind));
            hero.Inventory.SetLocked(Iron.Name, Iron.Level, locked);
        }

        party.AddMember(hero);
        return (new GameApplication(world, [party], TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster, random), party);
    }
}
