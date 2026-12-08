using System.Text;

namespace RymoraLandOfHeroes.Core.Common;

public static class RomanNumeral
{
    private static readonly (int Value, string Symbol)[] Symbols =
        [(10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I")];

    public static string Of(int number)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(number);
        var result = new StringBuilder();
        foreach (var (value, symbol) in Symbols)
        {
            while (number >= value)
            {
                result.Append(symbol);
                number -= value;
            }
        }

        return result.ToString();
    }
}
