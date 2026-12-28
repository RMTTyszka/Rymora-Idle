using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class GossipTests
{
    private static readonly TilePosition TavernPosition = new(0, 0);
    private static readonly TilePosition ForestPosition = new(1, 0);

    /// <summary>The test creature has 10 points between Persuasion and Charisma, so a roll adds roll - 40 to a gossip.</summary>
    private const int Required = 50;
    private const int Passing = 70;
    private const int Failing = 40;

    [Fact]
    public void A_failed_test_adds_nothing_and_reveals_nothing()
    {
        var application = CreateApplication(0, Failing);

        Listen(application);

        Assert.All(application.GetGossips("traveler", "tavern"), status => Assert.Equal(0, status.Progress));
        Assert.False(application.KnowsPlace("traveler", ForestPosition));
    }

    [Fact]
    public void A_passed_test_adds_how_far_the_total_went_past_the_difficulty_to_the_drawn_gossip_only()
    {
        var application = CreateApplication(1, Passing);

        Listen(application);

        Assert.Equal([0, Passing - 40], application.GetGossips("traveler", "tavern").Select(status => status.Progress));
        Assert.All(application.GetGossips("traveler", "tavern"), status => Assert.False(status.IsComplete));
        Assert.False(application.KnowsPlace("traveler", ForestPosition));
        Assert.Equal($"??? · {Passing - 40} / {Required}", LastGossipEntry(application).Subject);
    }

    [Fact]
    public void A_gossip_that_fills_up_gives_its_text_and_its_places_to_every_hero_of_the_party()
    {
        var application = CreateApplication(0, 100);
        JoinTheParty(application);

        Listen(application);

        var revealing = application.GetGossips("traveler", "tavern")[0];
        Assert.True(revealing.IsComplete);
        Assert.Equal(Required, revealing.Progress);
        Assert.Equal("There is a forest nearby.", LastGossipEntry(application).Subject);
        var members = application.CreateSaveData(DateTimeOffset.UnixEpoch).Parties.Single(party => party.PartyId == "traveler").Members;
        Assert.Equal(2, members.Count);
        Assert.All(members, hero => Assert.Contains("forest", hero.KnownPlaceIds!));
        Assert.False(application.KnowsPlace("other", ForestPosition));
    }

    [Fact]
    public void A_complete_gossip_that_is_drawn_again_shows_its_text_and_stays_complete()
    {
        var application = CreateApplication(0, 100, 0, Failing);

        Listen(application);
        Listen(application);

        Assert.True(application.GetGossips("traveler", "tavern")[0].IsComplete);
        Assert.Equal("There is a forest nearby.", LastGossipEntry(application).Subject);
        Assert.Equal(2, application.ActivityHistory.Entries.Count(entry => entry.Kind == ActivityEventKind.Gossip));
    }

    [Fact]
    public void Listening_takes_the_configured_time_and_the_chosen_hero_takes_the_test()
    {
        var application = CreateApplication(0, Passing);
        var companion = JoinTheParty(application);

        Assert.True(application.StartGossip("traveler", companion.Id, "tavern"));
        application.Update(application.Config.Gossip.TestSeconds - 0.5f);
        Assert.DoesNotContain(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.Gossip);

        application.Update(0.5f);

        Assert.True(application.Parties.Get("traveler").ActionQueue.IsIdle);
        Assert.Equal(companion.Name, LastGossipEntry(application).ActorName);
    }

    [Fact]
    public void Gossip_requires_a_living_hero_of_the_party_at_the_tavern()
    {
        var application = CreateApplication();
        var traveler = application.Parties.Get("traveler").Members[0];

        Assert.False(application.StartGossip("other", traveler.Id, "tavern"));
        Assert.False(application.StartGossip("traveler", traveler.Id, "other-tavern"));
        Assert.False(application.StartGossip("traveler", application.Parties.Get("other").Members[0].Id, "tavern"));
        Assert.False(application.KnowsPlace("other", ForestPosition));
    }

    [Fact]
    public void A_plan_runs_each_gossip_step_for_the_time_of_a_test()
    {
        var application = CreateApplication(0, Passing, 1, Passing);
        var party = application.Parties.Get("traveler");
        var step = new PartyPlanStep(PartyPlanAction.Gossip, TargetId: "tavern", HeroId: party.Leader!.Id);
        Assert.True(application.BeginPlan(party.Id));
        Assert.True(application.AddPlanStep(party.Id, step));
        Assert.True(application.AddPlanStep(party.Id, step));
        Assert.True(application.ExecutePlan(party.Id));

        application.Update(20);
        application.Update(20);

        Assert.Equal(PartyPlanStatus.Completed, party.Plan!.Status);
        Assert.Equal([Passing - 40, Passing - 40], application.GetGossips(party.Id, "tavern").Select(status => status.Progress));
    }

    [Fact]
    public void A_macro_takes_as_many_tests_as_the_step_repeats_and_ends()
    {
        var application = CreateApplication(0, 60, 1, 60);
        var party = application.Parties.Get("traveler");
        var step = new PartyPlanStep(PartyPlanAction.Gossip, TargetId: "tavern", HeroId: party.Leader!.Id);
        party.Automation.AddMacro(new PartyMacro("macro", "Gossip", [new MacroAction("a", step, RepeatPolicy.Count(2))]));
        party.Automation.Program.AddStep("macro", RepeatPolicy.Once);
        party.Automation.Runner.Play();

        for (var second = 0; second < 45; second++)
        {
            application.Update(1);
        }

        Assert.Equal(ProgramRunnerState.Idle, party.Automation.Runner.State);
        Assert.Equal([20, 20], application.GetGossips(party.Id, "tavern").Select(status => status.Progress));
    }

    [Fact]
    public void A_macro_records_each_gossip_test_as_a_repeat_of_the_same_step()
    {
        var application = CreateApplication(0, Passing, 0, Passing);
        var party = application.Parties.Get("traveler");
        var hero = party.Leader!;
        application.StartRecordingMacro(party.Id);

        Assert.True(application.StartGossip(party.Id, hero.Id, "tavern"));
        application.Update(20);
        Assert.True(application.StartGossip(party.Id, hero.Id, "tavern"));
        application.Update(20);

        var recorded = party.Automation.Recording!.Actions;
        Assert.Equal(new PartyPlanStep(PartyPlanAction.Gossip, Amount: 1, TargetId: "tavern", HeroId: hero.Id), recorded[^1].Step);
        Assert.Equal(RepeatPolicy.Count(2), recorded[^1].Repeat);
    }

    [Fact]
    public void Learned_places_and_progress_survive_save_and_restore_for_the_hero_who_learned_them()
    {
        var application = CreateApplication(0, 100, 1, Passing);
        Listen(application);
        Listen(application);

        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster);

        Assert.True(restored.KnowsPlace("traveler", ForestPosition));
        Assert.False(restored.KnowsPlace("other", ForestPosition));
        Assert.Equal([Required, Passing - 40], restored.GetGossips("traveler", "tavern").Select(status => status.Progress));
    }

    [Fact]
    public void Heroes_who_join_a_group_take_the_most_progress_and_learn_each_others_places()
    {
        var application = CreateApplication(0, 100);
        Listen(application);
        application.Parties.Get("other").Position = TavernPosition;
        var newcomer = application.Parties.Get("other").Members[0];

        Assert.True(application.MoveHero("other", newcomer, "traveler"));

        var members = application.CreateSaveData(DateTimeOffset.UnixEpoch).Parties.Single(party => party.PartyId == "traveler").Members;
        Assert.Equal(2, members.Count);
        Assert.All(members, hero => Assert.Contains("forest", hero.KnownPlaceIds!));
        Assert.All(members, hero => Assert.Equal(Required, hero.GossipProgress!["reveal"]));
    }

    [Fact]
    public void Traveling_to_an_unknown_place_does_not_unlock_exploration()
    {
        var application = CreateApplication();
        var party = application.Parties.Get("traveler");

        Assert.True(application.StartTravelActivity(party.Id, ForestPosition));
        application.Update(10);

        Assert.Equal(ForestPosition, party.Position);
        Assert.False(application.KnowsPlace(party.Id, ForestPosition));
        Assert.False(application.StartExplorationActivity(party.Id));
        Assert.False(application.EnqueueAction(party.Id,
            new PartyActionRequest(PartyActionType.Explore, PartyActionEndType.UntilStopped, 1)));
    }

    [Fact]
    public void Learning_about_a_place_at_the_tavern_unlocks_its_exploration()
    {
        var application = CreateApplication(0, 100);
        Listen(application);
        Assert.True(application.StartTravelActivity("traveler", ForestPosition));
        application.Update(10);

        Assert.True(application.StartExplorationActivity("traveler"));
        Assert.False(application.StartExplorationActivity("other"));
    }

    [Fact]
    public void Every_hero_knows_the_starting_place_from_the_beginning_and_in_older_saves()
    {
        var application = CreateApplication(startsAtTheMeetingPlace: true);
        Assert.True(application.KnowsPlace("traveler", TavernPosition));
        Assert.False(application.KnowsPlace("traveler", ForestPosition));

        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var oldSave = save with
        {
            Parties = save.Parties.Select(entry => entry with
            {
                Members = entry.Members.Select(hero => hero with { KnownPlaceIds = null }).ToArray()
            }).ToArray()
        };
        var restored = SaveRestorer.Restore(oldSave, application.World, application.Config, TestObjectMother.CreateMonster);

        Assert.True(restored.KnowsPlace("traveler", TavernPosition));
        Assert.True(restored.KnowsPlace("other", TavernPosition));
    }

    /// <summary>The party leader listens for one test.</summary>
    private static void Listen(GameApplication application)
    {
        var party = application.Parties.Get("traveler");
        Assert.True(application.StartGossip(party.Id, party.Leader!.Id, "tavern"));
        application.Update(application.Config.Gossip.TestSeconds);
    }

    private static ActivityHistoryEntry LastGossipEntry(GameApplication application) =>
        application.ActivityHistory.Entries.Last(entry => entry.Kind == ActivityEventKind.Gossip);

    private static Creature JoinTheParty(GameApplication application)
    {
        application.Parties.Get("other").Position = TavernPosition;
        var companion = application.Parties.Get("other").Members[0];
        Assert.True(application.MoveHero("other", companion, "traveler"));
        return companion;
    }

    private static GameApplication CreateApplication(params int[] rolls) => CreateApplication(false, rolls);

    private static GameApplication CreateApplication(bool startsAtTheMeetingPlace, params int[] rolls)
    {
        var terrain = new TerrainData(TerrainType.Plain, true, 90, 1, 0, false, false, false);
        var encounter = new EncounterTemplate("patrol", "Patrol", [new CreatureTemplate("Goblin")]);
        var forest = new PlaceDefinition("forest", "Forest", ForestPosition, Levels: [new PlaceLevel([encounter])]);
        var tavern = new TavernDefinition("tavern", "Tavern",
        [
            new GossipDefinition("reveal", "There is a forest nearby.", Required, [forest.Id]),
            new GossipDefinition("tip", "You can sell supplies here.", Required)
        ]);
        var meetingPlace = new PlaceDefinition("meeting-place", "Meeting place", TavernPosition, IsStart: startsAtTheMeetingPlace, Taverns: [tavern]);
        var zone = new ZoneData("outskirts", "Outskirts", 1, 0);
        var world = new WorldState([
            new WorldTile(TavernPosition, terrain, null, zone) { Place = meetingPlace },
            new WorldTile(ForestPosition, terrain, null, zone) { Place = forest }
        ]);
        var traveler = new GameParty("traveler", TavernPosition);
        traveler.AddMember(TestObjectMother.CreateCreature("Traveler"));
        var other = new GameParty("other", ForestPosition);
        other.AddMember(TestObjectMother.CreateCreature("Other"));
        var config = TestObjectMother.CreateGameConfig() with { SkillTests = SkillTestConfig.Default };
        return new GameApplication(world, [traveler, other], config, TestObjectMother.CreateMonster,
            new SequenceRandomSource(rolls), progressionRandomSource: new FixedRandomSource(10_000));
    }
}
