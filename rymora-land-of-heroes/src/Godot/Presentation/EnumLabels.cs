using System;
using System.Text.RegularExpressions;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

internal static partial class EnumLabels
{
    /// <summary>Writes a PascalCase enum name as a sentence-case label, such as "AnimalTaming" as "Animal taming".</summary>
    public static string Words<T>(T value) where T : struct, Enum
    {
        var words = WordBoundary().Replace(value.ToString(), " ");
        return words[..1] + words[1..].ToLowerInvariant();
    }

    [GeneratedRegex("(?<=[a-z])(?=[A-Z])")]
    private static partial Regex WordBoundary();
}
