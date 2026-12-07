using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class HazardGatheringTests
{
    private static readonly IReadOnlyList<IReadOnlyList<int>> LevelChances = [[100], [90, 10], [30, 60, 10]];
    private static readonly TilePosition Ground = new(0, 0);
    private static readonly MaterialItem DireOak = new("Dire Oak", 1, 4, "dire-oak", MaterialKind.Wood);
    private static readonly MaterialItem HardPictus = new("Hard Pictus", 9, 4, "hard-pictus", MaterialKind.Wood);
    private static readonly MaterialItem BurningOak = new("Burning Oak", 10, 4, "burning-oak", MaterialKind.Wood);
    private static readonly MaterialItem DeadmansAsh = new("Deadman's Ash", 10, 4, "deadmans-ash", MaterialKind.Wood);
    private static readonly MaterialItem YoungZambara = new("Young Zambara", 1, 1, "young-zambara", MaterialKind.Fish);
    private static readonly MaterialItem WildFern = new("Wild Fern", 1, 0.5f, "wild-fern", MaterialKind.Herb);
    private static readonly MaterialItem IceQuartz = new("Ice Quartz", 2, 0.5f, "ice-quartz", MaterialKind.Gem);

    private static readonly Dictionary<PartyActionType, HazardMaterials> Materials = new()
    {
        [PartyActionType.CutWood] = HazardMaterials.UpToHazard([DireOak, HardPictus, BurningOak, DeadmansAsh], LevelChances),
        [PartyActionType.Fish] = HazardMaterials.UpToHazard([YoungZambara], LevelChances),
        [PartyActionType.GatherHerbs] = HazardMaterials.UpToHazardByTerrain(
            new Dictionary<TerrainType, IReadOnlyList<MaterialItem>> { [TerrainType.Forest] = [WildFern] }, LevelChances),
        [PartyActionType.Prospect] = HazardMaterials.UpToHazard([IceQuartz], LevelChances)
    };

    [Fact]
    public void A_hazard_level_spreads_its_chances_over_the_three_highest_material_levels_it_reaches()
    {
        var woods = Materials[PartyActionType.CutWood];

        Assert.Equal([(1, 100)], Chances(woods.GetTable(TerrainType.Forest, 8)!));
        Assert.Equal([(1, 90), (9, 10)], Chances(woods.GetTable(TerrainType.Forest, 9)!));
        Assert.Equal([(1, 30), (9, 60), (10, 10)], Chances(woods.GetTable(TerrainType.Forest, 20)!));
        Assert.Null(Materials[PartyActionType.Prospect].GetTable(TerrainType.Mountain, 1));
    }

    [Fact]
    public void Woodcutting_rolls_the_level_and_then_between_the_woods_that_share_it()
    {
        var world = CreateWorld(hazard: 10, forestPositions: [Ground]);
        var (app, party) = CreateApplication(world, 95, 2, 100, 31, 100);
        app.SetAdvancedHistoryEnabled(true);

        Assert.True(app.StartGatheringActivity(party.Id, PartyActionType.CutWood, null));
        app.Update(2);

        var inventory = party.Leader!.Inventory;
        Assert.Equal((1, 1), (inventory.GetQuantity(DeadmansAsh.Id, 10), inventory.GetQuantity(HardPictus.Id, 9)));
        Assert.Contains(app.ActivityHistory.EntriesWithRolls,
            entry => entry.Roll is { Kind: RollKind.MaterialSelection, Value: 2, Max: 2, Subject: "Deadman's Ash" });
    }

    [Fact]
    public void Fishing_needs_a_terrain_that_allows_it()
    {
        var world = CreateWorld(hazard: 1, fishingPositions: [Ground]);
        var (app, party) = CreateApplication(world, 100);

        Assert.True(app.StartGatheringActivity(party.Id, PartyActionType.Fish, null));
        app.Update(1);
        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(YoungZambara.Id, YoungZambara.Level));

        app.StopActivity(party.Id);
        party.Position = new TilePosition(1, 0);
        Assert.False(app.StartGatheringActivity(party.Id, PartyActionType.Fish, null));
    }

    [Fact]
    public void Herbs_grow_only_on_the_terrains_they_list()
    {
        var world = CreateWorld(hazard: 1, forestPositions: [Ground]);
        var (app, party) = CreateApplication(world, 100);

        Assert.Equal([WildFern], world.GetHazardMaterials(Ground, PartyActionType.GatherHerbs));
        Assert.Empty(world.GetHazardMaterials(new TilePosition(1, 0), PartyActionType.GatherHerbs));
        Assert.True(app.StartGatheringActivity(party.Id, PartyActionType.GatherHerbs, null));
        app.Update(1);
        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(WildFern.Id, WildFern.Level));
    }

    [Fact]
    public void Prospecting_needs_a_terrain_that_allows_it_and_a_gem_up_to_the_hazard_level()
    {
        var (lowApp, lowParty) = CreateApplication(CreateWorld(hazard: 1, prospectingPositions: [Ground]));
        Assert.False(lowApp.StartGatheringActivity(lowParty.Id, PartyActionType.Prospect, null));

        var world = CreateWorld(hazard: 2, prospectingPositions: [Ground]);
        Assert.Equal([IceQuartz], world.GetHazardMaterials(Ground, PartyActionType.Prospect));
        Assert.Empty(world.GetHazardMaterials(new TilePosition(1, 0), PartyActionType.Prospect));
    }

    [Theory]
    [InlineData(SkillType.Fishing, AttributeType.Intuition, PartyActionType.Fish)]
    [InlineData(SkillType.Gathering, AttributeType.Wisdom, PartyActionType.GatherHerbs)]
    [InlineData(SkillType.Prospecting, AttributeType.Wisdom, PartyActionType.Prospect)]
    public void Each_gathering_action_tests_its_skill_with_its_attribute(SkillType skill, AttributeType attribute, PartyActionType action)
    {
        Assert.Equal(skill, GatheringAction.For(action).Skill);
        Assert.Equal(attribute, SkillTestConfig.Default.GetAttribute(skill));
    }

    private static (int Level, int Percentage)[] Chances(GatheringTable table) =>
        table.Chances.Select(chance => (chance.Level, chance.Percentage)).ToArray();

    private static WorldState CreateWorld(int hazard, IReadOnlyCollection<TilePosition>? forestPositions = null,
        IReadOnlyCollection<TilePosition>? fishingPositions = null, IReadOnlyCollection<TilePosition>? prospectingPositions = null)
    {
        var source = TestObjectMother.CreateWorld(new SequenceRandomSource(), forestPositions: forestPositions,
            fishingPositions: fishingPositions, prospectingPositions: prospectingPositions);
        return new WorldState(source.Tiles,
            zoneOverrides: source.Tiles.ToDictionary(tile => tile.Position, tile => tile.Zone! with { Level = hazard }),
            hazardMaterials: Materials);
    }

    private static (GameApplication App, GameParty Party) CreateApplication(WorldState world, params int[] rolls)
    {
        var party = new GameParty("gatherers", Ground);
        party.AddMember(TestObjectMother.CreateCreature("Gatherer"));
        var app = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster,
            new SequenceRandomSource(rolls));
        return (app, party);
    }
}
