using System;
using System.Collections.Generic;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Training;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

internal static class TrainingLabels
{
    public static string Kind(TechniqueKind kind) => kind switch
    {
        TechniqueKind.Power => "Power",
        TechniqueKind.Condition => "Condition",
        TechniqueKind.Value => "Value",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <summary>What the technique teaches, such as "Heal", "Always" or "Life 25%".</summary>
    public static string Subject(TechniqueDefinition technique, PowerCatalog powers, CombatValueCatalog values) => technique.Kind switch
    {
        TechniqueKind.Power => powers.Find(technique.PowerId!)?.Name ?? technique.PowerId!,
        TechniqueKind.Condition => CombatStrategyLabels.Condition(technique.Condition!.Value),
        TechniqueKind.Value => CombatStrategyLabels.ValueWithContext(technique.Value!, values),
        _ => throw new ArgumentOutOfRangeException(nameof(technique))
    };

    /// <summary>Progress of a lesson in progress, such as "120/500 progress".</summary>
    public static string Progress(PartyActionState lesson) =>
        $"{lesson.ExecutedCount}/{lesson.Request.LimitCount ?? 1} progress";

    public static string Duration(double seconds)
    {
        var time = TimeSpan.FromSeconds(Math.Ceiling(Math.Max(0, seconds)));
        var parts = new List<string>();
        if (time.Days > 0) parts.Add($"{time.Days} d");
        if (time.Hours > 0) parts.Add($"{time.Hours} h");
        if (time.Minutes > 0) parts.Add($"{time.Minutes} min");
        if (time.Seconds > 0 || parts.Count == 0) parts.Add($"{time.Seconds} s");
        return string.Join(" ", parts);
    }
}
