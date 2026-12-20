namespace RymoraLandOfHeroes.Core.Content;

/// <summary>
/// Defense numbers of a shield: a game rule fixed by the shield size, never content data (Ramiro, 2026-12-19).
/// <paramref name="ParryPerLevel"/> is the levels of Parry the shield gives for each of its item levels, and
/// <paramref name="HitPenalty"/> the points of Hit its bearer loses on every attack.
/// </summary>
public sealed record ShieldStats(float ParryPerLevel, float HitPenalty)
{
    private static readonly ShieldStats Light = new(ParryPerLevel: 1, HitPenalty: 0);
    private static readonly ShieldStats Medium = new(ParryPerLevel: 3, HitPenalty: 5);
    private static readonly ShieldStats Heavy = new(ParryPerLevel: 5, HitPenalty: 10);

    public static ShieldStats For(ShieldSize size) => size switch
    {
        ShieldSize.Light => Light,
        ShieldSize.Medium => Medium,
        ShieldSize.Heavy => Heavy,
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, "Unknown shield size.")
    };
}
