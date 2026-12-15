namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>How the damage of each type changes what the target takes and what it applies to the target.</summary>
public sealed partial class CombatInstance
{
    /// <summary>
    /// The damage after the target's weaknesses and resistances to its type, the last step of every damage. Damage without a
    /// type, such as an unarmed attack, is not changed.
    /// </summary>
    private static float AfterDamageReactions(Combatant target, float damage, DamageType? type) =>
        type is { } damageType ? damage * target.DamageReactions.DamageTakenMultiplier(damageType) : damage;

    /// <summary>
    /// Damage of a type the target answers with effects applies them, with no test, for their minimum duration and without
    /// scaling. It takes damage that was dealt: a hit that Fortitude and Protection brought to zero applies nothing.
    /// </summary>
    private void ApplyDamageReactionEffects(Combatant source, Combatant target, DamageType? type, float damage)
    {
        if (type is not { } damageType || damage <= 0 || !target.Creature.IsAlive)
        {
            return;
        }

        foreach (var effect in target.DamageReactions.EffectsAppliedBy(damageType))
        {
            PutEffect(source, target, effect, scaling: 1, effect.MinimumDuration);
        }

        CancelBlockedCast(target);
    }
}
