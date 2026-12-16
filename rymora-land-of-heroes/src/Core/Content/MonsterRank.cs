namespace RymoraLandOfHeroes.Core.Content;

/// <summary>How much of an encounter a monster takes up (Ramiro, 2026-12-16): a Superior fills two slots and an Elite fills all of them.</summary>
public enum MonsterRank
{
    Normal,
    Superior,
    Elite
}

public static class MonsterRanks
{
    /// <summary>The slots of an encounter. The normal monsters, Superiors and Elites of one encounter never take more than this together.</summary>
    public const int EncounterSlots = 3;

    public static int Slots(this MonsterRank rank) => rank switch
    {
        MonsterRank.Normal => 1,
        MonsterRank.Superior => 2,
        MonsterRank.Elite => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(rank), rank, "Unknown monster rank.")
    };
}
