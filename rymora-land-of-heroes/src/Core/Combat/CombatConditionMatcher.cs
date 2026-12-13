using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>Tells whether a combatant satisfies the condition of a rule. Aggro conditions rank candidates instead, so any combatant satisfies them.</summary>
internal static class CombatConditionMatcher
{
    public static bool Matches(CombatStrategyRule rule, Combatant combatant, PowerCatalog powers)
    {
        var creature = combatant.Creature;
        var value = rule.Value;
        return rule.Condition switch
        {
            CombatRuleCondition.Always or CombatRuleCondition.HighestAggro or CombatRuleCondition.LowestAggro => true,
            CombatRuleCondition.LifeAtMost => creature.LifePercent <= value!.LifePercent,
            CombatRuleCondition.LifeAtLeast => creature.LifePercent >= value!.LifePercent,
            CombatRuleCondition.ArmorIs => creature.Equipment.Chest is { } chest && chest.Category == value!.As<ArmorCategory>(),
            CombatRuleCondition.WeaponSizeIs => creature.Equipment.MainHand is { } weapon && weapon.Size == value!.As<WeaponSize>(),
            CombatRuleCondition.WeaponTypeIs => creature.Equipment.MainHand is { } weapon && weapon.DamageCategory == value!.As<WeaponDamageCategory>(),
            CombatRuleCondition.HasEffect => combatant.HasEffect(value!.Key),
            CombatRuleCondition.LacksEffect => !combatant.HasEffect(value!.Key),
            CombatRuleCondition.ArchetypeIs => string.Equals(creature.ArchetypeId, value!.Key, StringComparison.OrdinalIgnoreCase),
            CombatRuleCondition.IsCasting or CombatRuleCondition.IsChanneling =>
                combatant.ActiveCast is { Target.Creature.IsAlive: true } cast
                && MatchesCast(powers.Get(cast), rule.Condition, value!),
            _ => false
        };
    }

    private static bool MatchesCast(PowerDefinition power, CombatRuleCondition condition, CombatRuleValue value) =>
        (condition == CombatRuleCondition.IsCasting || power.Channeling)
        && (value == CombatRuleValue.AnyPower || string.Equals(power.Id, value.Key, StringComparison.OrdinalIgnoreCase));
}
