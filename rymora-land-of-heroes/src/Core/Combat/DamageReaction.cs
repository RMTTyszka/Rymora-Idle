using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.Effects;

namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>
/// How a creature answers damage of one type, from its race or its kind: a weakness or resistance that changes the
/// damage it takes, or an effect that the damage applies to it. A type can have both kinds.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(DamageTakenReaction), "DamageTaken")]
[JsonDerivedType(typeof(ApplyEffectReaction), "ApplyEffect")]
public abstract record DamageReaction([property: JsonRequired] DamageType Type)
{
    public virtual bool IsValid() => Enum.IsDefined(Type);
}

/// <summary>
/// Changes the damage of this type the bearer takes by <paramref name="Percent"/>: positive is a weakness, negative a
/// resistance. It counts after Fortitude and Protection, on weapon, power and effect damage alike.
/// </summary>
public sealed record DamageTakenReaction(DamageType Type, [property: JsonRequired] float Percent) : DamageReaction(Type)
{
    public override bool IsValid() => base.IsValid() && float.IsFinite(Percent) && Percent != 0;
}

/// <summary>
/// Any damage of this type applies the effect to the bearer, with no test, for the effect's minimum duration and
/// without scaling.
/// </summary>
public sealed record ApplyEffectReaction(DamageType Type, [property: JsonRequired] EffectDefinition Effect) : DamageReaction(Type)
{
    public override bool IsValid() => base.IsValid() && Effect is not null && Effect.IsValid();
}

public static class DamageReactionRules
{
    /// <summary>Damage that lands is never less than this (Ramiro, 2026-12-15: there is no zero damage).</summary>
    public const float MinimumDamage = 1;

    /// <summary>
    /// The damage after the weaknesses and resistances to its type, the last step of every damage, and never below
    /// <see cref="MinimumDamage"/>.
    /// </summary>
    public static float FinalDamage(this IEnumerable<DamageReaction> reactions, float damage, DamageType? type) =>
        Math.Max(MinimumDamage, type is { } damageType ? damage * reactions.DamageTakenMultiplier(damageType) : damage);

    /// <summary>What multiplies the damage of this type: every percent of the type summed, never below zero.</summary>
    public static float DamageTakenMultiplier(this IEnumerable<DamageReaction> reactions, DamageType type) =>
        Math.Max(0, 1 + reactions.OfType<DamageTakenReaction>().Where(reaction => reaction.Type == type).Sum(reaction => reaction.Percent) / 100);

    /// <summary>The effects that damage of this type applies, in the order the reactions are listed.</summary>
    public static IEnumerable<EffectDefinition> EffectsAppliedBy(this IEnumerable<DamageReaction> reactions, DamageType type) =>
        reactions.OfType<ApplyEffectReaction>().Where(reaction => reaction.Type == type).Select(reaction => reaction.Effect);
}
