using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class HeroExplorationTests
{
    private static readonly CreatureTemplate Goblin = new("Goblin");
    private static readonly EncounterTemplate LoneGoblin = new("lone-goblin", "Lone Goblin", [Goblin]);
    private static readonly EncounterTemplate GoblinPatrol = new("goblin-patrol", "Goblin Patrol", [Goblin, Goblin]);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(100, 2)]
    public void Combat_started_by_hand_draws_the_creatures_of_the_encounter(int roll, int expectedMonsters)
    {
        var source = TestObjectMother.CreateWorld(new SequenceRandomSource());
        var world = WithPlaces(source, [GoblinPatrol], new SequenceRandomSource(roll, 0));
        var party = new GameParty("explorer", new TilePosition(0, 0));
        party.AddMember(TestObjectMother.CreateCreature("Explorer"));
        var application = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster);

        Assert.True(application.StartCombatActivity(party.Id, GoblinPatrol));

        Assert.Equal(expectedMonsters, application.ActiveCombats[party.Id].Monsters.Count);
    }

    [Fact]
    public void Encounter_assigns_independent_strategies_to_each_monster()
    {
        var world = TestObjectMother.CreateWorld(new SequenceRandomSource());
        var party = new GameParty("party", new TilePosition(0, 0));
        party.AddMember(TestObjectMother.CreateCreature("Hero"));
        var application = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster);
        CombatStrategyRule heal = new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(40));
        CombatStrategyRule punch = new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always);
        var encounter = new EncounterTemplate("pair", "Pair", [Goblin with { Strategy = [heal] }, Goblin with { Strategy = [punch] }]);

        var combat = application.StartCombat(party.Id, encounter);

        Assert.Equal(heal, Assert.Single(combat.Monsters[0].Creature.CombatStrategy));
        Assert.Equal(punch, Assert.Single(combat.Monsters[1].Creature.CombatStrategy));
        Assert.NotSame(combat.Monsters[0].Creature, combat.Monsters[1].Creature);
    }

    [Fact]
    public void Encounter_monster_keeps_its_own_strategy_unless_the_slot_overrides_it()
    {
        var world = TestObjectMother.CreateWorld(new SequenceRandomSource());
        var party = new GameParty("party", new TilePosition(0, 0));
        party.AddMember(TestObjectMother.CreateCreature("Hero"));
        CombatStrategyRule heal = new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(40));
        CombatStrategyRule punch = new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always);
        var application = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(), (template, level) =>
        {
            var monster = TestObjectMother.CreateMonster(template, level);
            monster.SetCombatStrategy([heal]);
            return monster;
        });
        var encounter = new EncounterTemplate("trio", "Trio", [Goblin, Goblin with { Strategy = [punch] }, Goblin with { Strategy = [] }]);

        var monsters = application.StartCombat(party.Id, encounter).Monsters;

        Assert.Equal(heal, Assert.Single(monsters[0].Creature.CombatStrategy));
        Assert.Equal(punch, Assert.Single(monsters[1].Creature.CombatStrategy));
        Assert.Empty(monsters[2].Creature.CombatStrategy);
    }

    [Fact]
    public void Encounter_monsters_use_the_hazard_level_of_the_place_where_combat_starts()
    {
        var source = TestObjectMother.CreateWorld(new SequenceRandomSource());
        var position = new TilePosition(0, 0);
        var world = new WorldState(source.Tiles.Select(tile => tile.Position == position
            ? tile with { Zone = tile.Zone! with { Level = 4 }, Place = new PlaceDefinition("mine", "Mine", position) }
            : tile));
        var party = new GameParty("party", position);
        party.AddMember(TestObjectMother.CreateCreature("Hero"));
        var levels = new List<int>();
        var application = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(),
            (reference, level) => { levels.Add(level); return TestObjectMother.CreateMonster(reference); });

        application.StartCombat(party.Id, GoblinPatrol);

        Assert.Equal(new[] { 4, 4 }, levels);
    }

    [Fact]
    public void A_place_list_serves_traveling_with_a_creature_draw_and_exploring_with_every_creature()
    {
        var (application, party) = CreateApplication(1, 0, 1, 0, 1, 0);
        var location = new TilePosition(1, 0);
        Assert.True(application.StartTravelActivity(party.Id, location));
        application.Update(1);

        Assert.Single(application.ActiveCombats[party.Id].Monsters);
        application.StopActivity(party.Id);
        Assert.Equal(location, party.Position);
        Assert.False(application.StartCombatActivity(party.Id, LoneGoblin));
        Assert.True(application.StartExplorationActivity(party.Id));
        application.Update(1);

        var patrol = application.ActiveCombats[party.Id].Monsters;
        Assert.Equal(2, patrol.Count);
        Assert.NotSame(patrol[0].Creature, patrol[1].Creature);
        Assert.Equal(new[] { GoblinPatrol.Name, GoblinPatrol.Name }, application.ActivityHistory.EntriesWithRolls
            .Where(entry => entry.Roll is { Kind: RollKind.EncounterSelection }).Select(entry => entry.Roll!.Value.Subject));
        Assert.Contains(application.ActivityHistory.Entries,
            entry => entry.Kind == ActivityEventKind.CombatStarted && entry.Subject == GoblinPatrol.Name);
    }

    [Fact]
    public void The_same_single_monster_encounter_can_be_used_in_both_local_contexts()
    {
        var source = TestObjectMother.CreateWorld(new SequenceRandomSource(1, 0),
            encounters: [LoneGoblin]);
        var world = WithPlaces(source, [LoneGoblin], new SequenceRandomSource(1, 1, 0));
        var party = new GameParty("explorer", new TilePosition(0, 0));
        party.AddMember(TestObjectMother.CreateCreature("Explorer"));
        var application = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(encounterProbability: 100),
            TestObjectMother.CreateMonster);

        LearnPlacesByGossip(application, party);
        Assert.True(application.StartCombatActivity(party.Id, LoneGoblin));
        Assert.Single(application.ActiveCombats[party.Id].Monsters);
        application.StopActivity(party.Id);
        Assert.True(application.StartExplorationActivity(party.Id));
        application.Update(1);

        Assert.Single(application.ActiveCombats[party.Id].Monsters);
        Assert.Contains(application.ActivityHistory.Entries,
            entry => entry.Kind == ActivityEventKind.CombatStarted && entry.Subject == LoneGoblin.Name);
    }

    [Fact]
    public void Exploration_cannot_roll_an_ambush_as_a_fallback_at_a_location_without_registered_groups()
    {
        var world = TestObjectMother.CreateWorld(new SequenceRandomSource());
        var party = new GameParty("explorer", new TilePosition(0, 0));
        party.AddMember(TestObjectMother.CreateCreature("Explorer"));
        var application = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(encounterProbability: 100),
            TestObjectMother.CreateMonster);

        Assert.False(application.StartExplorationActivity(party.Id));
        Assert.Equal(0, application.GetExplorationEncounterChance(party.Id));
        Assert.False(world.ShouldTriggerEncounter(party.Position, 100, application.Config.EncounterPolicy, context: EncounterContext.Exploration));
    }

    [Fact]
    public void Exploration_waits_for_cycles_and_preserves_the_increasing_chance_when_loaded()
    {
        var (application, party) = CreateApplication(9999, 9999, 9999, 9999);
        Assert.False(application.StartExplorationActivity("city"));
        Assert.True(application.StartExplorationActivity(party.Id));
        application.Update(0.75f);

        Assert.Empty(EncounterRolls(application));
        Assert.Equal(5, application.GetExplorationEncounterChance(party.Id));
        Assert.False(application.StartExplorationActivity(party.Id));

        application.Update(0.25f);
        Assert.Equal(9, application.GetExplorationEncounterChance(party.Id));
        application.Update(2.2f);
        Assert.Equal(new float?[] { 500, 900, 1300 }, EncounterRolls(application).Select(roll => roll.Threshold));
        Assert.Equal(0.2f, party.ActionQueue.Current!.CurrentTime, 4);

        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster);
        Assert.Equal(13, restored.GetExplorationEncounterChance(party.Id));
        restored.Update(0.8f);

        Assert.Equal(new float?[] { 500, 900, 1300, 1300 }, EncounterRolls(restored).Select(roll => roll.Threshold));
        Assert.Equal(new TilePosition(0, 0), restored.Parties.Get(party.Id).Position);
    }

    [Fact]
    public void Changing_the_exploration_interval_keeps_the_saved_encounter_chance()
    {
        var (application, party) = CreateApplication(9999);
        application.StartExplorationActivity(party.Id);
        application.Update(1.5f);
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var changedConfig = application.Config with { EncounterInterval = 2 };

        var restored = SaveRestorer.Restore(save, application.World, changedConfig, TestObjectMother.CreateMonster);

        Assert.Equal(9, restored.GetExplorationEncounterChance(party.Id));
    }

    [Fact]
    public void Exploration_pauses_during_combat_restarts_the_chance_on_victory_and_stops_on_retreat()
    {
        var (application, party) = CreateApplication(9999, 9999, 1, 0, 9999, 1, 0);
        Assert.True(application.StartExplorationActivity(party.Id));
        application.Update(10);

        Assert.True(party.IsInCombat);
        var exploration = party.ActionQueue.Current!;
        Assert.Equal(PartyActionType.Explore, exploration.Request.ActionType);
        Assert.Equal(3, exploration.PassedTime);
        Assert.Equal(3, EncounterRolls(application).Length);

        application.Update(1);
        Assert.False(party.IsInCombat);
        Assert.Same(exploration, party.ActionQueue.Current);
        Assert.Equal(5, application.GetExplorationEncounterChance(party.Id));
        Assert.Equal(3, EncounterRolls(application).Length);

        application.Update(1);
        Assert.Equal(500, EncounterRolls(application)[^1].Threshold);
        application.Update(1);
        Assert.True(party.IsInCombat);
        application.StopActivity(party.Id);
        application.Update(5);

        Assert.False(party.IsInCombat);
        Assert.True(party.ActionQueue.IsIdle);
        Assert.Equal(5, EncounterRolls(application).Length);
    }

    [Fact]
    public void A_saved_exploration_cannot_continue_without_knowledge_of_the_place()
    {
        var (application, party) = CreateApplication(9999);
        Assert.True(application.StartExplorationActivity(party.Id));
        application.Update(0.25f);
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var oldSave = save with
        {
            Parties = save.Parties.Select(entry => entry with
            {
                Members = entry.Members.Select(hero => hero with { KnownPlaceIds = null }).ToArray()
            }).ToArray()
        };

        var restored = SaveRestorer.Restore(oldSave, application.World, application.Config, TestObjectMother.CreateMonster);

        Assert.Equal(0, restored.GetExplorationEncounterChance(party.Id));
        restored.Update(1);
        Assert.True(restored.Parties.Get(party.Id).ActionQueue.IsIdle);
        Assert.Empty(EncounterRolls(restored));
    }

    private static RollResult[] EncounterRolls(GameApplication application) => application.ActivityHistory.EntriesWithRolls
        .Where(entry => entry.Roll is { Kind: RollKind.EncounterCheck }).Select(entry => entry.Roll!.Value).ToArray();

    private static (GameApplication Application, GameParty Party) CreateApplication(params int[] rolls)
    {
        var party = new GameParty("explorer", new TilePosition(0, 0));
        party.AddMember(TestObjectMother.CreateCreature("Explorer"));
        party.AddMember(TestObjectMother.CreateCreature("Companion"));
        var city = new GameParty("city", new TilePosition(3, 0));
        city.AddMember(TestObjectMother.CreateCreature("Merchant"));
        var source = TestObjectMother.CreateWorld(new SequenceRandomSource(),
            encounters: [LoneGoblin]);
        var world = WithPlaces(source, [GoblinPatrol], new SequenceRandomSource(rolls));
        var application = new GameApplication(world,
            [party, city], TestObjectMother.CreateGameConfig(encounterProbability: 5, encounterRampPerSecond: 4, encounterRampMaxBonus: 8),
            TestObjectMother.CreateMonster, new SequenceRandomSource(0, 1, 1, 1, 1, 1, 50, 50, 50, 50),
            progressionRandomSource: new FixedRandomSource(10_000),
            initiativeRandomSource: new SequenceRandomSource(Enumerable.Repeat(1, 8).ToArray()));
        LearnPlacesByGossip(application, party);
        application.SetAdvancedHistoryEnabled(true);
        return (application, party);
    }

    /// <summary>The party's leader listens to the gossip of the tavern, which tells where both places are.</summary>
    private static void LearnPlacesByGossip(GameApplication application, GameParty party)
    {
        Assert.True(application.StartGossip(party.Id, party.Leader!.Id, "tavern-0"));
        application.Update(application.Config.Gossip.TestSeconds);
        Assert.True(application.KnowsPlace(party.Id, new TilePosition(1, 0)));
    }

    private static WorldState WithPlaces(WorldState source, IReadOnlyList<EncounterTemplate> encounters, IRandomSource random) =>
        new(source.Tiles.Select(tile => tile.Position.Y == 0 && tile.Position.X is 0 or 1
            ? tile with
            {
                Region = null,
                TerrainEncounters = [],
                Place = new PlaceDefinition($"place-{tile.Position.X}", "Place", tile.Position, Levels: [new PlaceLevel(encounters)],
                    Taverns: [new TavernDefinition($"tavern-{tile.Position.X}", "Tavern",
                        [new GossipDefinition($"gossip-{tile.Position.X}", "Two places nearby.", 1, ["place-0", "place-1"])])])
            }
            : tile), random);
}
