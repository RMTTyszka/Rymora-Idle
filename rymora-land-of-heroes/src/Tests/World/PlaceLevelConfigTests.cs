using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;

namespace RymoraLandOfHeroes.Core.Tests.World;

public sealed class PlaceLevelConfigTests
{
    [Theory]
    [InlineData(1, 4)]
    [InlineData(18, 4)]
    [InlineData(19, 5)]
    [InlineData(46, 5)]
    [InlineData(47, 6)]
    [InlineData(100, 8)]
    public void The_victories_before_a_boss_follow_the_weights(int roll, int expected)
    {
        var rolls = new List<RollResult>();

        var victories = PlaceLevelConfig.Default.DrawVictoriesBeforeBoss(new SequenceRandomSource(roll), rolls.Add);

        Assert.Equal(expected, victories);
        var recorded = Assert.Single(rolls);
        Assert.Equal(RollKind.BossCountdown, recorded.Kind);
        Assert.Equal(100, recorded.Max);
    }

    [Fact]
    public void Five_victories_are_the_most_likely()
    {
        var weights = PlaceLevelConfig.Default.VictoriesBeforeBoss;

        Assert.Equal(5, weights.MaxBy(entry => entry.Value).Key);
        Assert.Equal([4, 5, 6, 7, 8], weights.Keys.Order());
    }
}
