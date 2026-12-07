using System;
using System.Globalization;
using RymoraLandOfHeroes.Core.Combat;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

internal static class CombatStrategyLabels
{
    public static string Target(CombatRuleTarget target) => target switch
    {
        CombatRuleTarget.Self => "Self",
        CombatRuleTarget.Allies => "Allies",
        CombatRuleTarget.Enemies => "Enemies",
        _ => throw new ArgumentOutOfRangeException(nameof(target))
    };

    public static string Condition(CombatRuleCondition condition) => condition switch
    {
        CombatRuleCondition.Always => "Always",
        CombatRuleCondition.LifeAtMost => "Life at most",
        CombatRuleCondition.LifeAtLeast => "Life at least",
        _ => throw new ArgumentOutOfRangeException(nameof(condition))
    };

    public static string LifePercent(int lifePercent) => $"{lifePercent.ToString(CultureInfo.InvariantCulture)}%";

    public static string Rule(CombatStrategyRule rule, PowerCatalog powers, int index)
    {
        var condition = Condition(rule.Condition);
        var value = rule.Condition.UsesLifePercent() ? $" {LifePercent(rule.LifePercent)}" : string.Empty;
        return $"{index + 1}. {powers.Get(rule.Power, rule.PowerId).Name} · {Target(rule.Target)} · {condition}{value}";
    }
}
