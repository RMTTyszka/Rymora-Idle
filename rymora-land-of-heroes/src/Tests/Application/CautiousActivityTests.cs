using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class CautiousActivityTests
{
    private static readonly TilePosition Mine = new(0, 0);
    private static readonly TilePosition Destination = new(1, 0);
    private static readonly MaterialItem Iron = new("Iron", 1, 3);
    private const int Collected = 100;

    [Fact]
    public void Cautious_gathering_without_hazard_uses_base_speed_without_stealth_roll()
    {
        var original = TestObjectMother.CreateWorld(new SequenceRandomSource(), minePositions: [Mine]);
        var world = new RymoraLandOfHeroes.Core.World.WorldState(original.Tiles.Select(tile =>
            tile.Position == Mine ? tile with { Zone = null } : tile));
        var party = new GameParty("hero", Mine);
        party.AddMember(TestObjectMother.CreateCreature("Hero"));
        var app = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster);
        app.SetAdvancedHistoryEnabled(true);

        Assert.True(app.StartGatheringActivity(party.Id, PartyActionType.Mine, Iron, cautious: true));
        app.Update(0.5f);

        Assert.Equal(0.6f, party.ActionQueue.Current!.CautiousSpeed!.Value, 4);
        Assert.DoesNotContain(app.ActivityHistory.EntriesWithRolls, entry => entry.Roll?.Kind == RollKind.Cautious);
    }

    [Theory]
    [InlineData(1, 0.6f)]
    [InlineData(60, 0.68f)]
    [InlineData(75, 0.74f)]
    [InlineData(100, 0.80f)]
    public void Gathering_roll_controls_speed(int roll, float expectedSpeed)
    {
        var (app, party) = Create(roll);
        Assert.True(app.StartGatheringActivity(party.Id, PartyActionType.Mine, Iron, cautious: true));
        app.Update(0.5f);
        Assert.Equal(expectedSpeed, party.ActionQueue.Current!.CautiousSpeed!.Value, 4);
        Assert.Equal(0.5f * expectedSpeed, party.ActionQueue.Current.CurrentTime, 4);
    }

    [Fact]
    public void Every_living_hero_sneaks_and_the_worst_result_sets_the_speed()
    {
        var world = TestObjectMother.CreateWorld(new SequenceRandomSource(9999), minePositions: [Mine]);
        var party = new GameParty("hero", Mine);
        foreach (var name in new[] { "First", "Second", "Third" })
        {
            party.AddMember(TestObjectMother.CreateCreature(name));
        }

        var config = TestObjectMother.CreateGameConfig() with { SkillTests = SkillTestConfig.Default };
        var app = new GameApplication(world, [party], config, TestObjectMother.CreateMonster,
            new SequenceRandomSource(100, 1, 75, Collected),
            progressionRandomSource: new SequenceRandomSource(Enumerable.Repeat(10000, 20).ToArray()));

        Assert.True(app.StartGatheringActivity(party.Id, party.Members[0].Id, PartyActionType.Mine, Iron, cautious: true));
        app.Update(0.5f);

        Assert.Equal(0.6f, party.ActionQueue.Current!.CautiousSpeed!.Value, 4);
    }

    [Fact]
    public void Cautious_gathering_halves_its_existing_encounter_chance_and_preserves_speed_after_save()
    {
        var (app, party) = Create(75, encounterProbability: 20);
        app.SetAdvancedHistoryEnabled(true);
        app.StartGatheringActivity(party.Id, PartyActionType.Mine, Iron, cautious: true);
        app.Update(0.5f);
        var json = JsonSerializer.Serialize(app.CreateSaveData(DateTimeOffset.UnixEpoch));
        var save = JsonSerializer.Deserialize<SaveData>(json)!;
        var restored = SaveRestorer.Restore(save, app.World, app.Config, TestObjectMother.CreateMonster,
            randomSource: new SequenceRandomSource(Collected, 1));
        var current = restored.Parties.Get(party.Id).ActionQueue.Current!;
        Assert.True(current.Request.Cautious);
        Assert.Equal(0.74f, current.CautiousSpeed!.Value, 4);
        restored.Update(1);
        var check = Assert.Single(restored.ActivityHistory.EntriesWithRolls,
            entry => entry.Roll?.Kind == RollKind.EncounterCheck);
        Assert.Equal(500, check.Roll!.Value.Threshold);
        Assert.Equal(1, restored.Parties.Get(party.Id).Leader!.Inventory.GetQuantity("Iron", 1));
    }

    [Fact]
    public void Cautious_travel_continues_the_same_roll_and_halves_encounter_chance()
    {
        var (app, party) = Create(1, encounterProbability: 20);
        app.SetAdvancedHistoryEnabled(true);
        Assert.True(app.StartTravelActivity(party.Id, Destination, cautious: true));
        app.Update(0.5f);
        Assert.Equal(0.6f, party.ActionQueue.Current!.CautiousSpeed!.Value, 4);
        var save = app.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, app.World, app.Config, TestObjectMother.CreateMonster,
            randomSource: new SequenceRandomSource(100));
        restored.Update(2);
        Assert.Equal(Destination, restored.Parties.Get(party.Id).Position);
        var check = Assert.Single(restored.ActivityHistory.EntriesWithRolls,
            entry => entry.Roll?.Kind == RollKind.EncounterCheck);
        Assert.Equal(1000, check.Roll!.Value.Threshold);
        Assert.Single(restored.ActivityHistory.EntriesWithRolls, entry => entry.Roll?.Kind == RollKind.Cautious);
    }

    [Fact]
    public void Recorded_cautious_actions_keep_the_mode_after_json_roundtrip()
    {
        var (app, party) = Create(1);
        app.StartRecordingMacro(party.Id);
        app.StartGatheringActivity(party.Id, PartyActionType.Mine, Iron, cautious: true);
        app.Update(2);
        app.StopActivity(party.Id);
        app.SaveRecordingMacro(party.Id, "Caution");
        var save = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(app.CreateSaveData(DateTimeOffset.UnixEpoch)))!;
        var restored = SaveRestorer.Restore(save, app.World, app.Config, TestObjectMother.CreateMonster);
        Assert.True(restored.Parties.Get(party.Id).Automation.Macros.Single().Actions.Last().Step.Cautious);
    }

    [Fact]
    public void Canceling_a_cautious_trip_returns_the_partial_step_at_the_same_speed()
    {
        var (app, party) = Create(1);
        app.StartTravelActivity(party.Id, Destination, cautious: true);
        app.Update(0.5f);
        Assert.Equal(0.3f, party.ActionQueue.Current!.CurrentTime, 4);
        app.StopActivity(party.Id);
        app.Update(0.25f);
        Assert.True(party.IsReturning);
        app.Update(0.25f);
        Assert.True(party.ActionQueue.IsIdle);
        Assert.Equal(Mine, party.Position);
    }

    [Fact]
    public void Cautious_macro_replays_the_recorded_mode()
    {
        var (app, party) = Create(1);
        var macro = new PartyMacro("cautious", "Caution");
        macro.AddAction(MacroObjectMother.Gather("gather", PartyActionType.Mine, "Iron", 1, 3, RepeatPolicy.Once, cautious: true));
        party.Automation.AddMacro(macro);
        party.Automation.Program.AddStep(macro.Id, RepeatPolicy.Once);
        app.PlayProgram(party.Id);
        app.Update(1);
        Assert.Equal(0, party.Leader!.Inventory.GetQuantity("Iron", 1));
        Assert.True(party.ActionQueue.Current!.Request.Cautious);
        app.Update(1);
        Assert.Equal(1, party.Leader!.Inventory.GetQuantity("Iron", 1));
    }

    [Fact]
    public void Cautious_test_trains_the_acting_heros_stealth()
    {
        var world = TestObjectMother.CreateWorld(new SequenceRandomSource(9999), minePositions: [Mine]);
        var party = new GameParty("hero", Mine);
        party.AddMember(TestObjectMother.CreateCreature("Hero"));
        var app = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster,
            new SequenceRandomSource(50), progressionRandomSource: new SequenceRandomSource(1, 10_000));
        app.StartGatheringActivity(party.Id, PartyActionType.Mine, Iron, cautious: true);
        app.Update(0.1f);
        Assert.Equal(6, party.Leader!.Skills[RymoraLandOfHeroes.Core.Hero.SkillType.Stealth].Points);
    }

    [Fact]
    public void Cautious_mode_is_off_by_default()
    {
        var (_, party) = Create(1);

        Assert.False(party.CautiousMode);
    }

    [Fact]
    public void Cautious_mode_only_changes_the_chosen_party()
    {
        var (app, first, second) = CreateTwoParties();

        Assert.True(app.SetCautiousMode(first.Id, true));

        Assert.True(first.CautiousMode);
        Assert.False(second.CautiousMode);

        Assert.True(app.SetCautiousMode(first.Id, false));
        Assert.True(app.SetCautiousMode(second.Id, true));

        Assert.False(first.CautiousMode);
        Assert.True(second.CautiousMode);
    }

    [Fact]
    public void Cautious_mode_of_an_unknown_party_is_rejected()
    {
        var (app, _) = Create(1);

        Assert.False(app.SetCautiousMode("missing", true));
    }

    [Fact]
    public void Cautious_mode_is_kept_per_party_after_json_roundtrip()
    {
        var (app, first, second) = CreateTwoParties();
        app.SetCautiousMode(second.Id, true);

        var save = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(app.CreateSaveData(DateTimeOffset.UnixEpoch)))!;
        var restored = SaveRestorer.Restore(save, app.World, app.Config, TestObjectMother.CreateMonster);

        Assert.False(restored.Parties.Get(first.Id).CautiousMode);
        Assert.True(restored.Parties.Get(second.Id).CautiousMode);
    }

    private static (GameApplication App, GameParty First, GameParty Second) CreateTwoParties()
    {
        var world = TestObjectMother.CreateWorld(new SequenceRandomSource(9999), minePositions: [Mine]);
        var first = new GameParty("first", Mine);
        first.AddMember(TestObjectMother.CreateCreature("First"));
        var second = new GameParty("second", Mine);
        second.AddMember(TestObjectMother.CreateCreature("Second"));
        var app = new GameApplication(world, [first, second], TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster);
        return (app, first, second);
    }

    private static (GameApplication App, GameParty Party) Create(int roll, float encounterProbability = 0)
    {
        var world = TestObjectMother.CreateWorld(new SequenceRandomSource(9999), minePositions: [Mine]);
        var party = new GameParty("hero", Mine);
        party.AddMember(TestObjectMother.CreateCreature("Hero"));
        var config = TestObjectMother.CreateGameConfig(encounterProbability) with { SkillTests = SkillTestConfig.Default };
        var app = new GameApplication(world, [party], config,
            TestObjectMother.CreateMonster, new SequenceRandomSource(roll, Collected, roll, Collected),
            progressionRandomSource: new SequenceRandomSource(Enumerable.Repeat(10000, 20).ToArray()));
        return (app, party);
    }
}
