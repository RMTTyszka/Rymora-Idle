namespace RymoraLandOfHeroes.Core.Economy;

/// <summary>
/// Coins are counted in copper. <see cref="CopperPerSilver"/> copper make a silver and <see cref="SilverPerGold"/>
/// silver make a gold.
/// </summary>
public sealed record CurrencyConfig(int CopperPerSilver, int SilverPerGold)
{
    public static CurrencyConfig Default { get; } = new(CopperPerSilver: 100, SilverPerGold: 100);

    public bool IsValid() => CopperPerSilver > 1 && SilverPerGold > 1;

    public CoinAmount Split(long copper)
    {
        var copperPerGold = (long)CopperPerSilver * SilverPerGold;
        return new CoinAmount(copper / copperPerGold, copper % copperPerGold / CopperPerSilver, copper % CopperPerSilver);
    }
}

/// <summary>An amount of coins written as gold, silver and copper.</summary>
public readonly record struct CoinAmount(long Gold, long Silver, long Copper);
