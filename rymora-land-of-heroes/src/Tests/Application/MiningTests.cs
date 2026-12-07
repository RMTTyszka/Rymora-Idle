using System.Text.Json;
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

public sealed class MiningTests
{
    private static readonly TilePosition Mine = new(0, 0);
    private static readonly MaterialItem Iron = new("Iron", 1, 3);
    private static readonly MaterialItem Bronze = new("Bronze", 2, 4);
    private static readonly MaterialItem Copper = new("Copper", 3, 2);

    [Fact]
    public void Rare_ore_takes_the_last_percentage_point_from_the_current_level_ore()
    {
        var rare = new MaterialItem("Rare Ore I", 1, 3);
        var table = new GatheringTable([new(Iron, 30), new(Bronze, 60), new(Copper, 9), new(rare, 1, isRare: true)], RollKind.OreSelection);
        var random = new SequenceRandomSource(90, 91, 99, 100);

        Assert.Equal(Bronze, table.Select(random));
        Assert.Equal(Copper, table.Select(random));
        Assert.Equal(Copper, table.Select(random));
        Assert.Equal(rare, table.Select(random));
    }

    [Fact]
    public void Ores_sharing_a_level_split_its_chance_with_a_second_roll()
    {
        var platinum = new MaterialItem("Scalding Platinum", 3, 3);
        var mercury = new MaterialItem("Snow Mercury", 3, 3);
        var lightningIron = new MaterialItem("Lightning Iron", 3, 3);
        var table = new GatheringTable([new(Bronze, 60), new([platinum, mercury, lightningIron], 40)], RollKind.OreSelection);
        var rolls = new List<RollResult>();
        var random = new SequenceRandomSource(61, 2, 100, 3);

        Assert.Equal(mercury, table.Select(random, rolls.Add));
        Assert.Equal(lightningIron, table.Select(random, rolls.Add));
        Assert.Equal(
            [(61, 100, "Scalding Platinum / Snow Mercury / Lightning Iron"), (2, 3, "Snow Mercury"),
                (100, 100, "Scalding Platinum / Snow Mercury / Lightning Iron"), (3, 3, "Lightning Iron")],
            rolls.Select(roll => (roll.Value, roll.Max, roll.Subject!)));
    }

    [Fact]
    public void Materials_of_one_chance_must_share_its_level() =>
        Assert.Throws<ArgumentException>(() => new MaterialChance([Iron, Bronze], 100));

    [Fact]
    public void Mining_uses_painted_hazard_and_rolls_for_each_cycle_after_save_and_during_macro_replay()
    {
        var source = TestObjectMother.CreateWorld(new SequenceRandomSource(), minePositions: [Mine]);
        var tile = source.Tiles.Single(tile => tile.Position == Mine) with
        {
            Place = new PlaceDefinition("mine", "Mine", Mine, MiningMaterials: [Iron], Level: 1),
            TerrainMiningMaterials = [Iron]
        };
        var world = new WorldState([tile],
            zoneOverrides: new Dictionary<TilePosition, ZoneData> { [Mine] = tile.Zone! with { Level = 3 } },
            oreTables: new Dictionary<int, GatheringTable>
            {
                [3] = new([new(Iron, 30), new(Bronze, 60), new(Copper, 10)], RollKind.OreSelection)
            });
        var party = new GameParty("miner", Mine);
        party.AddMember(TestObjectMother.CreateCreature("Miner"));
        var config = TestObjectMother.CreateGameConfig();
        var app = new GameApplication(world, [party], config, TestObjectMother.CreateMonster,
            new SequenceRandomSource(90, 100));
        app.SetAdvancedHistoryEnabled(true);
        app.StartRecordingMacro(party.Id);

        Assert.True(app.StartGatheringActivity(party.Id, PartyActionType.Mine, null));
        app.Update(1.5f);
        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(Bronze.Name, Bronze.Level));

        var save = JsonRoundTrip(app);
        var restored = SaveRestorer.Restore(save, world, config, TestObjectMother.CreateMonster,
            randomSource: new SequenceRandomSource(91, 100));
        restored.Update(0.5f);
        var miner = restored.Parties.Get(party.Id);
        Assert.Equal(1, miner.Leader!.Inventory.GetQuantity(Copper.Name, Copper.Level));
        Assert.Contains(restored.ActivityHistory.EntriesWithRolls,
            entry => entry.Roll is { Kind: RollKind.OreSelection, Value: 91, Subject: "Copper" });

        restored.StopActivity(miner.Id);
        var macro = restored.SaveRecordingMacro(miner.Id, "Mine");
        var gather = Assert.IsType<GatherMacroAction>(macro.Actions.Last());
        Assert.Null(gather.ItemName);
        Assert.Equal(RepeatPolicy.Count(2), gather.Repeat);
        restored.AddMacroToProgram(miner.Id, macro.Id, RepeatPolicy.Once);

        var replay = SaveRestorer.Restore(JsonRoundTrip(restored), world, config, TestObjectMother.CreateMonster,
            randomSource: new SequenceRandomSource(30, 100, 31, 100));
        replay.PlayProgram(miner.Id);
        for (var i = 0; i < 4; i++)
            replay.Update(1);

        var inventory = replay.Parties.Get(miner.Id).Leader!.Inventory;
        Assert.Equal(1, inventory.GetQuantity(Iron.Name, Iron.Level));
        Assert.Equal(2, inventory.GetQuantity(Bronze.Name, Bronze.Level));
        Assert.Equal(1, inventory.GetQuantity(Copper.Name, Copper.Level));
    }

    [Fact]
    public void Mining_is_unavailable_on_tiles_without_hazard_or_mining_terrain()
    {
        var source = TestObjectMother.CreateWorld(new SequenceRandomSource(), minePositions: [Mine]);
        var world = new WorldState(source.Tiles.Select(tile => tile.Position == Mine ? tile with { Zone = null } : tile),
            oreTables: new Dictionary<int, GatheringTable> { [1] = new([new(Iron, 100)], RollKind.OreSelection) });
        var party = new GameParty("miner", Mine);
        party.AddMember(TestObjectMother.CreateCreature("Miner"));
        var app = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster);

        Assert.False(app.StartGatheringActivity(party.Id, PartyActionType.Mine, Iron));
        party.Position = new TilePosition(1, 0);
        Assert.False(app.StartGatheringActivity(party.Id, PartyActionType.Mine, null));
    }

    private static SaveData JsonRoundTrip(GameApplication app) =>
        JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(app.CreateSaveData(DateTimeOffset.UnixEpoch)))!;
}
