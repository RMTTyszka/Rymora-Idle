using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>Tells whether a creature satisfies the condition of a rule. Aggro conditions rank candidates instead, so any creature satisfies them.</summary>
internal static class CombatConditionMatcher
{
    public static bool Matches(CombatStrategyRule rule, Creature creature)
    {
        var value = rule.Value;
        return rule.Condition switch
        {
            CombatRuleCondition.Always or CombatRuleCondition.HighestAggro or CombatRuleCondition.LowestAggro => true,
            CombatRuleCondition.LifeAtMost => creature.LifePercent <= value!.LifePercent,
            CombatRuleCondition.LifeAtLeast => creature.LifePercent >= value!.LifePercent,
            CombatRuleCondition.ArmorIs => creature.Equipment.Chest is { } chest && chest.Category == value!.As<ArmorCategory>(),
            CombatRuleCondition.WeaponSizeIs => creature.Equipment.MainHand is { } weapon && weapon.Size == value!.As<WeaponSize>(),
            CombatRuleCondition.WeaponTypeIs => creature.Equipment.MainHand is { } weapon && weapon.DamageCategory == value!.As<WeaponDamageCategory>(),
            CombatRuleCondition.HasEffect => creature.ActiveEffects.Contains(value!.As<StatusEffect>()),
            CombatRuleCondition.LacksEffect => !creature.ActiveEffects.Contains(value!.As<StatusEffect>()),
            CombatRuleCondition.ArchetypeIs => string.Equals(creature.ArchetypeId, value!.Key, StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }
}
