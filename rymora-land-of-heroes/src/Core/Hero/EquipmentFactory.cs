using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;

namespace RymoraLandOfHeroes.Core.Hero;

public interface IEquipmentInstance : IEquipmentTemplate
{
    int Level { get; }

    /// <summary>The name of what the piece is made of, when it is made of something.</summary>
    string? Material { get; }
}

/// <summary>A weapon in use. <paramref name="Material"/> names what it is made of, such as iron.</summary>
public sealed record WeaponInstance(
    string Name, int Level, WeaponSize Size, WeaponDamageCategory DamageCategory,
    EquipmentSlot Slot = EquipmentSlot.MainHand, WeaponTrait Traits = WeaponTrait.None, string Id = "", float Weight = 0,
    string? Material = null, DamageType? Element = null, bool TwoHanded = false)
    : WeaponTemplate(Name, Size, DamageCategory, Slot, Traits, Id, Weight, Element, TwoHanded), IEquipmentInstance
{
    /// <summary>The weapon's penetration: the one of its size, whatever its level.</summary>
    public float Penetration => Stats.Penetration;
}

/// <summary>An armor in use. <paramref name="Material"/> names what it is made of, such as iron.</summary>
public sealed record ArmorInstance(string Name, int Level, ArmorCategory Category, string Id = "", float Weight = 0,
    string? Material = null)
    : ArmorTemplate(Name, Category, Id, Weight), IEquipmentInstance
{
    /// <summary>The protection the armor gives: the one of its category times its level.</summary>
    public float Protection => Stats.Protection * Level;
}

public sealed record SlottedEquipmentInstance(string Name, int Level, EquipmentSlot Slot, EquipmentKind Kind = EquipmentKind.Other, string Id = "",
    float Weight = 0, string? Material = null, ShieldSize? ShieldSize = null)
    : SlottedEquipmentTemplate(Name, Slot, Kind, Id, Weight, ShieldSize), IEquipmentInstance
{
    /// <summary>The Parry levels the shield gives: the ones of its size times its item level (Ramiro, 2026-12-19).</summary>
    [JsonIgnore]
    public float ParryLevels => Shield is { } shield ? shield.ParryPerLevel * Level : 0;
}

public sealed class EquipmentFactory
{
    /// <summary>
    /// Instantiates <paramref name="template"/> at <paramref name="level"/>. A weapon, a shield or a chest armor made of
    /// <paramref name="material"/> weighs what <see cref="EquipmentMaterialRule"/> sets, whatever the level.
    /// </summary>
    public IEquipmentInstance Create(IEquipmentTemplate template, int level, MaterialItem? material = null)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(level);
        var weight = material is not null && EquipmentMaterialRule.MaterialQuantity(template) is { } quantity
            ? EquipmentMaterialRule.Weight(quantity, material)
            : template.Weight;
        return template switch
        {
            WeaponTemplate weapon => new WeaponInstance(weapon.Name, level, weapon.Size, weapon.DamageCategory,
                weapon.Slot, weapon.Traits, weapon.Id, weight, material?.Name, weapon.Element, weapon.TwoHanded) { Stats = weapon.Stats },
            ArmorTemplate armor => new ArmorInstance(armor.Name, level, armor.Category, armor.Id, weight, material?.Name),
            SlottedEquipmentTemplate item => new SlottedEquipmentInstance(item.Name, level, item.Slot, item.Kind, item.Id, weight, material?.Name, item.ShieldSize),
            _ => throw new ArgumentException("Unsupported equipment template.", nameof(template))
        };
    }
}
