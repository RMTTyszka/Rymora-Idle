using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.Core.Tests.World;

public sealed class WorldPlaceTests
{
    private static readonly TilePosition Origin = new(0, 0);
    private static readonly WorldTile BaseTile = TestObjectMother.CreateWorld(new SequenceRandomSource()).Tiles
        .Single(tile => tile.Position == Origin);
    private static readonly EncounterPolicy EncounterPolicy = new(EncounterModifierMode.None);
    private static readonly EncounterTemplate LocalEncounter = new("local", "Local encounter", []);

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Incomplete_map_cells_remain_walkable_without_encounters(bool missingRegion, bool missingZone)
    {
        var destination = new TilePosition(1, 0);
        var tile = BaseTile with
        {
            Position = destination,
            Region = missingRegion ? null : BaseTile.Region,
            Zone = missingZone ? null : BaseTile.Zone,
            Place = new PlaceDefinition("clearing", "Clearing", destination,
                TravelEncounters: [LocalEncounter], ExplorationEncounters: [LocalEncounter])
        };
        var world = new WorldState([BaseTile, tile], new SequenceRandomSource());

        Assert.True(world.IsWalkable(destination));
        Assert.Equal(destination, Assert.Single(world.FindPath(Origin, destination)));
        Assert.Empty(world.GetEncounters(destination));
        Assert.Equal(0, world.GetEncounterProbability(destination, 100, EncounterPolicy));
        Assert.False(world.ShouldTriggerEncounter(destination, 100, EncounterPolicy));
    }

    [Fact]
    public void Painted_zone_overrides_the_zone_layer_for_its_cell()
    {
        var painted = new ZoneData("cave", "Cave", 4, 12);
        var world = new WorldState([BaseTile], zoneOverrides: new Dictionary<TilePosition, ZoneData> { [Origin] = painted });

        Assert.Equal(painted, world.GetZone(Origin));
        Assert.Equal(4, world.GetLocationLevel(Origin));
        Assert.Equal(22, world.GetEncounterProbability(Origin, 10, EncounterPolicy));
    }

    [Fact]
    public void Explicit_place_level_still_takes_precedence_over_a_painted_zone()
    {
        var painted = new ZoneData("cave", "Cave", 4, 12);
        var tile = BaseTile with { Place = new PlaceDefinition("mine", "Mine", Origin, Level: 7) };
        var world = new WorldState([tile], zoneOverrides: new Dictionary<TilePosition, ZoneData> { [Origin] = painted });

        Assert.Equal(painted, world.GetZone(Origin));
        Assert.Equal(7, world.GetLocationLevel(Origin));
    }

    [Fact]
    public void Painted_zone_cannot_reference_a_missing_map_cell()
    {
        var painted = new ZoneData("cave", "Cave", 4, 12);
        Assert.Throws<ArgumentException>(() => new WorldState([BaseTile],
            zoneOverrides: new Dictionary<TilePosition, ZoneData> { [new TilePosition(99, 99)] = painted }));
    }

    [Fact]
    public void Place_level_overrides_zone_level_and_older_places_inherit_the_zone()
    {
        var tile = BaseTile with { Zone = BaseTile.Zone! with { Level = 3 } };
        var inherited = new WorldState([tile with { Place = new PlaceDefinition("mine", "Mine", Origin) }]);
        var custom = new WorldState([tile with { Place = new PlaceDefinition("mine", "Mine", Origin, Level: 5) }]);

        Assert.Equal(3, inherited.GetLocationLevel(Origin));
        Assert.Equal(5, custom.GetLocationLevel(Origin));
    }

    [Fact]
    public void Local_materials_keep_order_and_distinguish_disabled_from_inherited()
    {
        MaterialItem[] mining = [new("Copper", 1, 2), new("Iron", 1, 3)];
        var place = new PlaceDefinition("quarry", "Quarry", Origin, MiningMaterials: mining, WoodcuttingMaterials: []);
        var inherited = new WorldState([BaseTile]);
        var overridden = new WorldState([BaseTile with { Place = place }]);

        Assert.Null(inherited.GetGatheringMaterials(Origin, PartyActionType.Mine));
        Assert.Equal(mining, overridden.GetGatheringMaterials(Origin, PartyActionType.Mine));
        Assert.Empty(overridden.GetGatheringMaterials(Origin, PartyActionType.CutWood)!);
    }

    [Fact]
    public void Per_action_terrain_materials_apply_only_when_the_place_inherits()
    {
        var iron = new MaterialItem("Iron", 1, 3);
        var copper = new MaterialItem("Copper", 1, 2);
        var tile = BaseTile with { TerrainMiningMaterials = [iron], TerrainWoodcuttingMaterials = [] };
        var place = new PlaceDefinition("quarry", "Quarry", Origin);
        var inherited = new WorldState([tile with { Place = place }]);
        var overridden = new WorldState([tile with { Place = place with { MiningMaterials = [copper] } }]);
        var disabled = new WorldState([tile with { Place = place with { MiningMaterials = [] } }]);

        Assert.Equal(iron, Assert.Single(inherited.GetGatheringMaterials(Origin, PartyActionType.Mine)!));
        Assert.Empty(inherited.GetGatheringMaterials(Origin, PartyActionType.CutWood)!);
        Assert.Equal(copper, Assert.Single(overridden.GetGatheringMaterials(Origin, PartyActionType.Mine)!));
        Assert.Empty(disabled.GetGatheringMaterials(Origin, PartyActionType.Mine)!);
    }

    [Fact]
    public void Local_encounters_replace_the_region_for_lookup_probability_and_selection()
    {
        var exploration = LocalEncounter with { Id = "exploration" };
        var place = new PlaceDefinition("clearing", "Clearing", Origin,
            TravelEncounters: [LocalEncounter], ExplorationEncounters: [exploration]);
        var world = new WorldState([BaseTile with { Place = place }], new SequenceRandomSource(1, 0));

        Assert.Equal(new[] { LocalEncounter, exploration }, world.GetEncounters(Origin));
        Assert.Equal(LocalEncounter, Assert.Single(world.GetEncounters(Origin, EncounterContext.Travel)));
        Assert.Equal(exploration, Assert.Single(world.GetEncounters(Origin, EncounterContext.Exploration)));
        Assert.True(world.ShouldTriggerEncounter(Origin, 100, EncounterPolicy));
        Assert.Equal(LocalEncounter, world.SelectRandomEncounter(Origin));
    }

    [Fact]
    public void Empty_local_travel_list_disables_it_and_exploration_can_still_inherit()
    {
        var tile = BaseTile with
        {
            Region = BaseTile.Region! with
            {
                EncountersByTerrain = new Dictionary<TerrainType, EncounterTable>
                {
                    [BaseTile.Terrain.Type] = new([LocalEncounter], [LocalEncounter])
                }
            }
        };
        var place = new PlaceDefinition("clearing", "Clearing", Origin);
        var inherited = new WorldState([tile with { Place = place }]);
        var overridden = new WorldState([tile with { Place = place with { TravelEncounters = [] } }], new SequenceRandomSource());

        Assert.Equal(LocalEncounter, Assert.Single(inherited.GetEncounters(Origin)));
        Assert.Equal(LocalEncounter, Assert.Single(inherited.GetEncounters(Origin, EncounterContext.Travel)));
        Assert.Empty(overridden.GetEncounters(Origin, EncounterContext.Travel));
        Assert.Equal(LocalEncounter, Assert.Single(overridden.GetEncounters(Origin, EncounterContext.Exploration)));
        Assert.False(overridden.ShouldTriggerEncounter(Origin, 100, EncounterPolicy));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void City_and_safe_region_rules_take_precedence_over_local_encounters(bool city, bool safe)
    {
        var tile = BaseTile with
        {
            Terrain = BaseTile.Terrain with { IsCity = city },
            Region = BaseTile.Region! with { IsSafeSpot = safe },
            Place = new PlaceDefinition("haven", "Haven", Origin,
                TravelEncounters: [LocalEncounter], ExplorationEncounters: [LocalEncounter])
        };
        var world = new WorldState([tile], new SequenceRandomSource());

        Assert.Empty(world.GetEncounters(Origin));
        Assert.False(world.ShouldTriggerEncounter(Origin, 100, EncounterPolicy));
    }
}
