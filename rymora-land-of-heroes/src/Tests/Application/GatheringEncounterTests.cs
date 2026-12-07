using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class GatheringEncounterTests
{
    private static readonly TilePosition Site = new(0, 0);
    private static readonly MaterialItem Iron = new("Iron", 1, 3);
    private static readonly MaterialItem Oak = new("Oak", 1, 4);
    private static readonly EncounterTemplate Ambush = CreateEncounter("Travel ambush", "Goblin");
    private static readonly EncounterTemplate Exploration = CreateEncounter("Exploration", "Wolf");

    [Theory]
    [InlineData(PartyActionType.Mine)]
    [InlineData(PartyActionType.CutWood)]
    public void Each_completed_cycle_tests_half_the_travel_chance_and_half_its_ramp(PartyActionType action)
    {
        var (application, party) = CreateApplication(action, [9999, 9999, 9999]);
        var material = action == PartyActionType.Mine ? Iron : Oak;
        party.EncounterState.AddTravelTime(4);
        Assert.True(application.StartGatheringActivity(party.Id, action, material));

        application.Update(0.75f);
        Assert.Empty(Checks(application));
        application.Update(0.25f);
        Assert.Equal(new float?[] { 700 }, Checks(application).Select(roll => roll.Threshold));

        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            randomSource: new SequenceRandomSource(100, 100));
        restored.Update(2);

        Assert.Equal(new float?[] { 700, 900, 900 }, Checks(restored).Select(roll => roll.Threshold));
        Assert.Equal(4, restored.Parties.Get(party.Id).EncounterState.TravelSecondsSinceReset);
        Assert.Equal(3, restored.Parties.Get(party.Id).Leader!.Inventory.GetQuantity(material.Name, material.Level));
    }

    [Fact]
    public void Gathered_item_is_kept_and_extra_cycles_wait_until_after_the_ambush()
    {
        var (application, party) = CreateApplication(PartyActionType.Mine, [1, 0, 9999]);
        Assert.True(application.StartGatheringActivity(party.Id, PartyActionType.Mine, Iron));

        application.Update(3);

        var battle = Assert.Single(application.ActiveCombats).Value;
        Assert.Equal("Goblin", Assert.Single(battle.Monsters).Creature.Name);
        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(Iron.Name, Iron.Level));
        Assert.Equal(0, party.ActionQueue.Current!.CurrentTime, 5);
        var events = application.ActivityHistory.Entries.Select(entry => entry.Kind).ToList();
        Assert.True(events.IndexOf(ActivityEventKind.ItemGathered) < events.IndexOf(ActivityEventKind.CombatStarted));

        application.Update(1);
        Assert.False(party.IsInCombat);
        application.Update(0.5f);
        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(Iron.Name, Iron.Level));
        application.Update(0.5f);

        Assert.Equal(new float?[] { 700, 700 }, Checks(application).Select(roll => roll.Threshold));
        Assert.Equal(2, party.Leader!.Inventory.GetQuantity(Iron.Name, Iron.Level));
    }

    [Fact]
    public void A_macro_collection_cycle_also_uses_the_travel_table()
    {
        var (application, party) = CreateApplication(PartyActionType.CutWood, [1, 0]);
        var macro = new PartyMacro("cut", "Cut");
        macro.AddAction(new GatherMacroAction("oak", MacroActionKind.CutWood, Oak.Name, Oak.Level, Oak.Weight, RepeatPolicy.Once));
        party.Automation.AddMacro(macro);
        party.Automation.Program.AddStep(macro.Id, RepeatPolicy.Once);
        application.PlayProgram(party.Id);

        application.Update(1);

        Assert.True(party.IsInCombat);
        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(Oak.Name, Oak.Level));
        Assert.Equal("Goblin", Assert.Single(application.ActiveCombats[party.Id].Monsters).Creature.Name);
    }

    [Fact]
    public void Gathering_never_falls_back_to_the_exploration_table()
    {
        var (application, party) = CreateApplication(PartyActionType.Mine, [], travelAvailable: false);
        Assert.True(application.StartGatheringActivity(party.Id, PartyActionType.Mine, Iron));

        application.Update(1);

        Assert.Empty(Checks(application));
        Assert.False(party.IsInCombat);
        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(Iron.Name, Iron.Level));
    }

    private static (GameApplication Application, GameParty Party) CreateApplication(
        PartyActionType action, int[] encounterRolls, bool travelAvailable = true)
    {
        var world = TestObjectMother.CreateWorld(new SequenceRandomSource(encounterRolls),
            minePositions: action == PartyActionType.Mine ? [Site] : [], forestPositions: action == PartyActionType.CutWood ? [Site] : [],
            regionEncounterModifier: 2, encounters: travelAvailable ? [Ambush] : [], explorationEncounters: [Exploration]);
        var party = new GameParty("collector", Site);
        party.AddMember(TestObjectMother.CreateCreature("Collector"));
        var application = new GameApplication(world, [party],
            TestObjectMother.CreateGameConfig(encounterProbability: 8, encounterRampPerSecond: 4, encounterRampMaxBonus: 8),
            TestObjectMother.CreateMonster, new SequenceRandomSource(Enumerable.Repeat(1, 20).ToArray()),
            initiativeRandomSource: new SequenceRandomSource(100, 1));
        application.SetAdvancedHistoryEnabled(true);
        return (application, party);
    }

    private static EncounterTemplate CreateEncounter(string name, string monster) =>
        new(name, name, [new CreatureTemplate(monster, new SpriteReference(monster))]);

    private static IEnumerable<RollResult> Checks(GameApplication application) => application.ActivityHistory.EntriesWithRolls
        .Where(entry => entry.Roll is { Kind: RollKind.EncounterCheck }).Select(entry => entry.Roll!.Value);
}
