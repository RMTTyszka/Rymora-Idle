using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.Core.Tests.World;

public sealed class EncounterCreatureDrawTests
{
    private static readonly CreatureTemplate Goblin = new("Goblin", new SpriteReference("goblin"));
    private static readonly CreatureTemplate Wolf = new("Wolf", new SpriteReference("wolf"));
    private static readonly CreatureTemplate Troll = new("Troll", new SpriteReference("troll"));
    private static readonly EncounterTemplate Band = new("band", "Band", [Goblin, Wolf, Troll]);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(94, 1)]
    [InlineData(95, 2)]
    [InlineData(99, 2)]
    [InlineData(100, 3)]
    public void The_roll_decides_how_many_creatures_come_out(int roll, int expected)
    {
        var random = new SequenceRandomSource(roll, 0, 0);

        var drawn = EncounterCreatureDraw.Draw(Band, random, null);

        Assert.Equal(expected, drawn.Monsters.Count);
        Assert.Equal(Band.Id, drawn.Id);
    }

    [Fact]
    public void Creatures_are_picked_without_repeating_a_slot_and_keep_their_order()
    {
        var random = new SequenceRandomSource(95, 2, 0);

        var drawn = EncounterCreatureDraw.Draw(Band, random, null);

        Assert.Equal(new[] { Goblin, Troll }, drawn.Monsters);
    }

    [Fact]
    public void An_encounter_with_a_repeated_creature_can_bring_it_twice()
    {
        var pair = Band with { Monsters = [Goblin, Goblin, Wolf] };
        var random = new SequenceRandomSource(95, 0, 0);

        var drawn = EncounterCreatureDraw.Draw(pair, random, null);

        Assert.Equal(new[] { Goblin, Goblin }, drawn.Monsters);
    }

    [Fact]
    public void A_draw_larger_than_the_encounter_brings_every_creature_it_has()
    {
        var lone = Band with { Monsters = [Goblin] };
        var random = new SequenceRandomSource(97);

        var drawn = EncounterCreatureDraw.Draw(lone, random, null);

        Assert.Equal(new[] { Goblin }, drawn.Monsters);
    }

    [Fact]
    public void The_amount_roll_is_recorded()
    {
        var rolls = new List<RollResult>();

        EncounterCreatureDraw.Draw(Band, new SequenceRandomSource(100), rolls.Add);

        var roll = Assert.Single(rolls);
        Assert.Equal(RollKind.EncounterCreatures, roll.Kind);
        Assert.Equal(100, roll.Value);
        Assert.Equal("3 of 3", roll.Subject);
    }
}
