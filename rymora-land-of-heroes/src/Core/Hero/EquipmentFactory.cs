using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Hero;

public interface IEquipmentInstance : IEquipmentTemplate
{
    int Level { get; }
}

public sealed record WeaponInstance(
    string Name, int Level, WeaponSize Size, WeaponDamageCategory DamageCategory, float AttackSpeed,
    float BaseDamage, float SizeMultiplier, float HitModifier, float Penetration, float CounterPotential,
    EquipmentSlot Slot = EquipmentSlot.MainHand, WeaponTrait Traits = WeaponTrait.None, string Id = "", float Weight = 0)
    : WeaponTemplate(Name, Size, DamageCategory, AttackSpeed, BaseDamage, SizeMultiplier, HitModifier, Penetration, CounterPotential, Slot, Traits, Id, Weight), IEquipmentInstance;

public sealed record ArmorInstance(string Name, int Level, ArmorCategory Category, float Protection, float Evasion, string Id = "",
    float Weight = 0)
    : ArmorTemplate(Name, Category, Protection, Evasion, Id, Weight), IEquipmentInstance;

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
                weapon.AttackSpeed, weapon.BaseDamage, weapon.SizeMultiplier, weapon.HitModifier,
                weapon.Penetration, weapon.CounterPotential, weapon.Slot, weapon.Traits, weapon.Id, weapon.Weight),
            ArmorTemplate armor => new ArmorInstance(armor.Name, level, armor.Category, armor.Protection, armor.Evasion, armor.Id, armor.Weight),
            SlottedEquipmentTemplate item => new SlottedEquipmentInstance(item.Name, level, item.Slot, item.Kind, item.Id, item.Weight),
            _ => throw new ArgumentException("Unsupported equipment template.", nameof(template))
        };
    }
}
