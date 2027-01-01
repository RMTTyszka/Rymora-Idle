using RymoraLandOfHeroes.Core.Economy;

namespace RymoraLandOfHeroes.Core.Tests.Economy;

public sealed class CurrencyConfigTests
{
    [Theory]
    [InlineData(0, 0, 0, 0, 0)]
    [InlineData(99, 0, 0, 0, 99)]
    [InlineData(100, 0, 0, 1, 0)]
    [InlineData(10_000, 0, 1, 0, 0)]
    [InlineData(1_000_000, 1, 0, 0, 0)]
    [InlineData(123_456_789, 123, 45, 67, 89)]
    public void Copper_splits_into_platinum_gold_silver_and_copper(long copper, long platinum, long gold, long silver, long rest)
    {
        Assert.Equal(new CoinAmount(platinum, gold, silver, rest), CurrencyConfig.Default.Split(copper));
    }

    [Theory]
    [InlineData(0, "0 copper")]
    [InlineData(99, "99 copper")]
    [InlineData(100, "1 silver")]
    [InlineData(150, "1 silver 50 copper")]
    [InlineData(10_000, "1 gold")]
    [InlineData(1_000_000, "1 platinum")]
    [InlineData(1_234_567, "1 platinum 23 gold 45 silver 67 copper")]
    [InlineData(123_456_789, "123 platinum 45 gold 67 silver 89 copper")]
    public void Every_100_of_a_coin_count_as_1_of_the_next_when_an_amount_is_written(long copper, string text)
    {
        Assert.Equal(text, CurrencyConfig.Default.Format(copper));
    }

    [Theory]
    [InlineData(1, 100, 100)]
    [InlineData(100, 1, 100)]
    [InlineData(100, 100, 1)]
    public void Each_coin_must_be_worth_more_than_one_of_the_coin_below(int copperPerSilver, int silverPerGold, int goldPerPlatinum)
    {
        Assert.False(new CurrencyConfig(copperPerSilver, silverPerGold, goldPerPlatinum).IsValid());
    }
}
