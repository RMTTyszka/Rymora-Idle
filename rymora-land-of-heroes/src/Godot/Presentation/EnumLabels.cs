using System;
using System.Text.RegularExpressions;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

internal static partial class EnumLabels
{
    /// <summary>Writes a PascalCase enum name as a sentence-case label, such as "AnimalTaming" as "Animal taming".</summary>
    public static string Words<T>(T value) where T : struct, Enum => Words(value.ToString());

    /// <summary>The sex of a tamed creature, which has one from the moment it is tamed or the save is loaded.</summary>
    public static string SexOf(Creature tamed) => Words(tamed.Sex!.Value);

    /// <summary>Writes a PascalCase name as a sentence-case label.</summary>
    public static string Words(string name)
    {
        var words = WordBoundary().Replace(name, " ");
        return words[..1] + words[1..].ToLowerInvariant();
    }

    [GeneratedRegex("(?<=[a-z])(?=[A-Z])")]
    private static partial Regex WordBoundary();
}
