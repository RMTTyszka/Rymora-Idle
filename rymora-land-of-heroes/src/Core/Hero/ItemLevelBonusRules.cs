using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>
/// The bonuses an equipped item gives for its level above the first (Ramiro, 2026-12-14). Each Property comes from one
/// slot type only, the two ring slots being the one exception. They count as innate bonuses, so they add up with each
/// other and with the other innate bonuses.
/// </summary>
public sealed class ItemLevelBonusRules(ItemLevelBonusConfig config)
{
    public static ItemLevelBonusRules Default { get; } = new(ItemLevelBonusConfig.Default);

    /// <summary>The bonuses of <paramref name="item"/> worn in <paramref name="slot"/>, none for a level 1 item.</summary>
    public IReadOnlyList<ItemBonus> BonusesOf(EquipmentSlot slot, IEquipmentInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var levelsAbove = item.Level - 1;
        if (levelsAbove <= 0)
        {
            return [];
        }

        return slot switch
        {
            EquipmentSlot.MainHand => [
                new PropertyBonus(PropertyType.Hit, levelsAbove * config.WeaponHitPerLevel),
                new PropertyBonus(PropertyType.AttackDamage,
                    levelsAbove * (config.WeaponAttackDamagePerLevel + config.WeaponExtraAttackDamagePerLevel))],
            EquipmentSlot.Offhand => OffhandBonuses(item, levelsAbove),
            EquipmentSlot.Chest => [new PropertyBonus(PropertyType.Evasion, levelsAbove * config.ChestEvasionPerLevel)],
            EquipmentSlot.Head => [new PropertyBonus(PropertyType.PowerDefense, levelsAbove * config.HeadPowerDefensePerLevel)],
            EquipmentSlot.Neck => [new PropertyBonus(PropertyType.SpiritPoints, levelsAbove * config.NeckSpiritPointsPerLevel)],
            EquipmentSlot.FingerLeft or EquipmentSlot.FingerRight =>
                [new PropertyBonus(PropertyType.PowerDamage, levelsAbove * config.RingPowerDamagePerLevel)],
            EquipmentSlot.Waist => [new PropertyBonus(PropertyType.Resiliense, levelsAbove * config.WaistResiliensePerLevel)],
            EquipmentSlot.Wrist => [new PropertyBonus(PropertyType.Critical, levelsAbove * config.WristCriticalPerLevel)],
            EquipmentSlot.Feet => [new PropertyBonus(PropertyType.AttackSpeed, levelsAbove * config.FeetAttackSpeedPerLevel)],
            // Hand and Extra give nothing: the hand bonus is still to be decided.
            _ => []
        };
    }

    /// <summary>Every bonus of everything <paramref name="equipment"/> holds.</summary>
    public IEnumerable<ItemBonus> BonusesOf(Equipment equipment)
    {
        ArgumentNullException.ThrowIfNull(equipment);
        return equipment.Items.SelectMany(entry => BonusesOf(entry.Key, entry.Value));
    }

    /// <summary>What the equipment adds to <paramref name="property"/>, all of it innate.</summary>
    public float PropertyBonus(Equipment equipment, PropertyType property) =>
        BonusesOf(equipment).OfType<PropertyBonus>().Where(bonus => bonus.Property == property).Sum(bonus => bonus.Amount);

    /// <summary>The levels the equipment adds to <paramref name="skill"/>.</summary>
    public float SkillLevelBonus(Equipment equipment, SkillType skill) =>
        BonusesOf(equipment).OfType<SkillLevelBonus>().Where(bonus => bonus.Skill == skill).Sum(bonus => bonus.Amount);

    private IReadOnlyList<ItemBonus> OffhandBonuses(IEquipmentInstance item, int levelsAbove) => item switch
    {
        SlottedEquipmentInstance { Kind: EquipmentKind.Shield } =>
            [new SkillLevelBonus(SkillType.Parry, levelsAbove * config.ShieldParryLevelsPerLevel)],
        SlottedEquipmentInstance { Kind: EquipmentKind.Catalyst } =>
            [new PropertyBonus(PropertyType.PowerAttack, levelsAbove * config.CatalystPowerAttackPerLevel)],
        // An offhand weapon gives nothing yet: undecided.
        _ => []
    };
}
