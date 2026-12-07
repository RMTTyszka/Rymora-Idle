using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Hero;

public interface IEquipmentInstance : IEquipmentTemplate
{
    int Level { get; }
}

public sealed record WeaponInstance(
    string Name, int Level, WeaponSize Size, WeaponDamageCategory DamageCategory,
    EquipmentSlot Slot = EquipmentSlot.MainHand, WeaponTrait Traits = WeaponTrait.None, string Id = "", float Weight = 0)
    : WeaponTemplate(Name, Size, DamageCategory, Slot, Traits, Id, Weight), IEquipmentInstance;

public sealed record ArmorInstance(string Name, int Level, ArmorCategory Category, string Id = "", float Weight = 0)
    : ArmorTemplate(Name, Category, Id, Weight), IEquipmentInstance;

public sealed record SlottedEquipmentInstance(string Name, int Level, EquipmentSlot Slot, EquipmentKind Kind = EquipmentKind.Other, string Id = "",
    float Weight = 0)
    : SlottedEquipmentTemplate(Name, Slot, Kind, Id, Weight), IEquipmentInstance;

public sealed class EquipmentFactory
{
    public IEquipmentInstance Create(IEquipmentTemplate template, int level)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(level);
        return template switch
        {
            WeaponTemplate weapon => new WeaponInstance(weapon.Name, level, weapon.Size, weapon.DamageCategory,
                weapon.Slot, weapon.Traits, weapon.Id, weapon.Weight) { Stats = weapon.Stats },
            ArmorTemplate armor => new ArmorInstance(armor.Name, level, armor.Category, armor.Id, armor.Weight),
            SlottedEquipmentTemplate item => new SlottedEquipmentInstance(item.Name, level, item.Slot, item.Kind, item.Id, item.Weight),
            _ => throw new ArgumentException("Unsupported equipment template.", nameof(template))
        };
    }
}
