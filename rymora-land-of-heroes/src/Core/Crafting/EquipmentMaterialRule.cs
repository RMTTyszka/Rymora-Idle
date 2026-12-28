using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Crafting;

/// <summary>
/// How much material a weapon, a shield or a chest armor takes, set by the weapon or shield size or the armor category, and
/// how much it weighs: half the weight of the material used.
/// </summary>
public static class EquipmentMaterialRule
{
    public const float WeightPerMaterialWeight = 0.5f;

    public static int MaterialQuantity(WeaponSize size) => size switch
    {
        WeaponSize.Light => 1,
        WeaponSize.Medium => 2,
        WeaponSize.Heavy => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, "Unknown weapon size.")
    };

    public static int MaterialQuantity(ShieldSize size) => size switch
    {
        ShieldSize.Light => 1,
        ShieldSize.Medium => 2,
        ShieldSize.Heavy => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, "Unknown shield size.")
    };

    public static int MaterialQuantity(ArmorCategory category) => category switch
    {
        ArmorCategory.Light => 2,
        ArmorCategory.Medium => 4,
        ArmorCategory.Heavy => 6,
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown armor category.")
    };

    /// <summary>The material a weapon, a shield or a chest armor takes; other equipment is not ruled by size.</summary>
    public static int? MaterialQuantity(IEquipmentTemplate template) => template switch
    {
        WeaponTemplate weapon => MaterialQuantity(weapon.Size),
        ArmorTemplate armor => MaterialQuantity(armor.Category),
        SlottedEquipmentTemplate { Kind: EquipmentKind.Shield, ShieldSize: { } size } => MaterialQuantity(size),
        _ => null
    };

    public static float Weight(int quantity, MaterialItem material) => quantity * material.Weight * WeightPerMaterialWeight;
}
