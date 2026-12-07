using System.Text.Json;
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

public sealed class HuntingTests
{
    private static readonly TilePosition HuntingGround = new(0, 0);
    private static readonly MaterialItem RawLeatherI = new("Leather I", 1, 7.5f, "raw-leather-1", MaterialKind.RawLeather);
    private static readonly MaterialItem RawLeatherIII = new("Leather III", 3, 7.5f, "raw-leather-3", MaterialKind.RawLeather);
    private static readonly int[] PassingRolls = Enumerable.Repeat(100, 50).ToArray();
    private static readonly Dictionary<PartyActionType, HazardMaterials> Leathers = new()
    {
        [PartyActionType.Hunt] = HazardMaterials.OwnLevel([RawLeatherI, RawLeatherIII])
    };

    [Fact]
    public void Hunting_collects_the_raw_leather_of_the_tile_hazard_with_a_skinning_test()
    {
        var source = CreateWorld();
        var world = new WorldState(source.Tiles,
            zoneOverrides: new Dictionary<TilePosition, ZoneData> { [HuntingGround] = source.GetZone(HuntingGround)! with { Level = 3 } },
            hazardMaterials: Leathers);
        var (app, party) = CreateApplication(world);
        app.SetAdvancedHistoryEnabled(true);

        Assert.True(app.StartGatheringActivity(party.Id, PartyActionType.Hunt, null));
        app.Update(1);

        var leather = Assert.Single(party.Leader!.Inventory.Items);
        Assert.Equal((RawLeatherIII.Name, RawLeatherIII.Level, MaterialKind.RawLeather, 1), (leather.Name, leather.Level, leather.Kind, leather.Quantity));
        Assert.Contains(app.ActivityHistory.EntriesWithRolls,
            entry => entry.Roll is { Kind: RollKind.Collection, Subject: "Leather III" });
    }

    [Fact]
    public void Hunting_is_unavailable_where_the_terrain_does_not_allow_it_or_the_hazard_has_no_leather()
    {
        var source = CreateWorld();
        var withoutLeather = new WorldState(source.Tiles,
            zoneOverrides: new Dictionary<TilePosition, ZoneData> { [HuntingGround] = source.GetZone(HuntingGround)! with { Level = 2 } },
            hazardMaterials: Leathers);
        var (app, party) = CreateApplication(withoutLeather);

        Assert.False(app.StartGatheringActivity(party.Id, PartyActionType.Hunt, null));
        party.Position = new TilePosition(1, 0);
        Assert.False(app.StartGatheringActivity(party.Id, PartyActionType.Hunt, null));
    }

    [Fact]
    public void Recorded_hunt_survives_a_save_and_replays_on_the_tile()
    {
        var (app, party) = CreateApplication(CreateWorld());
        app.StartRecordingMacro(party.Id);
        app.StartGatheringActivity(party.Id, PartyActionType.Hunt, null);
        app.Update(2);
        app.StopActivity(party.Id);

        var macro = app.SaveRecordingMacro(party.Id, "Hunt");
        var hunt = Assert.IsType<GatherMacroAction>(macro.Actions.Last());
        Assert.Equal((MacroActionKind.Hunt, null, RepeatPolicy.Count(2)), (hunt.Kind, hunt.ItemName, hunt.Repeat));
        app.AddMacroToProgram(party.Id, macro.Id, RepeatPolicy.Once);

        var save = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(app.CreateSaveData(DateTimeOffset.UnixEpoch)))!;
        var replay = SaveRestorer.Restore(save, CreateWorld(), TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster,
            randomSource: new SequenceRandomSource(PassingRolls));
        replay.PlayProgram(party.Id);
        for (var i = 0; i < 3; i++)
            replay.Update(1);

        Assert.Equal(4, replay.Parties.Get(party.Id).Leader!.Inventory.GetQuantity(RawLeatherI.Id, RawLeatherI.Level));
    }

    [Fact]
    public void Hunting_tests_skinning_with_agility()
    {
        Assert.Equal(GatheringAction.Hunting, GatheringAction.For(PartyActionType.Hunt));
        Assert.Equal(SkillType.Skinning, GatheringAction.Hunting.Skill);
        Assert.Equal(AttributeType.Agility, SkillTestConfig.Default.GetAttribute(SkillType.Skinning));
    }

    [Theory]
    [InlineData(PartyActionType.Mine, 1)]
    [InlineData(PartyActionType.CutWood, 5)]
    [InlineData(PartyActionType.Hunt, 5)]
    [InlineData(PartyActionType.Fish, 5)]
    [InlineData(PartyActionType.GatherHerbs, 2.5f)]
    [InlineData(PartyActionType.Prospect, 5)]
    public void Gathering_progression_chance_grows_with_the_cycle_duration(PartyActionType action, float multiplier)
    {
        var collection = new CollectionConfig(MiningActionTime: 3, WoodcuttingActionTime: 15, HuntingActionTime: 15, FishingActionTime: 15,
            HerbGatheringActionTime: 7.5f, ProspectingActionTime: 15, ProgressionReferenceTime: 3);

        Assert.Equal(multiplier, collection.GetProgressionChanceMultiplier(action));
    }

    private static WorldState CreateWorld() =>
        TestObjectMother.CreateWorld(new SequenceRandomSource(), huntingPositions: [HuntingGround], hazardMaterials: Leathers);

    private static (GameApplication App, GameParty Party) CreateApplication(WorldState world)
    {
        var party = new GameParty("hunter", HuntingGround);
        party.AddMember(TestObjectMother.CreateCreature("Hunter"));
        var app = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster,
            new SequenceRandomSource(PassingRolls));
        return (app, party);
    }
}
