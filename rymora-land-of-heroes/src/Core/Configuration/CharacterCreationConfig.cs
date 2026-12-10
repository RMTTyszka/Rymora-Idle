using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>
/// How the player builds the starting heroes: how many, the points to distribute on top of the initial attribute and
/// skill points, how many of those points one stat can take, and the longest name.
/// </summary>
public sealed record CharacterCreationConfig(
    int HeroCount,
    int AttributePointsToDistribute,
    int MaxDistributedPointsPerAttribute,
    int SkillPointsToDistribute,
    int MaxDistributedPointsPerSkill,
    int NameMaxLength)
{
    public static CharacterCreationConfig Default { get; } = new(
        HeroCount: 3, AttributePointsToDistribute: 20, MaxDistributedPointsPerAttribute: 15,
        SkillPointsToDistribute: 50, MaxDistributedPointsPerSkill: 30, NameMaxLength: 50);

    public bool IsValid() => HeroCount > 0 && NameMaxLength > 0
        && IsValidAllocation(AttributePointsToDistribute, MaxDistributedPointsPerAttribute, Enum.GetValues<AttributeType>().Length)
        && IsValidAllocation(SkillPointsToDistribute, MaxDistributedPointsPerSkill, Enum.GetValues<SkillType>().Length);

    /// <summary>Every point must be spendable: the cap is positive and the stats together can take the whole budget.</summary>
    private static bool IsValidAllocation(int budget, int maxPerStat, int statCount) =>
        budget > 0 && maxPerStat > 0 && maxPerStat <= budget && (long)maxPerStat * statCount >= budget;
}
