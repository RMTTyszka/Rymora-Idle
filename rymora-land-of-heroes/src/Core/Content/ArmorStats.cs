namespace RymoraLandOfHeroes.Core.Content;

/// <summary>Defense numbers of an armor: a game rule fixed by the armor category, never content data.</summary>
public sealed record ArmorStats(float Protection, float Evasion)
{
    private static readonly ArmorStats Light = new(Protection: 3, Evasion: 10);
    private static readonly ArmorStats Medium = new(Protection: 5, Evasion: 5);
    private static readonly ArmorStats Heavy = new(Protection: 14, Evasion: 0);

    public static ArmorStats For(ArmorCategory category) => category switch
    {
        ArmorCategory.Light => Light,
        ArmorCategory.Medium => Medium,
        ArmorCategory.Heavy => Heavy,
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown armor category.")
    };
}
