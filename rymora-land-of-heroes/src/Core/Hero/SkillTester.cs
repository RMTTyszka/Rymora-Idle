using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>
/// Outcome of one skill test: the die, the total with the hero's points and the difficulty it had to beat. A total
/// equal to the difficulty fails.
/// </summary>
public readonly record struct SkillTestResult(int Roll, float Total, float Difficulty)
{
    public bool Passed => Total > Difficulty;

    /// <summary>How far the total landed above (positive) or below (negative) the difficulty.</summary>
    public float Margin => Total - Difficulty;

    /// <summary>What the test adds to a training or to a study: how far its total exceeded the difficulty, in whole points.</summary>
    public int Progress => (int)MathF.Floor(Math.Max(0, Margin));
}

/// <summary>
/// Rolls the test every skill shares: 1 to 100 plus the points of the skill and of its attribute, as its profile scores
/// them, against the profile's difficulty for the target's level. A hero's skill and attribute may improve every time the
/// test passes. These tests happen outside combat, so the attribute counts the effects the hero carries beyond combat.
/// </summary>
public sealed class SkillTester
{
    public const int RollMinimum = 1;
    public const int RollMaximum = 100;

    private readonly SkillTestConfig _config;
    private readonly SkillTestProfile _profile;
    private readonly IRandomSource _random;
    private readonly IRandomSource _progressionRandom;

    /// <summary>Scores its tests by <paramref name="profile"/>, which is the general profile of <paramref name="config"/> unless given.</summary>
    public SkillTester(SkillTestConfig config, IRandomSource random, IRandomSource progressionRandom, SkillTestProfile? profile = null)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _profile = profile ?? config.General;
        _random = random ?? throw new ArgumentNullException(nameof(random));
        _progressionRandom = progressionRandom ?? throw new ArgumentNullException(nameof(progressionRandom));
    }

    /// <summary>
    /// Rolls <paramref name="skill"/> for <paramref name="hero"/> against <paramref name="targetLevel"/> and records the
    /// test as <paramref name="kind"/>, followed by any progression it caused. A passed test may raise the skill and its
    /// attribute up to <paramref name="progressionLevel"/>, which is the target's level unless given, with their usual chance
    /// times <paramref name="progressionChanceMultiplier"/>.
    /// </summary>
    public SkillTestResult Roll(Creature hero, SkillType skill, float targetLevel, RollKind kind,
        Action<RollResult>? record = null, string? subject = null, float? progressionLevel = null, float progressionChanceMultiplier = 1,
        bool allowUnpairedSkill = false)
    {
        var roll = _random.NextInclusive(RollMinimum, RollMaximum);
        var attribute = GetPairedAttribute(skill, allowUnpairedSkill);
        var result = new SkillTestResult(roll, _profile.GetTotal(roll, GetPoints(hero, skill, attribute)), _profile.GetDifficulty(targetLevel));
        record?.Invoke(new RollResult(kind, roll, RollMinimum, RollMaximum, result.Total, result.Difficulty, result.Passed,
            Actor: hero.Name, Subject: subject ?? skill.ToString(), Detail: DescribeTest(hero, skill, attribute, targetLevel)));
        if (result.Passed)
        {
            Train(hero, skill, attribute, progressionLevel ?? targetLevel, progressionChanceMultiplier, record);
        }

        return result;
    }

    /// <summary>Chance, from 0 to 1, that a test passes.</summary>
    public float GetSuccessChance(Creature hero, SkillType skill, float targetLevel, bool allowUnpairedSkill = false)
    {
        var attribute = GetPairedAttribute(skill, allowUnpairedSkill);
        var highestFailingRoll = _profile.GetDifficulty(targetLevel) - _profile.GetTotal(0, GetPoints(hero, skill, attribute));
        return 1 - CountRollsAtMost(MathF.Floor(highestFailingRoll)) / RollMaximum;
    }

    /// <summary>Average of how far a test lands above the difficulty, counting every miss as zero.</summary>
    public float GetAverageMargin(Creature hero, SkillType skill, float targetLevel)
    {
        var bonus = _profile.GetTotal(0, GetPoints(hero, skill, _config.GetAttribute(skill))) - _profile.GetDifficulty(targetLevel);
        var sum = 0f;
        for (var roll = RollMinimum; roll <= RollMaximum; roll++)
        {
            sum += Math.Max(0, roll + bonus);
        }

        return sum / (RollMaximum - RollMinimum + 1);
    }

    private RollDetail DescribeTest(Creature hero, SkillType skill, AttributeType? attribute, float targetLevel) =>
        RollDetails.Of(hero, targetLevel, skill, attribute, RollDetail.TermsOf(
            ("skillPoints", hero.Skills[skill].Points),
            ("attributePoints", attribute is { } paired ? hero.AttributePointsOutOfCombat(paired) : 0),
            ("pointsMultiplier", _profile.PointsMultiplier),
            ("baseDifficulty", _profile.BaseDifficulty),
            ("difficultyPerLevel", _profile.DifficultyPerLevel)));

    private static float CountRollsAtMost(float roll) => Math.Clamp(roll - RollMinimum + 1, 0, RollMaximum - RollMinimum + 1);

    private AttributeType? GetPairedAttribute(SkillType skill, bool allowUnpairedSkill) =>
        allowUnpairedSkill && !_config.Attributes.ContainsKey(skill) ? null : _config.GetAttribute(skill);

    private static float GetPoints(Creature hero, SkillType skill, AttributeType? attribute) =>
        hero.Skills[skill].Points + (attribute is { } paired ? hero.AttributePointsOutOfCombat(paired) : 0);

    private void Train(Creature hero, SkillType skill, AttributeType? attribute, float targetLevel, float chanceMultiplier, Action<RollResult>? record)
    {
        if (StatProgression.TrainSkill(hero.Skills[skill], targetLevel, _progressionRandom, _config.StatGain, chanceMultiplier) is { } skillRoll)
        {
            record?.Invoke(skillRoll.MadeBy(hero, skill.ToString()));
        }

        if (attribute is { } paired
            && StatProgression.TrainAttribute(hero, paired, targetLevel, _progressionRandom, _config.StatGain, chanceMultiplier) is { } attributeRoll)
        {
            record?.Invoke(attributeRoll.MadeBy(hero, paired.ToString()));
        }
    }
}
