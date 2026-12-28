using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

/// <summary>The same action has the same result whether a plan or a macro runs it (Ramiro, 2026-12-28).</summary>
public sealed class PlanAndMacroTests
{
    private static readonly TilePosition Mine = new(0, 0);
    private static readonly TilePosition Away = new(1, 0);
    private static readonly MaterialItem Iron = new("Iron", 1, 1, Kind: MaterialKind.Ore);

    public static TheoryData<string, PartyPlanStep, MacroAction, int, bool, bool> Actions => new()
    {
        { "travel", new(PartyPlanAction.Travel, Destination: Away), new MoveToMacroAction("a", Away), 0, false, true },
        { "mine", new(PartyPlanAction.Gather, Gathering: PartyActionType.Mine, Amount: 1), MineOnce(), 0, false, true },
        { "mine with a full backpack", new(PartyPlanAction.Gather, Gathering: PartyActionType.Mine, Amount: 1), MineOnce(), 1000, false, false },
        { "sell", SellInPlan(), SellInMacro(), 3, false, true },
        { "sell less than planned", SellInPlan(), SellInMacro(), 2, false, true },
        { "sell nothing", SellInPlan(), SellInMacro(), 0, false, true },
        { "sell a locked stack", SellInPlan(), SellInMacro(), 3, true, true }
    };

    [Theory]
    [MemberData(nameof(Actions))]
    public void An_action_ends_the_same_way_in_a_plan_and_in_a_macro(string name, PartyPlanStep step, MacroAction action, int iron, bool locked, bool succeeds)
    {
        var plan = Run(iron, locked, (application, party) =>
        {
            application.BeginPlan(party.Id);
            Assert.True(application.AddPlanStep(party.Id, step with { TargetId = party.Leader!.Id }));
            Assert.True(application.ExecutePlan(party.Id));
        });
        var macro = Run(iron, locked, (_, party) =>
        {
            party.Automation.AddMacro(new PartyMacro("macro", name, [action]));
            party.Automation.Program.AddStep("macro", RepeatPolicy.Once);
            party.Automation.Runner.Play();
        });

        Assert.Equal(succeeds ? PartyPlanStatus.Completed : PartyPlanStatus.Stopped, plan.Plan!.Status);
        Assert.Equal(succeeds ? ProgramRunnerState.Idle : ProgramRunnerState.Error, macro.Automation.Runner.State);
        Assert.Equal(macro.Automation.Runner.ErrorMessage is { } reason ? $"Step 1: {reason}" : null, plan.Plan.Message);
        Assert.Equal(plan.Position, macro.Position);
        Assert.Equal(plan.Coins, macro.Coins);
        Assert.Equal(IronOf(plan), IronOf(macro));
    }

    private static GatherMacroAction MineOnce() => new("a", MacroActionKind.Mine, null, null, null, RepeatPolicy.Once);

    private static PartyPlanStep SellInPlan() => new(PartyPlanAction.Sell, Amount: 3, SubjectId: Iron.Name, ItemLevel: Iron.Level);

    private static SellMacroAction SellInMacro() => new("a", Iron.Name, Iron.Level);

    private static int IronOf(GameParty party) => party.Leader!.Inventory.GetQuantity(Iron.Name, Iron.Level);

    private static GameParty Run(int iron, bool locked, Action<GameApplication, GameParty> begin)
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
        var application = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster, random);
        begin(application, party);
        for (var second = 0; second < 5; second++)
        {
            application.Update(1);
        }

        return party;
    }
}
