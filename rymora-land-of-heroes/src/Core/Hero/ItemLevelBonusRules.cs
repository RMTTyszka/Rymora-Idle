using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>
/// The bonuses an equipped item gives for its level above the first (Ramiro, 2026-12-14). Each Property comes from one
/// slot type only, the two ring slots being the one exception. They count as innate bonuses, so they add up with each
/// other and with the other innate bonuses. The exception is a weapon's bonus: it is not global, it applies only to the
/// attacks made with that weapon, whether it is held in the main hand or the off hand.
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

        if (item is WeaponInstance)
        {
            return WeaponBonuses(levelsAbove);
        }

        return slot switch
        {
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

    /// <summary>
    /// Every global bonus of everything <paramref name="equipment"/> holds. The bonuses of the weapons are left out: they belong to
    /// the attacks of each weapon, see <see cref="WeaponBonus"/>.
    /// </summary>
    public IEnumerable<ItemBonus> BonusesOf(Equipment equipment)
    {
        ArgumentNullException.ThrowIfNull(equipment);
        return equipment.Items
            .Where(entry => entry.Value is not WeaponInstance)
            .SelectMany(entry => BonusesOf(entry.Key, entry.Value));
    }

    /// <summary>What the level of <paramref name="weapon"/> adds to <paramref name="property"/> for the attacks made with it only.</summary>
    public float WeaponBonus(WeaponInstance weapon, PropertyType property)
    {
        ArgumentNullException.ThrowIfNull(weapon);
        return WeaponBonuses(weapon.Level - 1).OfType<PropertyBonus>().Where(bonus => bonus.Property == property).Sum(bonus => bonus.Amount);
    }

    /// <summary>What the equipment adds to <paramref name="property"/>, all of it innate.</summary>
    public float PropertyBonus(Equipment equipment, PropertyType property) =>
        BonusesOf(equipment).OfType<PropertyBonus>().Where(bonus => bonus.Property == property).Sum(bonus => bonus.Amount);

    /// <summary>The levels the equipment adds to <paramref name="skill"/>.</summary>
    public float SkillLevelBonus(Equipment equipment, SkillType skill) =>
        BonusesOf(equipment).OfType<SkillLevelBonus>().Where(bonus => bonus.Skill == skill).Sum(bonus => bonus.Amount);

    private IReadOnlyList<ItemBonus> WeaponBonuses(int levelsAbove) => levelsAbove <= 0
        ? []
        : [
            new PropertyBonus(PropertyType.Hit, levelsAbove * config.WeaponHitPerLevel),
            new PropertyBonus(PropertyType.AttackDamage,
                levelsAbove * (config.WeaponAttackDamagePerLevel + config.WeaponExtraAttackDamagePerLevel))];

    private IReadOnlyList<ItemBonus> OffhandBonuses(IEquipmentInstance item, int levelsAbove) => item switch
    {
        SlottedEquipmentInstance { Kind: EquipmentKind.Shield } =>
            [new SkillLevelBonus(SkillType.Parry, levelsAbove * config.ShieldParryLevelsPerLevel)],
        SlottedEquipmentInstance { Kind: EquipmentKind.Catalyst } =>
            [new PropertyBonus(PropertyType.PowerAttack, levelsAbove * config.CatalystPowerAttackPerLevel)],
        _ => []
    };
}
