using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Discovery;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>
/// Studying a monster is a Lore test against the difficulty of a first level target, taken by every living hero for each
/// monster killed. What the test's total exceeded that difficulty by (a failure adds 0) accumulates as the monster's
/// progress, with no cap, and each <see cref="BestiaryTier"/> is revealed once the progress reaches its threshold. A
/// passed test may raise Lore and Wisdom up to <see cref="ProgressionLevel"/>.
/// </summary>
public sealed record BestiaryConfig(int Attributes, int Skills, int Weaknesses, int Everything, float ProgressionLevel)
{
    public const float TestLevel = SkillTestConfig.FirstLevel;

    public static BestiaryConfig Default { get; } = new(Attributes: 150, Skills: 300, Weaknesses: 500, Everything: 800, ProgressionLevel: 20);

    public bool IsValid() => Attributes > 0 && Skills > 0 && Weaknesses > 0 && Everything > 0
        && float.IsFinite(ProgressionLevel) && ProgressionLevel >= 0;

    public int GetThreshold(BestiaryTier tier) => tier switch
    {
        BestiaryTier.Attributes => Attributes,
        BestiaryTier.Skills => Skills,
        BestiaryTier.Weaknesses => Weaknesses,
        BestiaryTier.Everything => Everything,
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Unknown bestiary tier.")
    };

    /// <summary>Progress one test adds: how far its total exceeded the difficulty, in whole points.</summary>
    public static int GetProgress(SkillTestResult test) => (int)MathF.Floor(Math.Max(0, test.Margin));
}
