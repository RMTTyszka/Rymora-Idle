using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>
/// Outcome of one skill test: the die, the total with the hero's points and the difficulty it had to beat. A total
/// equal to the difficulty fails, so a hero of the target's level passes exactly half of the tests.
/// </summary>
public readonly record struct SkillTestResult(int Roll, float Total, float Difficulty)
{
    public bool Passed => Total > Difficulty;

    /// <summary>How far the total landed above (positive) or below (negative) the difficulty.</summary>
    public float Margin => Total - Difficulty;
}

/// <summary>
/// Rolls the test every skill shares: 1 to 100 plus the points of the skill and of its attribute against the difficulty
/// of the target's level. A hero's skill and attribute may improve every time the test passes.
/// </summary>
public sealed class SkillTester
{
    public const int RollMinimum = 1;
    public const int RollMaximum = 100;

    private readonly SkillTestConfig _config;
    private readonly IRandomSource _random;
    private readonly IRandomSource _progressionRandom;

    public SkillTester(SkillTestConfig config, IRandomSource random, IRandomSource progressionRandom)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _random = random ?? throw new ArgumentNullException(nameof(random));
        _progressionRandom = progressionRandom ?? throw new ArgumentNullException(nameof(progressionRandom));
    }

    /// <summary>
    /// Rolls <paramref name="skill"/> for <paramref name="hero"/> against <paramref name="targetLevel"/> and records the
    /// test as <paramref name="kind"/>, followed by any progression it caused. A passed test may raise the skill and its
    /// attribute up to <paramref name="progressionLevel"/>, which is the target's level unless given.
    /// </summary>
    public SkillTestResult Roll(Creature hero, SkillType skill, float targetLevel, RollKind kind,
        Action<RollResult>? record = null, string? subject = null, float? progressionLevel = null)
    {
        var roll = _random.NextInclusive(RollMinimum, RollMaximum);
        var result = new SkillTestResult(roll, roll + GetPoints(hero, skill), _config.GetDifficulty(targetLevel));
        record?.Invoke(new RollResult(kind, roll, RollMinimum, RollMaximum, result.Total, result.Difficulty, result.Passed,
            Actor: hero.Name, Subject: subject ?? skill.ToString()));
        if (result.Passed)
        {
            Train(hero, skill, progressionLevel ?? targetLevel, record);
        }

        return result;
    }

    /// <summary>Chance, from 0 to 1, that a test passes.</summary>
    public float GetSuccessChance(Creature hero, SkillType skill, float targetLevel)
    {
        var highestFailingRoll = _config.GetDifficulty(targetLevel) - GetPoints(hero, skill);
        return 1 - CountRollsAtMost(MathF.Floor(highestFailingRoll)) / RollMaximum;
    }

    /// <summary>Chance, from 0 to 1, that a test misses the difficulty by more than <paramref name="margin"/>.</summary>
    public float GetChanceOfMissingBy(Creature hero, SkillType skill, float targetLevel, float margin)
    {
        var lowestSafeRoll = _config.GetDifficulty(targetLevel) - margin - GetPoints(hero, skill);
        return CountRollsAtMost(MathF.Ceiling(lowestSafeRoll) - 1) / RollMaximum;
    }

    /// <summary>Average of how far a test lands above the difficulty, counting every miss as zero.</summary>
    public float GetAverageMargin(Creature hero, SkillType skill, float targetLevel)
    {
        var bonus = GetPoints(hero, skill) - _config.GetDifficulty(targetLevel);
        var sum = 0f;
        for (var roll = RollMinimum; roll <= RollMaximum; roll++)
        {
            sum += Math.Max(0, roll + bonus);
        }

        return sum / (RollMaximum - RollMinimum + 1);
    }

    private static float CountRollsAtMost(float roll) => Math.Clamp(roll - RollMinimum + 1, 0, RollMaximum - RollMinimum + 1);

    private float GetPoints(Creature hero, SkillType skill) =>
        hero.Skills[skill].Points + hero.Attributes[_config.GetAttribute(skill)].Points;

    private void Train(Creature hero, SkillType skill, float targetLevel, Action<RollResult>? record)
    {
        if (StatProgression.TrainSkill(hero.Skills[skill], targetLevel, _progressionRandom) is { } skillRoll)
        {
            record?.Invoke(skillRoll with { Actor = hero.Name, Subject = skill.ToString() });
        }

        var attribute = _config.GetAttribute(skill);
        if (StatProgression.TrainAttribute(hero, attribute, targetLevel, _progressionRandom) is { } attributeRoll)
        {
            record?.Invoke(attributeRoll with { Actor = hero.Name, Subject = attribute.ToString() });
        }
    }
}
