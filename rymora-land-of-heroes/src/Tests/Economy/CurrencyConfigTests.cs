using RymoraLandOfHeroes.Core.Economy;

namespace RymoraLandOfHeroes.Core.Tests.Economy;

public sealed class CurrencyConfigTests
{
    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(99, 0, 0, 99)]
    [InlineData(100, 0, 1, 0)]
    [InlineData(10_000, 1, 0, 0)]
    [InlineData(1_234_567, 123, 45, 67)]
    public void Copper_splits_into_gold_silver_and_copper(long copper, long gold, long silver, long rest)
    {
        Assert.Equal(new CoinAmount(gold, silver, rest), CurrencyConfig.Default.Split(copper));
    }

    [Theory]
    [InlineData(1, 100)]
    [InlineData(100, 1)]
    public void Each_coin_must_be_worth_more_than_one_of_the_coin_below(int copperPerSilver, int silverPerGold)
    {
        Assert.False(new CurrencyConfig(copperPerSilver, silverPerGold).IsValid());
    }
}
