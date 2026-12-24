namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>How the damage of each type changes what the target takes and what it applies to the target.</summary>
public sealed partial class CombatInstance
{
    private static float FinalDamage(Combatant target, float damage, DamageType? type) => target.DamageReactions.FinalDamage(damage, type);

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
