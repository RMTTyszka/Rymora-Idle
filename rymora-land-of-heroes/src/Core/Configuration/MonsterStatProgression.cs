using System.Collections.Frozen;

namespace RymoraLandOfHeroes.Core.Configuration;

public sealed class MonsterStatProgression
{
    private readonly int _pointsPerLevel;
    private readonly FrozenDictionary<int, RollRange> _ranges;

    public MonsterStatProgression(int pointsPerLevel, IReadOnlyDictionary<int, RollRange> ranges)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pointsPerLevel);
        foreach (var (level, range) in ranges)
        {
            if (level <= 0 || range.Min < 0 || range.Min > range.Max)
            {
                throw new ArgumentException($"Invalid monster stat roll range for level {level}.", nameof(ranges));
            }
        }

        _pointsPerLevel = pointsPerLevel;
        _ranges = ranges.ToFrozenDictionary();
    }

    public RollRange GetRange(int level)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(level);
        if (_ranges.TryGetValue(level, out var range))
        {
            return range;
        }

        var points = (long)level * _pointsPerLevel;
        if (points > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(level), "Base stat points for this monster level exceed the supported range.");
        }

        return new RollRange((int)points, (int)points);
    }
}
