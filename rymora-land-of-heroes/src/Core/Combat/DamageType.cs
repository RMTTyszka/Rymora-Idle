using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>
/// What a damage is made of. Weaknesses and resistances are about these types. Everything that deals damage carries
/// exactly one: a power, a weapon, a damage over time or a damage on attack.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DamageType>))]
public enum DamageType
{
    Smashing,
    Piercing,
    Cutting,
    Fire,
    Cold,
    Electricity,
    Holy,
    Unholy,
    Acid,
    Poison
}

public static class DamageTypeRules
{
    /// <summary>The types a weapon has by its own shape, before an element replaces them.</summary>
    public static IReadOnlyList<DamageType> Physical { get; } = [DamageType.Smashing, DamageType.Piercing, DamageType.Cutting];

    /// <summary>The types a weapon can carry as an element, which replaces its physical type.</summary>
    public static IReadOnlyList<DamageType> Elements { get; } =
        Enum.GetValues<DamageType>().Where(type => !Physical.Contains(type)).ToArray();

    public static bool IsElement(this DamageType type) => Elements.Contains(type);

    /// <summary>
    /// The physical type a weapon of this category deals, or null when the category has none: a catalyst only casts, so
    /// its damage is the power's. An unarmed attack is Smashing (Ramiro, 2026-12-15).
    /// </summary>
    public static DamageType? PhysicalTypeOf(WeaponDamageCategory category) => category switch
    {
        WeaponDamageCategory.Smashing or WeaponDamageCategory.None => DamageType.Smashing,
        WeaponDamageCategory.Piercing => DamageType.Piercing,
        WeaponDamageCategory.Cutting => DamageType.Cutting,
        _ => null
    };
}
