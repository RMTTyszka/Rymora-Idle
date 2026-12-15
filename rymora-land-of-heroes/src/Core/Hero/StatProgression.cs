using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;

namespace RymoraLandOfHeroes.Core.Hero;

internal static class StatProgression
{
    private const int RollMaximum = 10_000;

    /// <param name="chanceMultiplier">Scales the chance to gain the point, such as for a gathering cycle longer than usual.</param>
    internal static RollResult? TrainSkill(StatInstance skill, float challengeLevel, IRandomSource random,
        StatGainConfig settings, float chanceMultiplier = 1) =>
        TryGainPoint(skill, challengeLevel, settings.SkillDifficulty, RollKind.SkillProgression, random, settings, chanceMultiplier);

    internal static RollResult? TrainAttribute(Creature creature, AttributeType attribute, float challengeLevel, IRandomSource random,
        StatGainConfig settings, float chanceMultiplier = 1)
    {
        var roll = TryGainPoint(creature.Attributes[attribute], challengeLevel, settings.AttributeDifficulty, RollKind.AttributeProgression,
            random, settings, chanceMultiplier);
        if (roll is { Success: true } && attribute == AttributeType.Vitality)
        {
            creature.IncreaseMaxLifeForVitalityPoint();
        }

        return roll;
    }

    private static RollResult? TryGainPoint(StatInstance stat, float challengeLevel, float difficulty, RollKind kind, IRandomSource random,
        StatGainConfig settings, float chanceMultiplier)
    {
        var normalizedPoints = stat.Points / settings.PointsPerChallengeLevel;
        if (challengeLevel <= 0 || challengeLevel < MathF.Floor(normalizedPoints))
        {
            return null;
        }

        var threshold = normalizedPoints <= 0 ? settings.FirstPointChancePercent * (RollMaximum / 100f)
            : settings.BaseChancePercent * (RollMaximum / 100f) * chanceMultiplier / (normalizedPoints * difficulty);
        var pointsBefore = stat.Points;
        var value = random.NextInclusive(1, RollMaximum);
        var gained = value <= threshold;
        if (gained)
        {
            stat.AddPoints(1);
        }

        var terms = RollDetail.TermsOf(("pointsBefore", pointsBefore), ("difficulty", difficulty), ("chanceMultiplier", chanceMultiplier));
        return new RollResult(kind, value, 1, RollMaximum, Threshold: threshold, Success: gained,
            Detail: new RollDetail(TargetLevel: challengeLevel, Terms: terms));
    }
}
