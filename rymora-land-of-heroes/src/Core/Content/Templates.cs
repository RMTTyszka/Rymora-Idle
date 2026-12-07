using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Content;

public interface IEquipmentTemplate
{
    string Name { get; }
    string Id { get; }
    float Weight { get; }
}

public record WeaponTemplate(
    string Name,
    WeaponSize Size,
    WeaponDamageCategory DamageCategory,
    float AttackSpeed,
    float BaseDamage,
    float SizeMultiplier,
    float HitModifier,
    float Penetration,
    float CounterPotential,
    EquipmentSlot Slot = EquipmentSlot.MainHand,
    WeaponTrait Traits = WeaponTrait.None,
    string Id = "",
    float Weight = 0) : IEquipmentTemplate;

public record ArmorTemplate(
    string Name,
    ArmorCategory Category,
    float Protection,
    float Evasion,
    string Id = "",
    float Weight = 0) : IEquipmentTemplate;

public record SlottedEquipmentTemplate(string Name, EquipmentSlot Slot, EquipmentKind Kind = EquipmentKind.Other, string Id = "", float Weight = 0)
    : IEquipmentTemplate;

public sealed record CreatureTemplate(
    string CreatureName,
    SpriteReference Sprite,
    IReadOnlyList<CombatStrategyRule>? Strategy = null,
    string? CreatureId = null);

public sealed record EncounterTemplate(
    string Id,
    string Name,
    IReadOnlyList<CreatureTemplate> Monsters);

public sealed record MaterialItem(string Name, int Level, float Weight, string Id = "", MaterialKind? Kind = null);
