using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Effects;

/// <summary>
/// One thing a tier of an effect does. A new kind of part is a new record here, registered with its discriminator, and
/// the combat rule that reads it.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(PropertyModifierPart), "PropertyModifier")]
[JsonDerivedType(typeof(DamageOnAttackPart), "DamageOnAttack")]
[JsonDerivedType(typeof(DamageOverTimePart), "DamageOverTime")]
public abstract record EffectPart
{
    public abstract bool IsValid();
}

/// <summary>A fixed bonus or penalty, in the property's own unit, added to the bearer's property while the effect lasts.</summary>
public sealed record PropertyModifierPart(PropertyType Property, float Value) : EffectPart
{
    /// <summary>Properties that have no function in the game yet cannot be modified.</summary>
    public static IReadOnlyList<PropertyType> Unsupported { get; } =
        [PropertyType.Life, PropertyType.SpiritPoints, PropertyType.ValiantPoints, PropertyType.Reaction];

    public override bool IsValid() => Enum.IsDefined(Property) && !Unsupported.Contains(Property) && float.IsFinite(Value);
}

/// <summary>The bearer takes this much damage every time it makes a weapon attack.</summary>
public sealed record DamageOnAttackPart(float Damage) : EffectPart
{
    public override bool IsValid() => float.IsFinite(Damage) && Damage > 0;
}

/// <summary>The bearer takes a percent of its maximum life every <see cref="IntervalSeconds"/>.</summary>
public sealed record DamageOverTimePart(float PercentOfMaxLife, float IntervalSeconds) : EffectPart
{
    public override bool IsValid() => float.IsFinite(PercentOfMaxLife) && PercentOfMaxLife is > 0 and <= 100
        && float.IsFinite(IntervalSeconds) && IntervalSeconds > 0;

    public float DamageFor(float maxLife) => maxLife * PercentOfMaxLife / 100;
}
