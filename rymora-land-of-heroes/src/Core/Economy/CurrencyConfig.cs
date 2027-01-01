using System.Collections.Generic;

namespace RymoraLandOfHeroes.Core.Economy;

/// <summary>
/// Coins are counted in copper. <see cref="CopperPerSilver"/> copper make a silver, <see cref="SilverPerGold"/> silver make
/// a gold and <see cref="GoldPerPlatinum"/> gold make a platinum, the highest coin.
/// </summary>
public sealed record CurrencyConfig(int CopperPerSilver, int SilverPerGold, int GoldPerPlatinum = 100)
{
    public static CurrencyConfig Default { get; } = new(CopperPerSilver: 100, SilverPerGold: 100, GoldPerPlatinum: 100);

    public bool IsValid() => CopperPerSilver > 1 && SilverPerGold > 1 && GoldPerPlatinum > 1;

    public CoinAmount Split(long copper)
    {
        var copperPerGold = (long)CopperPerSilver * SilverPerGold;
        var copperPerPlatinum = copperPerGold * GoldPerPlatinum;
        return new CoinAmount(copper / copperPerPlatinum, copper % copperPerPlatinum / copperPerGold,
            copper % copperPerGold / CopperPerSilver, copper % CopperPerSilver);
    }

    /// <summary>
    /// The amount as the player reads it, such as "3 gold 20 silver": every <see cref="CopperPerSilver"/> copper count as a
    /// silver, every <see cref="SilverPerGold"/> silver as a gold and every <see cref="GoldPerPlatinum"/> gold as a platinum (Ramiro, 2027-01-01). Every screen, message and log
    /// line writes money through this method and never as a bare number of copper.
    /// </summary>
    public string Format(long copper)
    {
        var amount = Split(copper);
        var parts = new List<string>(3);
        AddPart(parts, amount.Platinum, "platinum");
        AddPart(parts, amount.Gold, "gold");
        AddPart(parts, amount.Silver, "silver");
        AddPart(parts, amount.Copper, "copper");
        return parts.Count == 0 ? "0 copper" : string.Join(" ", parts);
    }

    private static void AddPart(List<string> parts, long value, string coin)
    {
        if (value > 0)
        {
            parts.Add($"{value:N0} {coin}");
        }
    }
}

/// <summary>An amount of coins written as platinum, gold, silver and copper.</summary>
public readonly record struct CoinAmount(long Platinum, long Gold, long Silver, long Copper);
