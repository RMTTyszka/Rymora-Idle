using RymoraLandOfHeroes.Core.Common;

namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>
/// How many exploration victories a place level asks for before its boss shows up. Each key is a possible count and its
/// value the weight of that count; a new count is drawn every time the countdown starts.
/// </summary>
public sealed record PlaceLevelConfig(IReadOnlyDictionary<int, int> VictoriesBeforeBoss)
{
    public static PlaceLevelConfig Default { get; } = new(new Dictionary<int, int>
    {
        [4] = 18,
        [5] = 28,
        [6] = 18,
        [7] = 18,
        [8] = 18
    });

    public bool IsValid() => VictoriesBeforeBoss is { Count: > 0 }
        && VictoriesBeforeBoss.All(entry => entry.Key > 0 && entry.Value > 0)
        && VictoriesBeforeBoss.Values.Sum(weight => (long)weight) <= int.MaxValue;

    /// <summary>Draws how many victories the boss waits for, noting the roll in <paramref name="recordRoll"/>.</summary>
    public int DrawVictoriesBeforeBoss(IRandomSource random, Action<RollResult>? recordRoll)
    {
        var options = VictoriesBeforeBoss.OrderBy(entry => entry.Key).ToArray();
        var total = options.Sum(entry => entry.Value);
        var roll = random.NextInclusive(1, total);
        var reached = 0;
        foreach (var (victories, weight) in options)
        {
            reached += weight;
            if (roll <= reached)
            {
                recordRoll?.Invoke(new RollResult(RollKind.BossCountdown, roll, 1, total, Total: victories));
                return victories;
            }
        }

        throw new InvalidOperationException("The boss countdown roll fell outside its weights.");
    }
}
