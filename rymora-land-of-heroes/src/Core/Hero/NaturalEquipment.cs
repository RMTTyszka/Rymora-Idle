using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>Which slots each kind of <see cref="NaturalGear"/> can fill and the instance it becomes.</summary>
internal static class NaturalEquipment
{
    private const string WeaponName = "Natural Weapon";
    private const string ArmorName = "Natural Armor";
    private const string ShieldName = "Natural Shield";
    private const string PieceName = "Natural Gear";

    public static bool CanFill(EquipmentSlot slot, NaturalGear gear) => gear switch
    {
        NaturalWeapon => slot is EquipmentSlot.MainHand or EquipmentSlot.Offhand,
        NaturalArmor => slot == EquipmentSlot.Chest,
        NaturalShield => slot == EquipmentSlot.Offhand,
        NaturalPiece => IsWornSlot(slot) && slot is not (EquipmentSlot.MainHand or EquipmentSlot.Chest),
        _ => false
    };

    public static IEquipmentInstance Create(EquipmentSlot slot, NaturalGear gear, int level) => gear switch
    {
        NaturalWeapon weapon => new WeaponInstance(WeaponName, level, weapon.Size, weapon.DamageCategory, slot, Element: weapon.Element),
        NaturalArmor armor => new ArmorInstance(ArmorName, level, armor.Category),
        NaturalShield shield => new SlottedEquipmentInstance(ShieldName, level, slot, EquipmentKind.Shield, ShieldSize: shield.Size),
        NaturalPiece => new SlottedEquipmentInstance(PieceName, level, slot),
        _ => throw new ArgumentException("Unsupported natural gear.", nameof(gear))
    };

    private static bool IsWornSlot(EquipmentSlot slot) =>
        Enum.IsDefined(slot) && slot is not (EquipmentSlot.None or EquipmentSlot.Extra or EquipmentSlot.Finger);
}
