using System;
using RymoraLandOfHeroes.Core.Combat;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

internal enum DamageReactionTone
{
    Neutral,
    Weakness,
    Resistance
}

internal static class DamageReactionLabels
{
    /// <summary>The line the player reads for a damage reaction, and whether it works for or against the monster.</summary>
    public static (string Text, DamageReactionTone Tone) Describe(DamageReaction reaction) => reaction switch
    {
        DamageTakenReaction { Percent: > 0 } taken => ($"{EnumLabels.Words(taken.Type)} · {taken.Percent:0.##}% more damage taken", DamageReactionTone.Weakness),
        DamageTakenReaction taken => ($"{EnumLabels.Words(taken.Type)} · {-taken.Percent:0.##}% less damage taken", DamageReactionTone.Resistance),
        ApplyEffectReaction applied => ($"{EnumLabels.Words(applied.Type)} damage applies {applied.Effect.Name}", DamageReactionTone.Neutral),
        _ => throw new ArgumentOutOfRangeException(nameof(reaction), reaction, "Unknown damage reaction.")
    };
}
