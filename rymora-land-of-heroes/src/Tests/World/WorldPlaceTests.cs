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

    [Fact]
    public void City_and_blocked_status_are_independent_from_the_terrain()
    {
        var city = BaseTile with { Place = new PlaceDefinition("city", "City", Origin, IsCity: true) };
        var adjacent = BaseTile with { Position = new TilePosition(1, 0), IsBlocked = true };
        var world = new WorldState([city, adjacent]);

        Assert.True(world.IsCity(Origin));
        Assert.True(world.IsWalkable(Origin));
        Assert.False(world.IsWalkable(adjacent.Position));
        Assert.Empty(world.FindPath(Origin, adjacent.Position));
        Assert.Empty(world.GetEncounters(Origin));
    }

    [Fact]
    public void Travel_rolls_between_terrain_and_region_without_replacing_an_empty_result()
    {
        var terrainEncounter = LocalEncounter with { Id = "terrain" };
        var regionEncounter = LocalEncounter with { Id = "region" };
        var tile = BaseTile with
        {
            TerrainTravelEncounters = [terrainEncounter],
            Region = BaseTile.Region! with
            {
                EncountersByTerrain = new Dictionary<TerrainType, EncounterTable>
                {
                    [BaseTile.Terrain.Type] = new([regionEncounter], [])
                }
            }
        };
        var world = new WorldState([tile], new SequenceRandomSource(10, 0, 11, 0));
        Assert.Equal(terrainEncounter, world.SelectRandomEncounter(Origin));
        Assert.Equal(regionEncounter, world.SelectRandomEncounter(Origin));

        var noDefault = new WorldState([tile with { TerrainTravelEncounters = [] }], new SequenceRandomSource(1));
        Assert.Null(noDefault.SelectRandomEncounter(Origin));
        var noRegionEncounters = new WorldState([tile with
        {
            Region = tile.Region! with
            {
                EncountersByTerrain = new Dictionary<TerrainType, EncounterTable>
                {
                    [tile.Terrain.Type] = new([], [])
                }
            }
        }], new SequenceRandomSource(11));
        Assert.Null(noRegionEncounters.SelectRandomEncounter(Origin));
        var noRegion = new WorldState([tile with { Region = null }], new SequenceRandomSource(0));
        Assert.Equal(terrainEncounter, noRegion.SelectRandomEncounter(Origin));
        var inherit = new WorldState([tile with
        {
            Region = tile.Region! with { EncountersByTerrain = new Dictionary<TerrainType, EncounterTable>() }
        }], new SequenceRandomSource(0));
        Assert.Equal(terrainEncounter, inherit.SelectRandomEncounter(Origin));
        var placePriority = new WorldState([tile with
        {
            Place = new PlaceDefinition("place", "Place", Origin, TravelEncounters: [LocalEncounter])
        }], new SequenceRandomSource(0));
        Assert.Equal(LocalEncounter, placePriority.SelectRandomEncounter(Origin));
    }

    [Fact]
    public void Exploration_uses_only_the_encounters_registered_on_a_place()
    {
        var region = BaseTile.Region! with
        {
            EncountersByTerrain = new Dictionary<TerrainType, EncounterTable>
            {
                [BaseTile.Terrain.Type] = new([LocalEncounter], [LocalEncounter])
            }
        };
        var outsidePlace = new WorldState([BaseTile with { Region = region }]);
        var emptyPlace = new WorldState([BaseTile with
        {
            Region = region, Place = new PlaceDefinition("empty", "Empty", Origin)
        }]);
        var placeEncounter = LocalEncounter with { Id = "place" };
        var populatedPlace = new WorldState([BaseTile with
        {
            Region = region, Place = new PlaceDefinition("populated", "Populated", Origin,
                ExplorationEncounters: [placeEncounter])
        }]);

        Assert.Empty(outsidePlace.GetEncounters(Origin, EncounterContext.Exploration));
        Assert.Empty(emptyPlace.GetEncounters(Origin, EncounterContext.Exploration));
        Assert.Equal(placeEncounter, Assert.Single(populatedPlace.GetEncounters(Origin, EncounterContext.Exploration)));
    }

    [Theory]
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
    public void Empty_local_travel_list_disables_it_and_exploration_requires_place_encounters()
    {
        var tile = BaseTile with
        {
            TerrainTravelEncounters = [LocalEncounter],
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
        Assert.Empty(overridden.GetEncounters(Origin, EncounterContext.Exploration));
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
