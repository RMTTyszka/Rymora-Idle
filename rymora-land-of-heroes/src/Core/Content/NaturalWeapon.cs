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

    public NaturalWeapon(WeaponSize size, WeaponDamageCategory damageCategory)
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

        Size = size;
        DamageCategory = damageCategory;
    }

    public WeaponSize Size { get; }
    public WeaponDamageCategory DamageCategory { get; }
}
