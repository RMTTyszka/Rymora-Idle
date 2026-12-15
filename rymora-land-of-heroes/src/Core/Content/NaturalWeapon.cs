using RymoraLandOfHeroes.Core.Combat;

namespace RymoraLandOfHeroes.Core.Content;

/// <summary>
/// The attack of a creature that cannot wield a weapon, such as claws or fangs. It is fought with as if it were a
/// weapon of this size and damage type, so its combat numbers follow <see cref="WeaponStats"/>. It is not an item.
/// It fills the main hand or the offhand.
/// </summary>
public sealed record NaturalWeapon : NaturalGear
{
    /// <summary>The damage types the content editor offers for weapons; a natural weapon uses the same ones.</summary>
    public static IReadOnlyList<WeaponDamageCategory> DamageCategories { get; } =
        [WeaponDamageCategory.Smashing, WeaponDamageCategory.Piercing, WeaponDamageCategory.Cutting];

    public NaturalWeapon(WeaponSize size, WeaponDamageCategory damageCategory, DamageType? element = null)
    {
        if (!Enum.IsDefined(size))
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "Unknown weapon size.");
        }

        if (!DamageCategories.Contains(damageCategory))
        {
            throw new ArgumentOutOfRangeException(nameof(damageCategory), damageCategory,
                "A natural weapon uses Smashing, Piercing or Cutting damage.");
        }

        if (element is { } type && !type.IsElement())
        {
            throw new ArgumentOutOfRangeException(nameof(element), element, "A natural weapon element cannot be a physical type.");
        }

        Size = size;
        DamageCategory = damageCategory;
        Element = element;
    }

    public WeaponSize Size { get; }
    public WeaponDamageCategory DamageCategory { get; }

    /// <summary>The element of its damage, which replaces the physical type of its category; null when it has none.</summary>
    public DamageType? Element { get; }
}
