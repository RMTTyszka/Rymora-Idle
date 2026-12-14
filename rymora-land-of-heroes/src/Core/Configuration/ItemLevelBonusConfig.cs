namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>
/// What each level of an equipped item above the first gives, per slot. Which Property a slot gives is a rule fixed by
/// <see cref="Hero.ItemLevelBonusRules"/>; only the amount per level is tuned here. The two attack speed values are percents
/// (2 is 2%): the one of a weapon level speeds up the attacks of that weapon, the one of an Agility level speeds up every weapon.
/// </summary>
public sealed record ItemLevelBonusConfig(
    float WeaponHitPerLevel,
    float WeaponAttackDamagePerLevel,
    float WeaponExtraAttackDamagePerLevel,
    float ChestEvasionPerLevel,
    float ShieldParryLevelsPerLevel,
    float CatalystPowerAttackPerLevel,
    float HandPowerAttackPerLevel,
    float HeadPowerDefensePerLevel,
    float NeckSpiritPointsPerLevel,
    float RingPowerDamagePerLevel,
    float WaistResiliensePerLevel,
    float WristCriticalPerLevel,
    float FeetAttackSpeedPerLevel,
    float WeaponAttackSpeedPercentPerLevel,
    float AgilityAttackSpeedPercentPerLevel)
{
    public static ItemLevelBonusConfig Default { get; } = new(
        WeaponHitPerLevel: 1, WeaponAttackDamagePerLevel: 2, WeaponExtraAttackDamagePerLevel: 10, ChestEvasionPerLevel: 1,
        ShieldParryLevelsPerLevel: 1, CatalystPowerAttackPerLevel: 1, HandPowerAttackPerLevel: 1, HeadPowerDefensePerLevel: 1, NeckSpiritPointsPerLevel: 1,
        RingPowerDamagePerLevel: 1, WaistResiliensePerLevel: 1, WristCriticalPerLevel: 1, FeetAttackSpeedPerLevel: 1,
        WeaponAttackSpeedPercentPerLevel: 2, AgilityAttackSpeedPercentPerLevel: 2);

    public bool IsValid() => new[]
    {
        WeaponHitPerLevel, WeaponAttackDamagePerLevel, WeaponExtraAttackDamagePerLevel, ChestEvasionPerLevel, ShieldParryLevelsPerLevel,
        CatalystPowerAttackPerLevel, HandPowerAttackPerLevel, HeadPowerDefensePerLevel, NeckSpiritPointsPerLevel, RingPowerDamagePerLevel,
        WaistResiliensePerLevel, WristCriticalPerLevel, FeetAttackSpeedPerLevel, WeaponAttackSpeedPercentPerLevel, AgilityAttackSpeedPercentPerLevel
    }.All(value => float.IsFinite(value) && value >= 0);
}
