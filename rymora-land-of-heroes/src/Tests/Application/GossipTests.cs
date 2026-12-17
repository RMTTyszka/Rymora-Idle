using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class GossipTests
{
    private static readonly TilePosition TavernPosition = new(0, 0);
    private static readonly TilePosition ForestPosition = new(1, 0);

    [Fact]
    public void A_failed_test_reveals_neither_the_text_nor_the_place()
    {
        var application = CreateApplication(40);

        Assert.Null(application.Gossip("traveler", "tavern"));
        Assert.False(application.KnowsPlace("traveler", ForestPosition));
    }

    [Theory]
    [InlineData(0, "There is a forest nearby.", true)]
    [InlineData(1, "You can sell supplies here.", false)]
    public void A_passed_persuasion_test_shows_the_selected_gossip_and_applies_its_own_reveals(int draw, string text, bool revealsPlace)
    {
        var application = CreateApplication(45, draw);

        Assert.Equal(text, application.Gossip("traveler", "tavern"));
        Assert.Equal(revealsPlace, application.KnowsPlace("traveler", ForestPosition));
        Assert.False(application.KnowsPlace("other", ForestPosition));
    }

    [Fact]
    public void Learned_places_survive_save_and_restore_for_the_hero_who_learned_them()
    {
        var application = CreateApplication(45, 0);
        application.Gossip("traveler", "tavern");

        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster);

        Assert.True(restored.KnowsPlace("traveler", ForestPosition));
        Assert.False(restored.KnowsPlace("other", ForestPosition));
    }

    [Fact]
    public void Gossip_requires_a_hero_at_the_tavern()
    {
        var application = CreateApplication();

        Assert.Null(application.Gossip("other", "tavern"));
        Assert.Null(application.Gossip("traveler", "other-tavern"));
        Assert.False(application.KnowsPlace("other", ForestPosition));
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
        var application = CreateApplication(45, 0);
        application.Gossip("traveler", "tavern");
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

    [Fact]
    public void A_place_learned_by_gossip_goes_to_every_hero_of_the_party()
    {
        var application = CreateApplication(45, 0);
        application.Parties.Get("other").Position = TavernPosition;
        var companion = application.Parties.Get("other").Members[0];
        Assert.True(application.MoveHero("other", companion, "traveler"));

        application.Gossip("traveler", "tavern");

        var members = application.CreateSaveData(DateTimeOffset.UnixEpoch).Parties.Single(party => party.PartyId == "traveler").Members;
        Assert.All(members, hero => Assert.Contains("forest", hero.KnownPlaceIds!));
    }

    [Fact]
    public void Heroes_who_join_a_group_learn_each_others_places()
    {
        var application = CreateApplication(45, 0);
        application.Gossip("traveler", "tavern");
        application.Parties.Get("other").Position = TavernPosition;
        var newcomer = application.Parties.Get("other").Members[0];

        Assert.True(application.MoveHero("other", newcomer, "traveler"));

        var members = application.CreateSaveData(DateTimeOffset.UnixEpoch).Parties.Single(party => party.PartyId == "traveler").Members;
        Assert.Equal(2, members.Count);
        Assert.All(members, hero => Assert.Contains("forest", hero.KnownPlaceIds!));
    }

    private static GameApplication CreateApplication(params int[] rolls) => CreateApplication(false, rolls);

    private static GameApplication CreateApplication(bool startsAtTheMeetingPlace, params int[] rolls)
    {
        var terrain = new TerrainData(TerrainType.Plain, true, 90, 1, 0, false, false, false);
        var encounter = new EncounterTemplate("patrol", "Patrol", [new CreatureTemplate("Goblin", new SpriteReference("goblin"))]);
        var forest = new PlaceDefinition("forest", "Forest", ForestPosition, Levels: [new PlaceLevel([encounter])]);
        var tavern = new TavernDefinition("tavern", "Tavern",
        [
            new GossipDefinition("reveal", "There is a forest nearby.", [forest.Id]),
            new GossipDefinition("tip", "You can sell supplies here.")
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
