namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>How the damage of each type changes what the target takes and what it applies to the target.</summary>
public sealed partial class CombatInstance
{
    /// <summary>Damage that lands is never less than this (Ramiro, 2026-12-15: there is no zero damage).</summary>
    public const float MinimumDamage = 1;

    /// <summary>
    /// The damage after the target's weaknesses and resistances to its type, the last step of every damage, and never below
    /// <see cref="MinimumDamage"/>.
    /// </summary>
    private static float FinalDamage(Combatant target, float damage, DamageType? type) =>
        Math.Max(MinimumDamage, type is { } damageType ? damage * target.DamageReactions.DamageTakenMultiplier(damageType) : damage);

    /// <summary>
    /// Damage of a type the target answers with effects applies them, with no test, for their minimum duration and without
    /// scaling. Every damage that lands is at least 1, so every hit of the type applies them.
    /// </summary>
    private void ApplyDamageReactionEffects(Combatant source, Combatant target, DamageType? type)
    {
        if (type is not { } damageType || !target.Creature.IsAlive)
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
