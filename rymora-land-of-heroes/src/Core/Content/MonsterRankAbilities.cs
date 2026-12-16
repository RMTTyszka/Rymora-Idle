namespace RymoraLandOfHeroes.Core.Content;

/// <summary>
/// What makes up for the damage a Superior or an Elite loses by being one monster instead of several. Each one scales with the
/// slots the rank takes up.
/// </summary>
[Flags]
public enum MonsterRankAbilities
{
    None = 0,

    /// <summary>Each weapon attack hits as many targets as the monster has slots, in order of aggro.</summary>
    Area = 1,

    /// <summary>The attack speed is multiplied by the slots.</summary>
    Fast = 2,

    /// <summary>One more main-hand weapon for each slot beyond the first, each with its own cooldown.</summary>
    ExtraWeapons = 4
}
