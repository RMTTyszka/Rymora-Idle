using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Tests.Balance;

internal sealed record WeaponDpsMeasurement(int Level, WeaponSize WeaponSize, ArmorCategory ArmorCategory, double DamagePerSecond);

/// <summary>
/// Measures the damage per second of each weapon size against each armor category by running the real combat of the
/// Core. Both fighters have the same level, with every attribute and skill at level x points per level; the target
/// never attacks, so only the attacker's weapon is measured. Every matchup uses the same dice, so the tables compare
/// the weapon and armor numbers and not the luck of each run.
/// </summary>
internal sealed class WeaponDpsSimulation(BalanceSettings settings, int attacksPerMatchup, int seed)
{
    private const float TargetLife = 10_000_000;

    /// <summary>A weapon whose attack never comes and that never counterattacks, so the target only defends.</summary>
    private static readonly WeaponInstance IdleWeapon = new("No attack", Level: 1, WeaponSize.Light, WeaponDamageCategory.None)
    {
        Stats = new WeaponStats(AttackSpeed: float.MaxValue, BaseDamage: 0, DamageMultiplier: 0, HitModifier: 0, Penetration: 0,
            CounterPotential: 0)
    };

    public IReadOnlyList<WeaponDpsMeasurement> MeasureAll(IEnumerable<int> levels) =>
        (from level in levels
         from armor in Enum.GetValues<ArmorCategory>()
         from weapon in Enum.GetValues<WeaponSize>()
         select new WeaponDpsMeasurement(level, weapon, armor, MeasureDamagePerSecond(level, weapon, armor)))
        .ToArray();

    public double MeasureDamagePerSecond(int level, WeaponSize weaponSize, ArmorCategory armorCategory)
    {
        var attacker = CreateFighter("Attacker", level,
            new Equipment { MainHand = new WeaponInstance("Weapon", Level: 1, weaponSize, WeaponDamageCategory.Cutting) });
        var target = CreateFighter("Target", level,
            new Equipment { MainHand = IdleWeapon, Chest = new ArmorInstance("Armor", Level: 1, armorCategory) });
        var combat = new CombatInstance([attacker], [target], settings.Combat,
            new SystemRandomSource(seed), NoImprovementRandomSource.Instance, new SystemRandomSource(seed));

        var totalDamage = 0d;
        combat.OnEvent += combatEvent => totalDamage += combatEvent.Damage;

        var secondsBetweenAttacks = WeaponStats.For(weaponSize).AttackSpeed;
        for (var attack = 0; attack < attacksPerMatchup; attack++)
        {
            combat.RunTurn(secondsBetweenAttacks);
        }

        return totalDamage / (attacksPerMatchup * (double)secondsBetweenAttacks);
    }

    private Creature CreateFighter(string name, int level, Equipment equipment)
    {
        var points = level * settings.PointsPerLevel;
        return new Creature(name,
            StatBlock<AttributeType>.Create(points, settings.Progression.AttributeValueDivisor),
            StatBlock<SkillType>.Create(points, settings.Progression.SkillValueDivisor),
            StatBlock<PropertyType>.Create(0, 1),
            equipment,
            new LifeConfig(TargetLife, VitalityLifeMultiplier: 0),
            level: level);
    }
}
