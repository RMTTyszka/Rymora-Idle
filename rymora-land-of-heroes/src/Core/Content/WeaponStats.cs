namespace RymoraLandOfHeroes.Core.Content;

/// <summary>Combat numbers of a weapon: a game rule fixed by the weapon size, never content data.</summary>
public sealed record WeaponStats(
    float AttackSpeed,
    float BaseDamage,
    float DamageMultiplier,
    float HitModifier,
    float Penetration,
    float CounterPotential)
{
    private static readonly WeaponStats Light = new(
        AttackSpeed: 5, BaseDamage: 13, DamageMultiplier: 1, HitModifier: 0, Penetration: 0, CounterPotential: 15);

    private static readonly WeaponStats Medium = new(
        AttackSpeed: 10, BaseDamage: 13, DamageMultiplier: 2, HitModifier: 0, Penetration: 1, CounterPotential: 10);

    private static readonly WeaponStats Heavy = new(
        AttackSpeed: 13, BaseDamage: 13, DamageMultiplier: 3, HitModifier: 10, Penetration: 8, CounterPotential: 5);

    public static WeaponStats For(WeaponSize size) => size switch
    {
        WeaponSize.Light => Light,
        WeaponSize.Medium => Medium,
        WeaponSize.Heavy => Heavy,
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, "Unknown weapon size.")
    };
}
