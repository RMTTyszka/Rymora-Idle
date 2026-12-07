using System.Collections.Generic;
using RymoraLandOfHeroes.Core.Economy;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>Writes amounts of coins as gold, silver and copper, such as "3 gold 20 silver".</summary>
internal static class CoinLabels
{
    public static string Format(long copper, CurrencyConfig currency)
    {
        var amount = currency.Split(copper);
        var parts = new List<string>(3);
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
