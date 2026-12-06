using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.World;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.World;

public sealed class EncounterWeightsTests
{
    private static readonly EncounterTemplate[] Encounters =
    [
        new("a", "A", []),
        new("b", "B", []),
        new("c", "C", [])
    ];

    [Fact]
    public void Distributes_the_remainder_and_selects_at_boundaries()
    {
        var chances = new Dictionary<string, double> { ["a"] = 80 };
        Assert.Equal(new double[] { 80, 10, 10 }, EncounterWeights.Resolve(Encounters, chances));
        var random = new SequenceRandomSource(800000, 800001, 900000, 900001);
        Assert.Equal("a", EncounterWeights.Select(Encounters, chances, random, null).Id);
        Assert.Equal("b", EncounterWeights.Select(Encounters, chances, random, null).Id);
        Assert.Equal("b", EncounterWeights.Select(Encounters, chances, random, null).Id);
        Assert.Equal("c", EncounterWeights.Select(Encounters, chances, random, null).Id);
    }

    [Fact]
    public void Rejects_invalid_and_incomplete_explicit_totals()
    {
        Assert.Throws<ArgumentException>(() => EncounterWeights.Resolve(Encounters, new Dictionary<string, double> { ["a"] = 101 }));
        Assert.Throws<ArgumentException>(() => EncounterWeights.Resolve(Encounters, new Dictionary<string, double> { ["a"] = 20, ["b"] = 20, ["c"] = 20 }));
        Assert.Throws<ArgumentException>(() => EncounterWeights.Resolve(Encounters, new Dictionary<string, double> { ["other"] = 10 }));
    }

    [Fact]
    public void World_uses_the_selected_source_percentages_for_terrain_region_and_place()
    {
        var position = new TilePosition(0, 0);
        var source = TestObjectMother.CreateWorld(new SequenceRandomSource());
        var baseTile = source.Tiles.Single(tile => tile.Position == position);
        var chances = new Dictionary<string, double> { ["a"] = 80 };
        var region = baseTile.Region! with
        {
            EncountersByTerrain = new Dictionary<TerrainType, EncounterTable>
            {
                [baseTile.Terrain.Type] = new EncounterTable(Encounters, []) { TravelChances = chances }
            }
        };
        var tile = baseTile with
        {
            Region = region,
            TerrainTravelEncounters = Encounters,
            TerrainTravelChances = new Dictionary<string, double> { ["a"] = 10 }
        };
        var world = new WorldState([tile], new SequenceRandomSource(1, 150000, 11, 150000));
        Assert.Equal("b", world.SelectRandomEncounter(position)!.Id);
        Assert.Equal("a", world.SelectRandomEncounter(position)!.Id);

        var place = new PlaceDefinition("place", "Place", position, ExplorationEncounters: Encounters)
        {
            ExplorationEncounterChances = chances
        };
        var placeWorld = new WorldState([tile with { Place = place }], new SequenceRandomSource(850000));
        Assert.Equal("b", placeWorld.SelectRandomEncounter(position, context: EncounterContext.Exploration)!.Id);
    }
}
