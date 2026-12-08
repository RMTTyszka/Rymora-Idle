using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Combat;

public sealed class WeaponCooldown
{
    public WeaponCooldown(WeaponInstance weapon, float attackSpeedBonus)
        : this(weapon, attackSpeedBonus, totalCooldownOverride: null)
    {
    }

    private WeaponCooldown(WeaponInstance weapon, float attackSpeedBonus, float? totalCooldownOverride)
    {
        Weapon = weapon;
        TotalCooldown = totalCooldownOverride ?? CalculateTotalCooldown(weapon, attackSpeedBonus);
        CurrentCooldown = TotalCooldown;
    }

    public WeaponInstance Weapon { get; }
    public float CurrentCooldown { get; private set; }
    public float TotalCooldown { get; private set; }
    public float Progress => TotalCooldown <= 0 ? 1 : Math.Clamp(1 - CurrentCooldown / TotalCooldown, 0, 1);
    public bool IsReady => CurrentCooldown <= 0;

    public void Tick(float deltaTime)
    {
        if (deltaTime < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaTime), "Delta time cannot be negative.");
        }

        CurrentCooldown = Math.Max(0, CurrentCooldown - deltaTime);
    }

    public void Reset()
    {
        CurrentCooldown = TotalCooldown;
    }

    /// <summary>Changes the attack speed bonus the cooldown follows, keeping how far along the cooldown is.</summary>
    internal void ChangeAttackSpeed(float fromBonus, float toBonus)
    {
        var factor = (1 + fromBonus) / (1 + toBonus);
        TotalCooldown *= factor;
        CurrentCooldown *= factor;
    }

    internal void StartWithProgress(float progress) => CurrentCooldown = TotalCooldown * (1 - progress);

    public static WeaponCooldown Restore(WeaponInstance weapon, float currentCooldown, float totalCooldown)
    {
        if (!float.IsFinite(currentCooldown) || !float.IsFinite(totalCooldown) || currentCooldown < 0 || totalCooldown < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(currentCooldown), "Cooldown values cannot be negative.");
        }

        var cooldown = new WeaponCooldown(weapon, attackSpeedBonus: 0, totalCooldownOverride: totalCooldown);
        cooldown.CurrentCooldown = currentCooldown;
        return cooldown;
    }

    public static float CalculateTotalCooldown(WeaponTemplate weapon, float attackSpeedBonus)
    {
        var divisor = 1 + attackSpeedBonus;
        if (divisor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(attackSpeedBonus), "AttackSpeed bonus cannot reduce cooldown divisor to zero or below.");
        }

        return weapon.Stats.AttackSpeed / divisor;
    }
}
