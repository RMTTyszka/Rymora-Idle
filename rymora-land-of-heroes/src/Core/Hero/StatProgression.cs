using RymoraLandOfHeroes.Core.Common;

namespace RymoraLandOfHeroes.Core.Hero;

internal static class StatProgression
{
    private const float PointsPerChallengeLevel = 5;
    private const float SkillDifficulty = 5;
    private const float AttributeDifficulty = 10;
    private const int RollMaximum = 10_000;

    internal static RollResult? TrainSkill(StatInstance skill, float challengeLevel, IRandomSource random) =>
        TryGainPoint(skill, challengeLevel, SkillDifficulty, RollKind.SkillProgression, random);

    internal static RollResult? TrainAttribute(Creature creature, AttributeType attribute, float challengeLevel, IRandomSource random)
    {
        var roll = TryGainPoint(creature.Attributes[attribute], challengeLevel, AttributeDifficulty, RollKind.AttributeProgression, random);
        if (roll is { Success: true } && attribute == AttributeType.Vitality)
        {
            creature.IncreaseMaxLifeForVitalityPoint();
        }

        return roll;
    }

    private static RollResult? TryGainPoint(StatInstance stat, float challengeLevel, float difficulty, RollKind kind, IRandomSource random)
    {
        var normalizedPoints = stat.Points / PointsPerChallengeLevel;
        if (challengeLevel <= 0 || challengeLevel < MathF.Floor(normalizedPoints))
        {
            return null;
        }

        var chance = normalizedPoints <= 0 ? RollMaximum : 1_000 / (normalizedPoints * difficulty);
        var value = random.NextInclusive(1, RollMaximum);
        var gained = value <= chance;
        if (gained)
        {
            stat.AddPoints(1);
        }

        return new RollResult(kind, value, 1, RollMaximum, Threshold: chance, Success: gained);
    }
}
