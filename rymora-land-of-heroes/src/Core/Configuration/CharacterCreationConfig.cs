using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>
/// How the player builds the starting heroes: how many, the points to distribute on top of the initial attribute and
/// skill points, the highest value one stat can reach before the race (initial points included), and the longest name.
/// </summary>
public sealed record CharacterCreationConfig(
    int HeroCount,
    int AttributePointsToDistribute,
    int MaxAttributeValue,
    int SkillPointsToDistribute,
    int MaxSkillValue,
    int NameMaxLength)
{
    public static CharacterCreationConfig Default { get; } = new(
        HeroCount: 3, AttributePointsToDistribute: 20, MaxAttributeValue: 15,
        SkillPointsToDistribute: 50, MaxSkillValue: 30, NameMaxLength: 50);

    /// <summary>The most points one attribute can take from the player: its maximum value minus the initial points.</summary>
    public int MaxDistributedPointsPerAttribute(ProgressionConfig progression) =>
        (int)(MaxAttributeValue - progression.InitialAttributePoints);

    /// <summary>The most points one skill can take from the player: its maximum value minus the initial points.</summary>
    public int MaxDistributedPointsPerSkill(ProgressionConfig progression) =>
        (int)(MaxSkillValue - progression.InitialSkillPoints);

    public bool IsValid(ProgressionConfig progression) => HeroCount > 0 && NameMaxLength > 0
        && IsValidAllocation(AttributePointsToDistribute, MaxDistributedPointsPerAttribute(progression), Enum.GetValues<AttributeType>().Length)
        && IsValidAllocation(SkillPointsToDistribute, MaxDistributedPointsPerSkill(progression), Enum.GetValues<SkillType>().Length);

    /// <summary>Every point must be spendable: the cap is positive and the stats together can take the whole budget.</summary>
    private static bool IsValidAllocation(int budget, int maxPerStat, int statCount) =>
        budget > 0 && maxPerStat > 0 && maxPerStat <= budget && (long)maxPerStat * statCount >= budget;
}
