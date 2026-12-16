namespace RymoraLandOfHeroes.Core.Content;

/// <summary>How strong a monster is for its kind (Ramiro, 2026-12-16). Every monster counts as one creature in an encounter, whatever its rank.</summary>
public enum MonsterRank
{
    Normal,
    Superior,
    Elite
}

public static class MonsterRanks
{
    /// <summary>What the rank multiplies: the maximum life, and what each ability of the rank gives. A Normal monster multiplies by 1.</summary>
    public static int Multiplier(this MonsterRank rank) => rank switch
    {
        MonsterRank.Normal => 1,
        MonsterRank.Superior => 2,
        MonsterRank.Elite => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(rank), rank, "Unknown monster rank.")
    };
}
