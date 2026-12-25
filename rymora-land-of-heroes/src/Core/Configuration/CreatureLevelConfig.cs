using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>
/// How the level of any creature (hero, monster or animal) is worked out from its points (Ramiro, 2026-12-25): the average of
/// its <see cref="SkillCount"/> highest skills plus the average of its <see cref="AttributeCount"/> highest attributes, divided by
/// <see cref="Divisor"/>, rounded down and never below 1.
/// </summary>
public sealed record CreatureLevelConfig(int SkillCount, int AttributeCount, float Divisor)
{
    /// <summary>A point total that a float sum misses by a hair still reaches its level.</summary>
    private const double Tolerance = 0.000001;

    public static CreatureLevelConfig Default { get; } = new(10, 3, 10);

    public bool IsValid() => SkillCount > 0 && AttributeCount > 0 && float.IsFinite(Divisor) && Divisor > 0;

    public int LevelOf(StatBlock<AttributeType> attributes, StatBlock<SkillType> skills)
    {
        var points = AverageOfHighest(skills, SkillCount) + AverageOfHighest(attributes, AttributeCount);
        return Math.Max(1, int.CreateSaturating(Math.Floor(points / Divisor + Tolerance)));
    }

    private static double AverageOfHighest<TStat>(StatBlock<TStat> stats, int count)
        where TStat : struct, Enum =>
        stats.All.Select(pair => (double)pair.Value.Points).OrderDescending().Take(count).DefaultIfEmpty(0).Average();
}
