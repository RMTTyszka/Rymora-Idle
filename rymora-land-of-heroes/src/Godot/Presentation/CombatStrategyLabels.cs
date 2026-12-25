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
        CombatRuleCondition.ArmorIs => "Armor is",
        CombatRuleCondition.WeaponSizeIs => "Weapon size is",
        CombatRuleCondition.WeaponTypeIs => "Weapon type is",
        CombatRuleCondition.HasEffect => "Has effect",
        CombatRuleCondition.LacksEffect => "Lacks effect",
        CombatRuleCondition.HighestAggro => "Highest aggro",
        CombatRuleCondition.LowestAggro => "Lowest aggro",
        CombatRuleCondition.ArchetypeIs => "Archetype is",
        CombatRuleCondition.IsCasting => "Is casting",
        CombatRuleCondition.IsChanneling => "Is channeling",
        _ => throw new ArgumentOutOfRangeException(nameof(condition))
    };

    /// <summary>The value on its own, such as "50%" or "Heavy". The condition next to it gives the context.</summary>
    public static string Value(CombatRuleValue value, CombatValueCatalog values) => value.Kind switch
    {
        CombatValueKind.LifePercent => $"{value.LifePercent.ToString(CultureInfo.InvariantCulture)}%",
        CombatValueKind.Archetype => values.ArchetypeName(value.Key),
        CombatValueKind.Effect => values.EffectName(value.Key),
        CombatValueKind.Power => values.PowerName(value.Key),
        _ => value.Key
    };

    /// <summary>The value with its kind, such as "Life 50%" or "Weapon type Piercing".</summary>
    public static string ValueWithContext(CombatRuleValue value, CombatValueCatalog values) =>
        value == CombatRuleValue.AnyPower ? values.PowerName(value.Key) : $"{ValueKind(value.Kind)} {Value(value, values)}";

    private static string ValueKind(CombatValueKind kind) => kind switch
    {
        CombatValueKind.LifePercent => "Life",
        CombatValueKind.Armor => "Armor",
        CombatValueKind.WeaponSize => "Weapon size",
        CombatValueKind.WeaponType => "Weapon type",
        CombatValueKind.Effect => "Effect",
        CombatValueKind.Archetype => "Archetype",
        CombatValueKind.Power => "Power",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <param name="itemName">The name of the item a Use item rule uses.</param>
    public static string Rule(CombatStrategyRule rule, PowerCatalog powers, CombatValueCatalog values, int index, string? itemName = null)
    {
        var condition = Condition(rule.Condition);
        var value = rule.Value is { } ruleValue ? $" {Value(ruleValue, values)}" : string.Empty;
        var item = rule.ItemId is null ? string.Empty : $" · {itemName ?? "Missing item"}";
        return $"{index + 1}. {powers.Get(rule.Power, rule.PowerId).Name}{item} · {Target(rule.Target)} · {condition}{value}";
    }
}
