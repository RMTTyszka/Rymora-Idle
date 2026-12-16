namespace RymoraLandOfHeroes.Core.Content;

/// <summary>
/// What makes up for the damage a Superior or an Elite loses by being one monster instead of several. Each one scales with the
/// multiplier of the rank.
/// </summary>
[Flags]
public enum MonsterRankAbilities
{
    None = 0,

    /// <summary>Each weapon attack hits as many targets as the multiplier of the rank, in order of aggro.</summary>
    Area = 1,

    /// <summary>The attack speed is multiplied by the multiplier of the rank.</summary>
    Fast = 2,

    /// <summary>One more main-hand weapon for each point of the multiplier beyond the first, each with its own cooldown.</summary>
    ExtraWeapons = 4
}
