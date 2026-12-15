using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.Combat;

namespace RymoraLandOfHeroes.Core.Effects;

/// <summary>What a restriction takes away from its bearer while the effect lasts.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Restriction>))]
public enum Restriction
{
    /// <summary>The bearer cannot attack nor use powers, and its attack timers stand still.</summary>
    Stun,

    /// <summary>The bearer cannot use spells. Its weapon attacks go on.</summary>
    Silence,

    /// <summary>The bearer cannot use techniques. Its weapon attacks go on.</summary>
    Exhaust,

    /// <summary>The bearer cannot regenerate: passive recovery and heal over time stop. Direct heals still work.</summary>
    AggravatedWound
}

public static class RestrictionRules
{
    public static bool BlocksAttacks(this Restriction restriction) => restriction == Restriction.Stun;

    public static bool BlocksRegeneration(this Restriction restriction) => restriction == Restriction.AggravatedWound;

    public static bool BlocksPowers(this Restriction restriction, PowerCategory category) => restriction switch
    {
        Restriction.Stun => true,
        Restriction.Silence => category == PowerCategory.Spell,
        Restriction.Exhaust => category == PowerCategory.Technique,
        _ => false
    };
}

/// <summary>Blocks what the bearer can do while the effect lasts. It has no value, so it does not scale.</summary>
public sealed record RestrictionPart(Restriction Restriction) : EffectPart
{
    public override bool IsValid() => Enum.IsDefined(Restriction);

    public override EffectTone Tone() => EffectTone.Harmful;
}
