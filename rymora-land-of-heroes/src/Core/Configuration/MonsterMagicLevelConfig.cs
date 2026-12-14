using RymoraLandOfHeroes.Core.Common;

namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>One outcome of the magic level roll: the item level is the monster level plus <paramref name="LevelOffset"/>.</summary>
public sealed record MagicLevelChance(int LevelOffset, float ChancePercent);

/// <summary>
/// The level of each piece of monster gear, rolled per slot against the monster level. Whatever the listed chances leave
/// over gives a level 1 item, and a result below 1 becomes 1. There is no upper limit.
/// </summary>
public sealed record MonsterMagicLevelConfig(IReadOnlyList<MagicLevelChance> Chances)
{
    private const int LowestItemLevel = 1;
    private const int RollStepsPerPercent = 100;
    private const int RollSteps = 100 * RollStepsPerPercent;

    public static MonsterMagicLevelConfig Default { get; } = new([
        new(2, 0.5f), new(1, 2.5f), new(0, 7), new(-1, 10), new(-2, 15)]);

    public bool IsValid() => Chances is not null
        && Chances.All(chance => chance is not null && float.IsFinite(chance.ChancePercent) && chance.ChancePercent >= 0)
        && Chances.Sum(chance => chance.ChancePercent) <= 100;

    /// <summary>The item level of one slot of a monster of <paramref name="monsterLevel"/>.</summary>
    public int Roll(IRandomSource random, int monsterLevel)
    {
        ArgumentNullException.ThrowIfNull(random);
        var roll = random.NextInclusive(1, RollSteps);
        var upperBound = 0f;
        foreach (var (offset, percent) in Chances.Select(chance => (chance.LevelOffset, chance.ChancePercent)))
        {
            upperBound += percent * RollStepsPerPercent;
            if (roll <= upperBound)
            {
                return Math.Max(LowestItemLevel, monsterLevel + offset);
            }
        }

        return LowestItemLevel;
    }
}
