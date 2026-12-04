using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Content;

public interface IEquipmentTemplate
{
    string Name { get; }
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
    EquipmentSlot Slot = EquipmentSlot.MainHand) : IEquipmentTemplate;

public record ArmorTemplate(
    string Name,
    ArmorCategory Category,
    float Protection,
    float Evasion) : IEquipmentTemplate;

public record SlottedEquipmentTemplate(string Name, EquipmentSlot Slot) : IEquipmentTemplate;

public sealed record CreatureTemplate(
    string CreatureName,
    SpriteReference Sprite,
    IReadOnlyList<CombatStrategyRule>? Strategy = null);

public sealed record EncounterTemplate(
    string Id,
    string Name,
    IReadOnlyList<CreatureTemplate> Monsters);

public sealed record MaterialItem(string Name, int Level, float Weight);
