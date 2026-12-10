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
    private static readonly GatheringChances Chances = GatheringChances.Default;
    private static readonly TilePosition Ground = new(0, 0);
    private static readonly MaterialItem DireOak = new("Dire Oak", 1, 4, "dire-oak", MaterialKind.Wood);
    private static readonly MaterialItem HardPictus = new("Hard Pictus", 9, 4, "hard-pictus", MaterialKind.Wood);
    private static readonly MaterialItem BurningOak = new("Burning Oak", 10, 4, "burning-oak", MaterialKind.Wood);
    private static readonly MaterialItem DeadmansAsh = new("Deadman's Ash", 10, 4, "deadmans-ash", MaterialKind.Wood);
    private static readonly MaterialItem YoungZambara = new("Young Zambara", 1, 1, "young-zambara", MaterialKind.Fish);
    private static readonly MaterialItem WildFern = new("Wild Fern", 0, 0.5f, "wild-fern", MaterialKind.Herb);
    private static readonly MaterialItem MoonBloom = new("Moon Bloom", 0, 0.5f, "moon-bloom", MaterialKind.Herb, IsRare: true);
    private static readonly MaterialItem SunLeaf = new("Sun Leaf", 0, 0.5f, "sun-leaf", MaterialKind.Herb);
    private static readonly MaterialItem IceQuartz = new("Ice Quartz", 2, 0.5f, "ice-quartz", MaterialKind.Gem);

    private static readonly Dictionary<PartyActionType, HazardMaterials> Materials = new()
    {
        [PartyActionType.CutWood] = HazardMaterials.Everywhere([DireOak, HardPictus, BurningOak, DeadmansAsh], Chances),
        [PartyActionType.Fish] = HazardMaterials.Everywhere([YoungZambara], Chances),
        [PartyActionType.GatherHerbs] = HazardMaterials.ByTerrainAtHazardLevel(
            new Dictionary<TerrainType, IReadOnlyList<MaterialItem>> { [TerrainType.Forest] = [WildFern, SunLeaf, MoonBloom] }, Chances),
        [PartyActionType.Prospect] = HazardMaterials.Everywhere([IceQuartz], Chances)
    };

    [Fact]
    public void A_hazard_level_spreads_its_chances_over_the_three_highest_material_levels_it_reaches()
    {
        var woods = Materials[PartyActionType.CutWood];

        Assert.Equal([(1, 100)], Percentages(woods.GetTable(TerrainType.Forest, 8)!));
        Assert.Equal([(1, 90), (9, 10)], Percentages(woods.GetTable(TerrainType.Forest, 9)!));
        Assert.Equal([(1, 30), (9, 60), (10, 10)], Percentages(woods.GetTable(TerrainType.Forest, 20)!));
        Assert.Null(Materials[PartyActionType.Prospect].GetTable(TerrainType.Mountain, 1));
    }

    [Fact]
    public void A_rare_material_takes_its_chance_from_the_newest_level_for_the_hazard_levels_up_to_its_own()
    {
        var iron = new MaterialItem("Iron", 1, 3, Kind: MaterialKind.Ore);
        var bronze = new MaterialItem("Bronze", 2, 3, Kind: MaterialKind.Ore);
        var copper = new MaterialItem("Copper", 3, 3, Kind: MaterialKind.Ore);
        var silver = new MaterialItem("Silver", 4, 3, Kind: MaterialKind.Ore);
        var rareI = new MaterialItem("Rare Ore I", 2, 3, Kind: MaterialKind.Ore, IsRare: true);
        var rareII = new MaterialItem("Rare Ore II", 4, 3, Kind: MaterialKind.Ore, IsRare: true);
        var ores = HazardMaterials.Everywhere([iron, bronze, copper, silver, rareI, rareII], Chances);

        Assert.Equal([(1, 99), (2, 1)], Percentages(ores.GetTable(TerrainType.Mine, 1)!));
        Assert.Equal([(1, 90), (2, 9), (2, 1)], Percentages(ores.GetTable(TerrainType.Mine, 2)!));
        Assert.Equal([(1, 30), (2, 60), (3, 9), (4, 1)], Percentages(ores.GetTable(TerrainType.Mine, 3)!));
        Assert.Equal([rareII], ores.GetTable(TerrainType.Mine, 4)!.Chances.Single(chance => chance.IsRare).Materials);
    }

    [Fact]
    public void Past_the_last_rare_level_the_newest_level_keeps_its_whole_chance()
    {
        var iron = new MaterialItem("Iron", 1, 3, Kind: MaterialKind.Ore);
        var bronze = new MaterialItem("Bronze", 2, 3, Kind: MaterialKind.Ore);
        var rare = new MaterialItem("Rare Ore I", 1, 3, Kind: MaterialKind.Ore, IsRare: true);

        var table = HazardMaterials.Everywhere([iron, bronze, rare], Chances).GetTable(TerrainType.Mine, 2)!;

        Assert.Equal([(1, 90), (2, 10)], Percentages(table));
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
    public void The_material_of_a_cycle_is_known_while_the_cycle_is_still_filling()
    {
        var world = CreateWorld(hazard: 10, forestPositions: [Ground]);
        var (app, party) = CreateApplication(world, 95, 2, 100, 31, 100);

        Assert.True(app.StartGatheringActivity(party.Id, PartyActionType.CutWood, null));
        app.Update(0.5f);

        Assert.Equal(DeadmansAsh, party.ActionQueue.Current!.CurrentMaterial);
        Assert.Equal(0, party.Leader!.Inventory.GetQuantity(DeadmansAsh.Id, 10));

        app.Update(0.5f);

        Assert.Equal(1, party.Leader.Inventory.GetQuantity(DeadmansAsh.Id, 10));
        Assert.Null(party.ActionQueue.Current!.CurrentMaterial);
    }

    [Fact]
    public void A_failed_collection_gets_a_second_chance_with_the_material_rolled_again()
    {
        var world = CreateWorld(hazard: 10, forestPositions: [Ground]);
        var (app, party) = CreateApplication(world, HardToCollect, 95, 1, 1, 31, 100);

        Assert.True(app.StartGatheringActivity(party.Id, PartyActionType.CutWood, null));
        app.Update(1);

        var inventory = party.Leader!.Inventory;
        Assert.Equal((0, 1), (inventory.GetQuantity(BurningOak.Id, 10), inventory.GetQuantity(HardPictus.Id, 9)));
        Assert.Equal(1, party.ActionQueue.Current!.ExecutedCount);
    }

    [Fact]
    public void Nothing_is_collected_when_both_chances_fail()
    {
        var world = CreateWorld(hazard: 10, forestPositions: [Ground]);
        var (app, party) = CreateApplication(world, HardToCollect, 95, 1, 1, 31, 1);

        Assert.True(app.StartGatheringActivity(party.Id, PartyActionType.CutWood, null));
        app.Update(1);

        Assert.Empty(party.Leader!.Inventory.Items);
        Assert.Equal(1, party.ActionQueue.Current!.ExecutedCount);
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
        var (app, party) = CreateApplication(world, 50, 2, 100);

        Assert.Equal([SunLeaf with { Level = 1 }, WildFern with { Level = 1 }, MoonBloom with { Level = 1 }], world.GetHazardMaterials(Ground, PartyActionType.GatherHerbs));
        Assert.Empty(world.GetHazardMaterials(new TilePosition(1, 0), PartyActionType.GatherHerbs));
        Assert.True(app.StartGatheringActivity(party.Id, PartyActionType.GatherHerbs, null));
        app.Update(1);
        Assert.Equal((1, 0), (party.Leader!.Inventory.GetQuantity(WildFern.Id, 1), party.Leader.Inventory.GetQuantity(SunLeaf.Id, 1)));
    }

    [Fact]
    public void Herbs_take_the_three_levels_the_hazard_reaches_and_any_herb_of_the_terrain_can_come_out_at_each()
    {
        var herbs = Materials[PartyActionType.GatherHerbs];

        Assert.Equal([(1, 99), (1, 1)], Percentages(herbs.GetTable(TerrainType.Forest, 1)!));
        Assert.Equal([(1, 90), (2, 9), (2, 1)], Percentages(herbs.GetTable(TerrainType.Forest, 2)!));
        Assert.Equal([(18, 30), (19, 60), (20, 9), (20, 1)], Percentages(herbs.GetTable(TerrainType.Forest, 20)!));
        Assert.All(herbs.GetTable(TerrainType.Forest, 7)!.Chances.Where(chance => !chance.IsRare), chance =>
            Assert.Equal(["Sun Leaf", "Wild Fern"], chance.Materials.Select(material => material.Name)));
        Assert.Null(herbs.GetTable(TerrainType.Mountain, 7));
    }

    [Fact]
    public void A_herb_is_collected_at_the_level_the_hazard_rolls_and_the_history_tells_that_level()
    {
        var world = CreateWorld(hazard: 5, forestPositions: [Ground]);
        var (app, party) = CreateApplication(world, 50, 2, 100);

        Assert.True(app.StartGatheringActivity(party.Id, PartyActionType.GatherHerbs, null));
        app.Update(1);

        var inventory = party.Leader!.Inventory;
        Assert.Equal(1, inventory.GetQuantity(WildFern.Id, 4));
        Assert.Equal(0, inventory.GetQuantity(WildFern.Id, 0));
        Assert.Contains(app.ActivityHistory.Entries,
            entry => entry is { Kind: ActivityEventKind.ItemGathered, Subject: "Wild Fern", Level: 4, Quantity: 1 });
    }

    [Fact]
    public void The_rare_herb_of_a_terrain_is_collected_at_the_hazard_level_taking_its_chance_from_the_newest_level()
    {
        var table = Materials[PartyActionType.GatherHerbs].GetTable(TerrainType.Forest, 5)!;

        var rare = Assert.Single(table.Chances, chance => chance.IsRare);
        Assert.Equal([MoonBloom with { Level = 5 }], rare.Materials);
        Assert.Equal(1, rare.Percentage);
    }

    [Fact]
    public void Several_rare_herbs_on_a_terrain_share_the_rare_chance_evenly()
    {
        var herbs = HazardMaterials.ByTerrainAtHazardLevel(new Dictionary<TerrainType, IReadOnlyList<MaterialItem>>
        {
            [TerrainType.Forest] = [WildFern, MoonBloom, MoonBloom with { Name = "Night Petal", Id = "night-petal" }]
        }, Chances);

        var rare = Assert.Single(herbs.GetTable(TerrainType.Forest, 3)!.Chances, chance => chance.IsRare);

        Assert.Equal(["Moon Bloom", "Night Petal"], rare.Materials.Select(material => material.Name));
    }

    [Fact]
    public void A_terrain_with_only_rare_herbs_gives_nothing()
    {
        var herbs = HazardMaterials.ByTerrainAtHazardLevel(
            new Dictionary<TerrainType, IReadOnlyList<MaterialItem>> { [TerrainType.Forest] = [MoonBloom] }, Chances);

        Assert.Null(herbs.GetTable(TerrainType.Forest, 5));
    }

    [Fact]
    public void A_rare_herb_is_collected_at_the_hazard_level_when_its_chance_is_rolled()
    {
        var world = CreateWorld(hazard: 5, forestPositions: [Ground]);
        var (app, party) = CreateApplication(world, 100, 100);

        Assert.True(app.StartGatheringActivity(party.Id, PartyActionType.GatherHerbs, null));
        app.Update(1);

        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(MoonBloom.Id, 5));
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

    private static (int Level, int Percentage)[] Percentages(GatheringTable table) =>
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

    private static (GameApplication App, GameParty Party) CreateApplication(WorldState world, params int[] rolls) =>
        CreateApplication(world, TestObjectMother.EffortlessSkillTests, rolls);

    /// <summary>Only a roll of 100 passes a collection test.</summary>
    private static readonly SkillTestConfig HardToCollect = TestObjectMother.EffortlessSkillTests with
    {
        GatheringAndCrafting = TestObjectMother.EffortlessSkillTests.GatheringAndCrafting with { BaseDifficulty = 100 }
    };

    private static (GameApplication App, GameParty Party) CreateApplication(WorldState world, SkillTestConfig skillTests, params int[] rolls)
    {
        var party = new GameParty("gatherers", Ground);
        party.AddMember(TestObjectMother.CreateCreature("Gatherer"));
        var app = new GameApplication(world, [party], TestObjectMother.CreateGameConfig() with { SkillTests = skillTests },
            TestObjectMother.CreateMonster, new SequenceRandomSource(rolls));
        return (app, party);
    }
}
