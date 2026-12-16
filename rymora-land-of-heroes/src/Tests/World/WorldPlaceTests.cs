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
    public void Safe_and_blocked_status_are_independent_from_the_terrain()
    {
        var haven = BaseTile with { Place = new PlaceDefinition("haven", "Haven", Origin, IsSafe: true) };
        var adjacent = BaseTile with { Position = new TilePosition(1, 0), IsBlocked = true };
        var world = new WorldState([haven, adjacent]);

        Assert.True(world.IsSafe(Origin));
        Assert.True(world.IsWalkable(Origin));
        Assert.False(world.IsWalkable(adjacent.Position));
        Assert.Empty(world.FindPath(Origin, adjacent.Position));
        Assert.Empty(world.GetEncounters(Origin));
    }

    [Fact]
    public void Travel_rolls_between_terrain_and_region_lists_that_differ()
    {
        var terrainEncounter = LocalEncounter with { Id = "terrain" };
        var regionEncounter = LocalEncounter with { Id = "region" };
        var tile = BaseTile with
        {
            TerrainEncounters = [terrainEncounter],
            Region = BaseTile.Region! with { Encounters = [regionEncounter] }
        };
        var world = new WorldState([tile], new SequenceRandomSource(10, 0, 11, 0));
        Assert.Equal(terrainEncounter, world.SelectRandomEncounter(Origin));
        Assert.Equal(regionEncounter, world.SelectRandomEncounter(Origin));
        Assert.Equal(new[] { regionEncounter, terrainEncounter }, world.GetEncounters(Origin));
    }

    [Fact]
    public void Travel_uses_whichever_of_region_and_terrain_has_encounters()
    {
        var terrainEncounter = LocalEncounter with { Id = "terrain" };
        var regionEncounter = LocalEncounter with { Id = "region" };
        var tile = BaseTile with
        {
            TerrainEncounters = [terrainEncounter],
            Region = BaseTile.Region! with { Encounters = [regionEncounter] }
        };

        var noTerrainList = new WorldState([tile with { TerrainEncounters = [] }], new SequenceRandomSource(0));
        Assert.Equal(regionEncounter, noTerrainList.SelectRandomEncounter(Origin));
        var noRegionList = new WorldState([tile with { Region = tile.Region! with { Encounters = [] } }], new SequenceRandomSource(0));
        Assert.Equal(terrainEncounter, noRegionList.SelectRandomEncounter(Origin));
        var noRegion = new WorldState([tile with { Region = null }], new SequenceRandomSource(0));
        Assert.Equal(terrainEncounter, noRegion.SelectRandomEncounter(Origin));
        var sameList = new WorldState([tile with { TerrainEncounters = [regionEncounter] }], new SequenceRandomSource(0));
        Assert.Equal(regionEncounter, sameList.SelectRandomEncounter(Origin));
        var nothing = new WorldState([tile with { TerrainEncounters = [], Region = tile.Region! with { Encounters = [] } }]);
        Assert.Null(nothing.SelectRandomEncounter(Origin));
    }

    [Fact]
    public void A_place_list_replaces_the_region_and_terrain_lists_when_traveling()
    {
        var tile = BaseTile with
        {
            TerrainEncounters = [LocalEncounter with { Id = "terrain" }],
            Region = BaseTile.Region! with { Encounters = [LocalEncounter with { Id = "region" }] },
            Place = new PlaceDefinition("place", "Place", Origin, Encounters: [LocalEncounter])
        };
        var world = new WorldState([tile], new SequenceRandomSource(0));

        Assert.Equal(LocalEncounter, world.SelectRandomEncounter(Origin));
        Assert.Equal(LocalEncounter, Assert.Single(world.GetEncounters(Origin, EncounterContext.Travel)));
    }

    [Fact]
    public void Exploration_only_happens_at_a_place()
    {
        var region = BaseTile.Region! with { Encounters = [LocalEncounter] };
        var outsidePlace = new WorldState([BaseTile with { Region = region }]);

        Assert.Empty(outsidePlace.GetEncounters(Origin, EncounterContext.Exploration));
    }

    [Fact]
    public void Exploring_a_place_without_encounters_uses_the_region_list()
    {
        var regionEncounter = LocalEncounter with { Id = "region" };
        var region = BaseTile.Region! with { Encounters = [regionEncounter] };
        var withoutList = new WorldState([BaseTile with
        {
            Region = region, Place = new PlaceDefinition("empty", "Empty", Origin)
        }], new SequenceRandomSource(0));
        var withoutRegion = new WorldState([BaseTile with
        {
            Region = null, TerrainEncounters = [], Place = new PlaceDefinition("empty", "Empty", Origin)
        }]);

        Assert.Equal(regionEncounter, Assert.Single(withoutList.GetEncounters(Origin, EncounterContext.Exploration)));
        Assert.Equal(regionEncounter, withoutList.SelectRandomEncounter(Origin, context: EncounterContext.Exploration));
        Assert.Empty(withoutRegion.GetEncounters(Origin, EncounterContext.Exploration));
    }

    [Fact]
    public void Exploring_a_place_in_a_region_without_a_list_uses_the_terrain_list_for_the_other_10_percent()
    {
        var placeEncounter = LocalEncounter with { Id = "place" };
        var terrainEncounter = LocalEncounter with { Id = "terrain" };
        var tile = BaseTile with
        {
            TerrainEncounters = [terrainEncounter],
            Region = BaseTile.Region! with { Encounters = [] },
            Place = new PlaceDefinition("clearing", "Clearing", Origin, Encounters: [placeEncounter])
        };
        var world = new WorldState([tile]);

        Assert.Equal([placeEncounter, terrainEncounter], world.GetEncounters(Origin, EncounterContext.Exploration));
    }

    [Fact]
    public void Travel_uses_the_tile_list_for_its_own_share_and_the_region_and_terrain_rule_for_the_rest()
    {
        var tileEncounter = LocalEncounter with { Id = "tile" };
        var regionEncounter = LocalEncounter with { Id = "region" };
        var tile = BaseTile with
        {
            TerrainEncounters = [],
            Region = BaseTile.Region! with { Encounters = [regionEncounter] },
            TileEncounters = [tileEncounter],
            TileEncounterShare = 30
        };
        var world = new WorldState([tile], new SequenceRandomSource(30, 0, 31, 0));
        var rolls = new List<RollResult>();

        Assert.Equal(tileEncounter, world.SelectRandomEncounter(Origin, rolls.Add));
        Assert.Equal(regionEncounter, world.SelectRandomEncounter(Origin));
        Assert.Equal("Tile", rolls.First(roll => roll.Kind == RollKind.EncounterSource).Subject);
        Assert.Equal(new[] { regionEncounter, tileEncounter }, world.GetEncounters(Origin));
    }

    [Fact]
    public void Travel_always_uses_the_tile_list_when_the_tile_has_no_region_or_terrain_list()
    {
        var tileEncounter = LocalEncounter with { Id = "tile" };
        var tile = BaseTile with
        {
            TerrainEncounters = [],
            Region = BaseTile.Region! with { Encounters = [] },
            TileEncounters = [tileEncounter],
            TileEncounterShare = 30
        };
        var world = new WorldState([tile], new SequenceRandomSource(0));

        Assert.Equal(tileEncounter, world.SelectRandomEncounter(Origin));
    }

    [Fact]
    public void A_place_always_wins_over_the_tile_list()
    {
        var tileEncounter = LocalEncounter with { Id = "tile" };
        var placeEncounter = LocalEncounter with { Id = "place" };
        var tile = BaseTile with
        {
            TileEncounters = [tileEncounter],
            TileEncounterShare = 100,
            Place = new PlaceDefinition("clearing", "Clearing", Origin, Encounters: [placeEncounter])
        };
        var world = new WorldState([tile], new SequenceRandomSource(0));

        Assert.Equal(placeEncounter, world.SelectRandomEncounter(Origin));
        Assert.DoesNotContain(tileEncounter, world.GetEncounters(Origin));
    }

    [Fact]
    public void Exploring_a_place_uses_its_list_90_percent_of_the_time_and_the_region_list_10_percent()
    {
        var placeEncounter = LocalEncounter with { Id = "place" };
        var regionEncounter = LocalEncounter with { Id = "region" };
        var tile = BaseTile with
        {
            TerrainEncounters = [LocalEncounter with { Id = "terrain" }],
            Region = BaseTile.Region! with { Encounters = [regionEncounter] },
            Place = new PlaceDefinition("clearing", "Clearing", Origin, Encounters: [placeEncounter])
        };
        var world = new WorldState([tile], new SequenceRandomSource(10, 0, 11, 0));
        var rolls = new List<RollResult>();

        Assert.Equal(regionEncounter, world.SelectRandomEncounter(Origin, rolls.Add, EncounterContext.Exploration));
        Assert.Equal(placeEncounter, world.SelectRandomEncounter(Origin, context: EncounterContext.Exploration));
        Assert.Equal("Region", rolls.First(roll => roll.Kind == RollKind.EncounterSource).Subject);
        Assert.Equal([placeEncounter, regionEncounter], world.GetEncounters(Origin, EncounterContext.Exploration));
    }

    [Fact]
    public void Exploring_a_place_outside_any_region_uses_the_terrain_list_10_percent_of_the_time()
    {
        var placeEncounter = LocalEncounter with { Id = "place" };
        var terrainEncounter = LocalEncounter with { Id = "terrain" };
        var tile = BaseTile with
        {
            Region = null,
            TerrainEncounters = [terrainEncounter],
            Place = new PlaceDefinition("clearing", "Clearing", Origin, Encounters: [placeEncounter])
        };
        var world = new WorldState([tile], new SequenceRandomSource(10, 0, 11, 0));
        var withoutList = new WorldState([tile with { Place = new PlaceDefinition("empty", "Empty", Origin) }]);

        Assert.Equal(terrainEncounter, world.SelectRandomEncounter(Origin, context: EncounterContext.Exploration));
        Assert.Equal(placeEncounter, world.SelectRandomEncounter(Origin, context: EncounterContext.Exploration));
        Assert.Equal(terrainEncounter, Assert.Single(withoutList.GetEncounters(Origin, EncounterContext.Exploration)));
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
                Encounters: [LocalEncounter])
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
    public void A_place_list_serves_traveling_and_exploring_for_lookup_probability_and_selection()
    {
        var place = new PlaceDefinition("clearing", "Clearing", Origin, Encounters: [LocalEncounter]);
        var world = new WorldState([BaseTile with { Region = null, TerrainEncounters = [], Place = place }], new SequenceRandomSource(1, 0));

        Assert.Equal(LocalEncounter, Assert.Single(world.GetEncounters(Origin)));
        Assert.Equal(LocalEncounter, Assert.Single(world.GetEncounters(Origin, EncounterContext.Travel)));
        Assert.Equal(LocalEncounter, Assert.Single(world.GetEncounters(Origin, EncounterContext.Exploration)));
        Assert.True(world.ShouldTriggerEncounter(Origin, 100, EncounterPolicy));
        Assert.Equal(LocalEncounter, world.SelectRandomEncounter(Origin));
    }

    [Fact]
    public void An_empty_place_list_is_treated_as_no_list()
    {
        var regionEncounter = LocalEncounter with { Id = "region" };
        var tile = BaseTile with { TerrainEncounters = [], Region = BaseTile.Region! with { Encounters = [regionEncounter] } };
        var place = new PlaceDefinition("clearing", "Clearing", Origin);
        var withoutList = new WorldState([tile with { Place = place }], new SequenceRandomSource(0, 1));
        var emptyList = new WorldState([tile with { Place = place with { Encounters = [] } }], new SequenceRandomSource(0, 1));

        Assert.Equal(regionEncounter, Assert.Single(withoutList.GetEncounters(Origin, EncounterContext.Travel)));
        Assert.Equal(regionEncounter, Assert.Single(emptyList.GetEncounters(Origin, EncounterContext.Travel)));
        Assert.Equal(regionEncounter, emptyList.SelectRandomEncounter(Origin));
        Assert.Equal(regionEncounter, Assert.Single(emptyList.GetEncounters(Origin, EncounterContext.Exploration)));
        Assert.True(emptyList.ShouldTriggerEncounter(Origin, 100, EncounterPolicy));
    }

    [Fact]
    public void Safe_place_rules_take_precedence_over_local_encounters()
    {
        var tile = BaseTile with
        {
            Place = new PlaceDefinition("haven", "Haven", Origin, IsSafe: true,
                Encounters: [LocalEncounter])
        };
        var world = new WorldState([tile], new SequenceRandomSource());

        Assert.Empty(world.GetEncounters(Origin));
        Assert.False(world.ShouldTriggerEncounter(Origin, 100, EncounterPolicy));
    }
}
