using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>
/// The bonuses an equipped item gives for its level above the first (Ramiro, 2026-12-14). Each Property comes from one
/// slot type only, the two ring slots being the one exception. The bonuses of the slots other than the main hand and the
/// off hand are character bonuses: they count as innate bonuses, so they add up with each other and with the other innate
/// bonuses. What a main hand or off hand item gives is not a character bonus but the item's own stat for the actions made
/// with it: a weapon's bonus applies only to the attacks made with that weapon, a catalyst's to the power tests and a
/// shield's to its own defense.
/// </summary>
public sealed class ItemLevelBonusRules(ItemLevelBonusConfig config, AttackSpeedConfig? attackSpeed = null)
{
    public static ItemLevelBonusRules Default { get; } = new(ItemLevelBonusConfig.Default);

    /// <summary>What an attack speed point is worth and how many points each Agility level gives, carried here so combat reads them from the creature.</summary>
    public AttackSpeedConfig AttackSpeed { get; } = attackSpeed ?? AttackSpeedConfig.Default;

    /// <summary>The bonuses of <paramref name="item"/> worn in <paramref name="slot"/>, none for a level 1 item.</summary>
    public IReadOnlyList<ItemBonus> BonusesOf(EquipmentSlot slot, IEquipmentInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item is SlottedEquipmentInstance { Shield: not null } shield)
        {
            // A shield gives its Parry from level 1: its size sets it, so it is not a bonus for the levels above the first.
            return [new SkillLevelBonus(SkillType.Parry, shield.ParryLevels)];
        }

        var levelsAbove = item.Level - 1;
        if (levelsAbove <= 0)
        {
            return [];
        }

        if (item is WeaponInstance weapon)
        {
            return WeaponBonuses(weapon, levelsAbove);
        }

        return slot switch
        {
            EquipmentSlot.Offhand => OffhandBonuses(item, levelsAbove),
            EquipmentSlot.Chest => [new PropertyBonus(PropertyType.Evasion, levelsAbove * config.ChestEvasionPerLevel)],
            EquipmentSlot.Head => [new PropertyBonus(PropertyType.PowerDefense, levelsAbove * config.HeadPowerDefensePerLevel)],
            EquipmentSlot.Neck => [new PropertyBonus(PropertyType.SpiritPoints, levelsAbove * config.NeckSpiritPointsPerLevel)],
            EquipmentSlot.FingerLeft or EquipmentSlot.FingerRight =>
                [new PropertyBonus(PropertyType.SpecialPower, levelsAbove * config.RingSpecialPowerPerLevel)],
            EquipmentSlot.Waist => [new PropertyBonus(PropertyType.Resiliense, levelsAbove * config.WaistResiliensePerLevel)],
            EquipmentSlot.Wrist => [new PropertyBonus(PropertyType.Critical, levelsAbove * config.WristCriticalPerLevel)],
            EquipmentSlot.Feet => [new PropertyBonus(PropertyType.AttackSpeed, levelsAbove * config.FeetAttackSpeedPerLevel)],
            EquipmentSlot.Hand => [new PropertyBonus(PropertyType.SpecialHit, levelsAbove * config.HandSpecialHitPerLevel)],
            // Extra gives nothing.
            _ => []
        };
    }

    /// <summary>
    /// Every character bonus of everything <paramref name="equipment"/> holds. Main hand and off hand items are left out: what
    /// they give is their own stat for the actions made with them, see <see cref="WeaponBonus"/> and <see cref="OffhandPropertyBonus"/>.
    /// </summary>
    public IEnumerable<ItemBonus> BonusesOf(Equipment equipment)
    {
        ArgumentNullException.ThrowIfNull(equipment);
        return equipment.Items
            .Where(entry => entry.Key is not (EquipmentSlot.MainHand or EquipmentSlot.Offhand))
            .SelectMany(entry => BonusesOf(entry.Key, entry.Value));
    }

    /// <summary>What the level of <paramref name="weapon"/> adds to <paramref name="property"/> for the attacks made with it only.</summary>
    public float WeaponBonus(WeaponInstance weapon, PropertyType property)
    {
        ArgumentNullException.ThrowIfNull(weapon);
        return WeaponBonuses(weapon, weapon.Level - 1).OfType<PropertyBonus>().Where(bonus => bonus.Property == property).Sum(bonus => bonus.Amount);
    }

    /// <summary>What the off hand item adds to <paramref name="property"/> as its own stat (a catalyst's SpecialHit), not as a character bonus.</summary>
    public float OffhandPropertyBonus(Equipment equipment, PropertyType property) =>
        OffhandBonuses(equipment).OfType<PropertyBonus>().Where(bonus => bonus.Property == property).Sum(bonus => bonus.Amount);

    /// <summary>The levels the off hand item adds to <paramref name="skill"/> as its own stat (a shield's Parry).</summary>
    public float OffhandSkillLevel(Equipment equipment, SkillType skill) =>
        OffhandBonuses(equipment).OfType<SkillLevelBonus>().Where(bonus => bonus.Skill == skill).Sum(bonus => bonus.Amount);

    /// <summary>What the equipment adds to <paramref name="property"/>, all of it innate.</summary>
    public float PropertyBonus(Equipment equipment, PropertyType property) =>
        BonusesOf(equipment).OfType<PropertyBonus>().Where(bonus => bonus.Property == property).Sum(bonus => bonus.Amount);

    private IReadOnlyList<ItemBonus> OffhandBonuses(Equipment equipment) =>
        equipment.Items.Where(entry => entry.Key == EquipmentSlot.Offhand).SelectMany(entry => BonusesOf(entry.Key, entry.Value)).ToArray();

    /// <summary>The AttackDamage a weapon gets for its level is multiplied by its size's damage multiplier (Ramiro, 2026-12-15).</summary>
    private IReadOnlyList<ItemBonus> WeaponBonuses(WeaponInstance weapon, int levelsAbove) => levelsAbove <= 0
        ? []
        : [
            new PropertyBonus(PropertyType.AttackSpeed, levelsAbove * config.WeaponAttackSpeedPerLevel),
            new PropertyBonus(PropertyType.Hit, levelsAbove * config.WeaponHitPerLevel),
            new PropertyBonus(PropertyType.AttackDamage,
                levelsAbove * (config.WeaponAttackDamagePerLevel + config.WeaponExtraAttackDamagePerLevel) * weapon.Stats.DamageMultiplier)];

    private IReadOnlyList<ItemBonus> OffhandBonuses(IEquipmentInstance item, int levelsAbove) => item switch
    {
        SlottedEquipmentInstance { Kind: EquipmentKind.Catalyst } =>
            [new PropertyBonus(PropertyType.SpecialHit, levelsAbove * config.CatalystSpecialHitPerLevel)],
        _ => []
    };
}
