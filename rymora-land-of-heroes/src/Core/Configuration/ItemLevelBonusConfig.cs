namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>
/// What each level of an equipped item above the first gives, per slot. Which Property a slot gives is a rule fixed by
/// <see cref="Hero.ItemLevelBonusRules"/>; only the amount per level is tuned here. The weapon and feet attack speed values are
/// attack speed points (<see cref="AttackSpeedConfig"/> says what a point is worth): the weapon's speeds up the attacks of that weapon only.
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
    float WeaponAttackSpeedPerLevel)
{
    public static ItemLevelBonusConfig Default { get; } = new(
        WeaponHitPerLevel: 1, WeaponAttackDamagePerLevel: 2, WeaponExtraAttackDamagePerLevel: 10, ChestEvasionPerLevel: 1,
        ShieldParryLevelsPerLevel: 1, CatalystPowerAttackPerLevel: 1, HandPowerAttackPerLevel: 1, HeadPowerDefensePerLevel: 1, NeckSpiritPointsPerLevel: 1,
        RingPowerDamagePerLevel: 1, WaistResiliensePerLevel: 1, WristCriticalPerLevel: 1, FeetAttackSpeedPerLevel: 1,
        WeaponAttackSpeedPerLevel: 1);

    public bool IsValid() => new[]
    {
        WeaponHitPerLevel, WeaponAttackDamagePerLevel, WeaponExtraAttackDamagePerLevel, ChestEvasionPerLevel, ShieldParryLevelsPerLevel,
        CatalystPowerAttackPerLevel, HandPowerAttackPerLevel, HeadPowerDefensePerLevel, NeckSpiritPointsPerLevel, RingPowerDamagePerLevel,
        WaistResiliensePerLevel, WristCriticalPerLevel, FeetAttackSpeedPerLevel, WeaponAttackSpeedPerLevel
    }.All(value => float.IsFinite(value) && value >= 0);
}
