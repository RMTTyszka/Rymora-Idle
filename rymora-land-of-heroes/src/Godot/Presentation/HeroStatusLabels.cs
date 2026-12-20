using System;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

internal static class HeroStatusLabels
{
    public static string Attribute(AttributeType attribute) => EnumLabels.Words(attribute);

    public static string Skill(SkillType skill) => skill switch
    {
        SkillType.Armslore => "Arms lore",
        SkillType.Carpentery => "Carpentry",
        SkillType.Heavyweaponship => "Heavy weapons",
        SkillType.Military => "Military training",
        SkillType.Reflex => "Reflexes",
        SkillType.Swordmanship => "Swordsmanship",
        _ => EnumLabels.Words(skill)
    };

    public static string Property(PropertyType property) => property switch
    {
        PropertyType.Resiliense => "Resilience",
        PropertyType.Counter => "Counterattack",
        _ => EnumLabels.Words(property)
    };

    /// <summary>The slot as the equipment panel names it.</summary>
    public static string Slot(EquipmentSlot slot) => slot switch
    {
        EquipmentSlot.Chest => "Armor",
        EquipmentSlot.Hand => "Hands",
        EquipmentSlot.FingerLeft => "Left finger",
        EquipmentSlot.FingerRight => "Right finger",
        _ => EnumLabels.Words(slot)
    };

    /// <summary>One bonus of an item, such as "Critical +3" or "Parry level +2".</summary>
    public static string ItemBonus(ItemBonus bonus) => bonus switch
    {
        PropertyBonus property => $"{Property(property.Property)} +{property.Amount:0.##}",
        SkillLevelBonus skill => $"{Skill(skill.Skill)} level +{skill.Amount:0.##}",
        _ => throw new ArgumentOutOfRangeException(nameof(bonus), bonus, "Unknown item bonus.")
    };

    /// <summary>What a shield takes from the Hit of its bearer, such as "Hit -5".</summary>
    public static string ShieldHitPenalty(float penalty) => $"{Property(PropertyType.Hit)} -{penalty:0.##}";
}
