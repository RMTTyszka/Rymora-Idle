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
    private static readonly TilePosition Ground = new(0, 0);
    private static readonly MaterialItem DireOak = new("Dire Oak", 1, 4, "dire-oak", MaterialKind.Wood);
    private static readonly MaterialItem BurningOak = new("Burning Oak", 10, 4, "burning-oak", MaterialKind.Wood);
    private static readonly MaterialItem DeadmansAsh = new("Deadman's Ash", 10, 4, "deadmans-ash", MaterialKind.Wood);
    private static readonly MaterialItem YoungZambara = new("Young Zambara", 1, 1, "young-zambara", MaterialKind.Fish);

    private static readonly Dictionary<PartyActionType, HazardMaterials> Materials = new()
    {
        [PartyActionType.CutWood] = new HazardMaterials([DireOak, BurningOak, DeadmansAsh]),
        [PartyActionType.Fish] = new HazardMaterials([YoungZambara])
    };

    [Fact]
    public void Woodcutting_rolls_between_the_woods_of_the_tile_hazard()
    {
        var source = TestObjectMother.CreateWorld(new SequenceRandomSource(), forestPositions: [Ground], hazardMaterials: Materials);
        var world = new WorldState(source.Tiles,
            zoneOverrides: new Dictionary<TilePosition, ZoneData> { [Ground] = source.GetZone(Ground)! with { Level = 10 } },
            hazardMaterials: Materials);
        var (app, party) = CreateApplication(world, 2, 100, 1, 100);
        app.SetAdvancedHistoryEnabled(true);

        Assert.Equal([BurningOak, DeadmansAsh], world.GetHazardMaterials(Ground, PartyActionType.CutWood));
        Assert.True(app.StartGatheringActivity(party.Id, PartyActionType.CutWood, null));
        app.Update(2);

        var inventory = party.Leader!.Inventory;
        Assert.Equal((1, 1), (inventory.GetQuantity(BurningOak.Id, 10), inventory.GetQuantity(DeadmansAsh.Id, 10)));
        Assert.Contains(app.ActivityHistory.EntriesWithRolls,
            entry => entry.Roll is { Kind: RollKind.MaterialSelection, Value: 2, Max: 2, Subject: "Deadman's Ash" });
    }

    [Fact]
    public void Fishing_needs_a_terrain_that_allows_it_and_collects_the_fish_of_the_tile_hazard()
    {
        var world = TestObjectMother.CreateWorld(new SequenceRandomSource(), fishingPositions: [Ground], hazardMaterials: Materials);
        var (app, party) = CreateApplication(world, 100);

        Assert.True(app.StartGatheringActivity(party.Id, PartyActionType.Fish, null));
        app.Update(1);
        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(YoungZambara.Id, YoungZambara.Level));

        app.StopActivity(party.Id);
        party.Position = new TilePosition(1, 0);
        Assert.False(app.StartGatheringActivity(party.Id, PartyActionType.Fish, null));
    }

    [Fact]
    public void Fishing_tests_the_fishing_skill_with_intuition()
    {
        Assert.Equal(SkillType.Fishing, GatheringAction.For(PartyActionType.Fish).Skill);
        Assert.Equal(AttributeType.Intuition, SkillTestConfig.Default.GetAttribute(SkillType.Fishing));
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
