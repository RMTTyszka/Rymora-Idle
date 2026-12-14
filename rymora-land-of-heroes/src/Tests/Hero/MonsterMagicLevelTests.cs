using RymoraLandOfHeroes.Core.Configuration;

namespace RymoraLandOfHeroes.Core.Tests.Hero;

/// <summary>The default chances in hundredths of a percent: +2 up to 50, +1 up to 300, same up to 1000, -1 up to 2000, -2 up to 3500.</summary>
public sealed class MonsterMagicLevelTests
{
    private static readonly MonsterMagicLevelConfig Table = MonsterMagicLevelConfig.Default;

    [Theory]
    [InlineData(1, 12)]
    [InlineData(50, 12)]
    [InlineData(51, 11)]
    [InlineData(300, 11)]
    [InlineData(301, 10)]
    [InlineData(1000, 10)]
    [InlineData(1001, 9)]
    [InlineData(2000, 9)]
    [InlineData(2001, 8)]
    [InlineData(3500, 8)]
    [InlineData(3501, 1)]
    [InlineData(10_000, 1)]
    public void The_roll_picks_the_level_against_the_monster_level(int roll, int expectedLevel)
    {
        Assert.Equal(expectedLevel, Table.Roll(new FixedRandomSource(roll), monsterLevel: 10));
    }

    [Fact]
    public void A_low_level_monster_never_gets_an_item_below_level_one()
    {
        Assert.All(new[] { 1001, 2001, 3000 }, roll => Assert.Equal(1, Table.Roll(new FixedRandomSource(roll), monsterLevel: 1)));
    }

    [Fact]
    public void The_item_level_never_goes_above_the_maximum_of_twenty()
    {
        Assert.Equal(20, Table.Roll(new FixedRandomSource(1), monsterLevel: 100));
        Assert.Equal(20, Table.Roll(new FixedRandomSource(1), monsterLevel: 19));
        Assert.Equal(19, Table.Roll(new FixedRandomSource(301), monsterLevel: 19));
    }

    [Fact]
    public void A_maximum_below_one_is_invalid()
    {
        Assert.False(new MonsterMagicLevelConfig([new(0, 10)], MaxItemLevel: 0).IsValid());
    }

    [Fact]
    public void Chances_over_one_hundred_percent_are_invalid()
    {
        Assert.False(new MonsterMagicLevelConfig([new(0, 60), new(1, 50)]).IsValid());
        Assert.True(Table.IsValid());
    }
}
