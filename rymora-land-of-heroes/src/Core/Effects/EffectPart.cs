using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Effects;

/// <summary>How an effect or one of its parts affects its bearer.</summary>
public enum EffectTone
{
    Beneficial,
    Harmful,
    Neutral
}

/// <summary>
/// One thing an effect does. A new kind of part is a new record here, registered with its discriminator, and
/// the combat rule that reads it. A part that grows with the caster overrides <see cref="Scaled"/>.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(PropertyModifierPart), "PropertyModifier")]
[JsonDerivedType(typeof(AttributeModifierPart), "AttributeModifier")]
[JsonDerivedType(typeof(DamageOnAttackPart), "DamageOnAttack")]
[JsonDerivedType(typeof(DamageOverTimePart), "DamageOverTime")]
[JsonDerivedType(typeof(HealOverTimePart), "HealOverTime")]
[JsonDerivedType(typeof(RestrictionPart), "Restriction")]
public abstract record EffectPart
{
    public abstract bool IsValid();

    /// <summary>Whether the part helps or harms its bearer.</summary>
    public abstract EffectTone Tone();

    /// <summary>The part with its value multiplied by the caster's scaling. A part that does not scale is returned as it is.</summary>
    public virtual EffectPart Scaled(float multiplier) => this;

    /// <summary>A bonus helps and a penalty harms; a value of zero changes nothing.</summary>
    protected static EffectTone ToneOf(float value) => value switch
    {
        > 0 => EffectTone.Beneficial,
        < 0 => EffectTone.Harmful,
        _ => EffectTone.Neutral
    };
}

/// <summary>A fixed bonus or penalty, in the property's own unit, added to the bearer's property while the effect lasts. It does not scale.</summary>
public sealed record PropertyModifierPart(PropertyType Property, float Value) : EffectPart
{
    public override bool IsValid() => PropertyRules.CanBeBonus(Property) && float.IsFinite(Value);

    public override EffectTone Tone() => ToneOf(Value);
}

/// <summary>A fixed bonus or penalty, in points of the attribute, added to the bearer's attribute while the effect lasts. It does not scale.</summary>
public sealed record AttributeModifierPart(AttributeType Attribute, float Value) : EffectPart
{
    public override bool IsValid() => Enum.IsDefined(Attribute) && float.IsFinite(Value);

    public override EffectTone Tone() => ToneOf(Value);
}

/// <summary>The bearer takes this much damage of this type every time it makes a weapon attack.</summary>
public sealed record DamageOnAttackPart(float Damage, [property: JsonRequired] DamageType DamageType) : EffectPart
{
    public override bool IsValid() => float.IsFinite(Damage) && Damage > 0 && Enum.IsDefined(DamageType);

    public override EffectTone Tone() => EffectTone.Harmful;

    public override EffectPart Scaled(float multiplier) => this with { Damage = Damage * multiplier };
}

[JsonConverter(typeof(JsonStringEnumConverter<OverTimeMode>))]
public enum OverTimeMode
{
    /// <summary>The amount is a percent of the bearer's maximum life.</summary>
    PercentOfMaxLife,

    /// <summary>The amount is a fixed quantity of life.</summary>
    Fixed
}

/// <summary>An amount of life that the bearer loses or recovers every <see cref="IntervalSeconds"/>.</summary>
public abstract record OverTimePart(OverTimeMode Mode, float Amount, float IntervalSeconds) : EffectPart
{
    public override bool IsValid() => Enum.IsDefined(Mode) && float.IsFinite(Amount) && Amount > 0
        && (Mode != OverTimeMode.PercentOfMaxLife || Amount <= 100)
        && float.IsFinite(IntervalSeconds) && IntervalSeconds > 0;

    /// <summary>The life one tick moves for a bearer with this maximum life.</summary>
    public float AmountFor(float maxLife) => Mode == OverTimeMode.PercentOfMaxLife ? maxLife * Amount / 100 : Amount;

    /// <summary>
    /// When the ticks fall within the next <paramref name="horizon"/> seconds, counted from now, for an effect that has
    /// already lasted <paramref name="elapsed"/> seconds.
    /// </summary>
    public IEnumerable<float> TickTimes(float elapsed, float horizon)
    {
        for (var tick = MathF.Floor(elapsed / IntervalSeconds) + 1; ; tick++)
        {
            var dueAt = tick * IntervalSeconds - elapsed;
            if (dueAt > horizon)
            {
                yield break;
            }

            yield return dueAt;
        }
    }

    public override EffectPart Scaled(float multiplier) => this with { Amount = Amount * multiplier };
}

/// <summary>The bearer takes damage of this type every <see cref="OverTimePart.IntervalSeconds"/>.</summary>
public sealed record DamageOverTimePart(OverTimeMode Mode, float Amount, float IntervalSeconds,
    [property: JsonRequired] DamageType DamageType)
    : OverTimePart(Mode, Amount, IntervalSeconds)
{
    public override bool IsValid() => base.IsValid() && Enum.IsDefined(DamageType);

    public override EffectTone Tone() => EffectTone.Harmful;
}

/// <summary>The bearer recovers life every <see cref="OverTimePart.IntervalSeconds"/>, up to its maximum life.</summary>
public sealed record HealOverTimePart(OverTimeMode Mode, float Amount, float IntervalSeconds)
    : OverTimePart(Mode, Amount, IntervalSeconds)
{
    public override EffectTone Tone() => EffectTone.Beneficial;
}
