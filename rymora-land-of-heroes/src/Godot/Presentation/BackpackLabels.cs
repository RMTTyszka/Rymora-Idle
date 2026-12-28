using System.Collections.Generic;
using System.Linq;
using RymoraLandOfHeroes.Core.Automation;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>Words for the conditions of emptying a backpack.</summary>
internal static class BackpackLabels
{
    public const string StepTitle = "Empty backpack: throw away stacks that match all of these";

    public static string Condition(BackpackConditionKind kind) => kind switch
    {
        BackpackConditionKind.WeightAbove => "Stack weight above",
        BackpackConditionKind.WeightBelow => "Stack weight below",
        BackpackConditionKind.MinutesMoreThan => "In backpack more than (min)",
        BackpackConditionKind.MinutesLessThan => "In backpack less than (min)",
        _ => EnumLabels.Words(kind)
    };

    public static string Describe(IEnumerable<BackpackCondition> conditions) =>
        string.Join(" · ", conditions.Select(condition => $"{Condition(condition.Kind)} {condition.Value:0.##}"));
}
