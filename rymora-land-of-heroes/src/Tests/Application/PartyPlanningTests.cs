using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.Training;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class PartyPlanningTests
{
    private static readonly TilePosition Origin = new(0, 0);
    private static readonly TilePosition City = new(1, 0);
    private const string Master = "city-master";
    private const string Lesson = "city-lesson";
    private const string Tavern = "city-tavern";

    [Fact]
    public void Draft_projects_the_city_and_leaves_position_coins_and_knowledge_untouched()
    {
        var (app, party) = CreateGame();
        Assert.True(app.BeginPlan(party.Id));
        Assert.False(app.AddPlanStep(party.Id, new(PartyPlanAction.Train, TargetId: Master, SubjectId: Lesson, HeroId: party.Leader!.Id)));
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Travel, Destination: City)));
        Assert.Equal(City, app.GetActivityPosition(party.Id));
        Assert.Null(app.PreviewTravelActivity(party.Id, City));
        Assert.NotNull(app.PreviewTravelActivity(party.Id, Origin));
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Train, TargetId: Master, SubjectId: Lesson, HeroId: party.Leader!.Id)));
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Gossip, TargetId: Tavern)));

        app.Update(10);

        Assert.Equal(Origin, party.Position);
        Assert.Equal(100, party.Coins);
        Assert.False(party.Leader!.Knowledge.KnowsCondition(CombatRuleCondition.Always));
        Assert.True(party.ActionQueue.IsIdle);
        Assert.Empty(app.ActivityHistory.Entries);

        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Travel, Destination: Origin)));
        Assert.Equal(Origin, app.GetActivityPosition(party.Id));
        app.UndoPlanStep(party.Id);
        Assert.Equal(City, app.GetActivityPosition(party.Id));
        app.DiscardPlan(party.Id);
        Assert.Equal(Origin, app.GetActivityPosition(party.Id));
        Assert.True(party.ActionQueue.IsIdle);
    }

    [Fact]
    public void Saved_plan_resumes_the_active_step_and_runs_the_rest_in_order()
    {
        var (app, party) = CreateGame();
        app.BeginPlan(party.Id);
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Travel, Destination: City)));
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Gather, Gathering: PartyActionType.Mine, Amount: 2)));
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Train, TargetId: Master, SubjectId: Lesson, HeroId: party.Leader!.Id)));
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Rest, Amount: 2)));
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Travel, Destination: Origin)));
        app = Reload(app);
        party = app.Parties.Get(party.Id);
        Assert.Equal(PartyPlanStatus.Draft, party.Plan!.Status);
        Assert.Equal(City, party.Plan.PositionBefore(1));
        Assert.Equal(Origin, app.GetActivityPosition(party.Id));
        Assert.True(app.ExecutePlan(party.Id));
        app.Update(app.PlanTravelActivity(party.Id, City)!.TravelDuration);
        Assert.Equal(City, party.Position);
        Assert.Equal(100, party.Coins);
        app.Update(1.5f);
        Assert.Equal(1, party.Leader!.Inventory.GetQuantity("Iron", 1));

        app = Reload(app);
        party = app.Parties.Get(party.Id);
        app.Update(0.5f);
        Assert.Equal(2, party.Leader!.Inventory.GetQuantity("Iron", 1));
        Assert.Equal(100, party.Coins);
        app.Update(0.5f);
        Assert.True(party.IsTraining);
        Assert.Equal(70, party.Coins);

        app = Reload(app);
        party = app.Parties.Get(party.Id);
        app.Update(1);
        Assert.False(party.IsTraining);
        Assert.Equal(70, party.Coins);
        app.Update(2);
        Assert.Equal(4, party.Plan!.CompletedSteps);
        app.Update(app.PlanTravelActivity(party.Id, Origin)!.TravelDuration);

        Assert.Equal(Origin, party.Position);
        Assert.Equal(PartyPlanStatus.Completed, party.Plan!.Status);
        Assert.True(party.ActionQueue.IsIdle);
        Assert.Equal(2, party.Leader!.Inventory.GetQuantity("Iron", 1));
    }

    [Fact]
    public void An_unavailable_step_is_skipped_and_the_plan_goes_on()
    {
        var (app, party) = CreateGame(coins: 0);
        app.BeginPlan(party.Id);
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Travel, Destination: City)));
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Train, TargetId: Master, SubjectId: Lesson, HeroId: party.Leader!.Id)));
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Travel, Destination: Origin)));
        Assert.True(app.ExecutePlan(party.Id));

        app.Update(10);
        app.Update(10);
        app.Update(10);

        Assert.Equal(Origin, party.Position);
        Assert.Equal(PartyPlanStatus.Completed, party.Plan!.Status);
        Assert.Equal([1], party.Plan.SkippedSteps);
        Assert.Contains("Step 2 skipped", party.Plan.Message);
        Assert.True(party.ActionQueue.IsIdle);
    }

    [Fact]
    public void Selling_a_locked_stack_is_skipped_and_the_plan_goes_on()
    {
        var (app, party) = CreateGame(rolls: [0, 100]);
        party.Position = City;
        var hero = party.Leader!;
        hero.Inventory.AddItem(new Item("Iron", 1, 1, 2, Kind: MaterialKind.Ore));
        app.BeginPlan(party.Id);
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Sell, Amount: 2, TargetId: hero.Id, SubjectId: "Iron", ItemLevel: 1)));
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Gossip, TargetId: Tavern)));
        app.SetItemLocked(hero, "Iron", 1, true);
        Assert.True(app.ExecutePlan(party.Id));

        app.Update(1);
        app.Update(20);

        Assert.Equal(PartyPlanStatus.Completed, party.Plan!.Status);
        Assert.Equal(2, hero.Inventory.GetQuantity("Iron", 1));
        Assert.Equal(100, party.Coins);
    }

    [Fact]
    public void Timed_exploration_finishes_before_the_next_local_action()
    {
        var (app, party) = CreateGame(safeCity: false, rolls: [0, 100]);
        party.Position = City;
        app.BeginPlan(party.Id);
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Explore, Amount: 2)));
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Gossip, TargetId: Tavern)));
        Assert.True(app.ExecutePlan(party.Id));

        app.Update(1.5f);
        Assert.Equal(PartyActionType.Explore, party.ActionQueue.Current!.Request.ActionType);
        Assert.Equal(0, party.Plan!.CompletedSteps);
        Assert.DoesNotContain(app.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.Gossip);

        app.Update(2);
        Assert.True(party.ActionQueue.IsIdle);
        Assert.Equal(1, party.Plan!.CompletedSteps);
        app.Update(0);
        Assert.Equal(PartyActionType.Gossip, party.ActionQueue.Current!.Request.ActionType);
        app.Update(20);

        Assert.Equal(PartyPlanStatus.Completed, party.Plan!.Status);
        Assert.Contains(app.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.Gossip && entry.Subject == "A rumor");
    }

    private static GameApplication Reload(GameApplication application)
    {
        var json = JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch));
        return SaveRestorer.Restore(JsonSerializer.Deserialize<SaveData>(json)!, application.World, application.Config,
            TestObjectMother.CreateMonster, new SequenceRandomSource(100));
    }

    [Fact]
    public void Gathering_step_without_an_amount_goes_on_until_the_plan_is_stopped()
    {
        var (app, party) = CreateGame();
        party.Position = City;
        app.BeginPlan(party.Id);
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Gather, Gathering: PartyActionType.Mine)));
        Assert.True(app.ExecutePlan(party.Id));

        app.Update(1.5f);

        var request = party.ActionQueue.Current!.Request;
        Assert.Equal(PartyActionEndType.UntilStopped, request.EndType);
        Assert.Equal(1, party.Leader!.Inventory.GetQuantity("Iron", 1));
        Assert.Equal(PartyPlanStatus.Running, party.Plan!.Status);

        app.StopPlan(party.Id);

        Assert.True(party.ActionQueue.IsIdle);
        Assert.Equal(PartyPlanStatus.Stopped, party.Plan!.Status);
    }

    [Theory]
    [InlineData(PartyPlanAction.Rest)]
    [InlineData(PartyPlanAction.Explore)]
    public void Timed_step_without_an_amount_has_no_end_time(PartyPlanAction action)
    {
        var (app, party) = CreateGame(safeCity: action == PartyPlanAction.Rest);
        party.Position = City;
        app.BeginPlan(party.Id);
        Assert.True(app.AddPlanStep(party.Id, new(action)));
        Assert.True(app.ExecutePlan(party.Id));

        app.Update(60);

        Assert.Equal(PartyActionEndType.UntilStopped, party.ActionQueue.Current!.Request.EndType);
        Assert.Equal(PartyPlanStatus.Running, party.Plan!.Status);
    }

    [Fact]
    public void Nothing_can_follow_a_rest_without_a_duration()
    {
        var (app, party) = CreateGame();
        party.Position = City;
        app.BeginPlan(party.Id);
        Assert.True(app.AddPlanStep(party.Id, new(PartyPlanAction.Rest)));

        Assert.False(app.AddPlanStep(party.Id, new(PartyPlanAction.Gossip, TargetId: Tavern)));

        Assert.Single(party.Plan!.Steps);
        Assert.NotNull(party.Plan.Message);
    }

    /// <param name="rolls">What the random source gives, in order; a Gossip test takes the draw of the gossip first and then the die.</param>
    private static (GameApplication App, GameParty Party) CreateGame(long coins = 100, bool safeCity = true, int[]? rolls = null)
    {
        var random = new SequenceRandomSource(rolls ?? [100, 0]);
        var iron = new MaterialItem("Iron", 1, 1, Kind: MaterialKind.Ore);
        var source = TestObjectMother.CreateWorld(random, minePositions: [City]);
        var city = new PlaceDefinition("city", "City", City, IsSafe: safeCity, IsStart: true,
            Levels: [new([new("city-encounter", "Rats", [new CreatureTemplate("Rat")])])],
            Masters: [new(Master, "Master", [new(Lesson, TechniqueKind.Condition, 30, 1, Condition: CombatRuleCondition.Always)])],
            Taverns: [new(Tavern, "Inn", [new("tip", "A rumor", 1)])],
            Merchants: [new MerchantDefinition("city-merchant", "Merchant", BuysOre: true)]);
        var world = new WorldState(source.Tiles.Select(tile => tile.Position == City ? tile with { Place = city } : tile), random,
            hazardMaterials: new Dictionary<PartyActionType, HazardMaterials>
            {
                [PartyActionType.Mine] = HazardMaterials.Everywhere([iron], GatheringChances.Default)
            });
        var party = new GameParty("party", Origin, coins);
        party.AddMember(TestObjectMother.CreateCreature("Hero"));
        var config = TestObjectMother.CreateGameConfig() with
        {
            Training = new TrainingConfig(TestsPerTraining: 1, RequiredProgress: 1, ProgressionLevel: 0)
        };
        return (new GameApplication(world, [party], config, TestObjectMother.CreateMonster, random), party);
    }
}
