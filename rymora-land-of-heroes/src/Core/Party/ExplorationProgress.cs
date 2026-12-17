using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.Core.Party;

/// <summary>
/// What one Explore run of a party achieved at a place: the level it reached and its victories toward that level's boss.
/// It starts at the first level with no victories and is lost when the run stops.
/// </summary>
public sealed class ExplorationProgress
{
    public static ExplorationProgress Restore(int levelIndex, int victories, int? victoriesBeforeBoss)
    {
        if (levelIndex < 0 || victories < 0 || victoriesBeforeBoss is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(levelIndex), "Exploration progress values cannot be negative.");
        }

        return new ExplorationProgress
        {
            LevelIndex = levelIndex,
            Victories = victories,
            VictoriesBeforeBoss = victoriesBeforeBoss
        };
    }

    /// <summary>The level being explored, counted from 0.</summary>
    public int LevelIndex { get; private set; }

    /// <summary>Encounters won on this level since its boss countdown started.</summary>
    public int Victories { get; private set; }

    /// <summary>How many victories the level's boss waits for; drawn when the countdown starts, empty before that.</summary>
    public int? VictoriesBeforeBoss { get; private set; }

    /// <summary>Whether the next encounter is replaced by the boss of <paramref name="level"/>.</summary>
    public bool IsBossDue(PlaceLevel level) =>
        level.Boss is not null && VictoriesBeforeBoss is { } needed && Victories >= needed;

    /// <summary>Starts the boss countdown of <paramref name="level"/> when it has a boss and no countdown yet.</summary>
    internal void StartCountdown(PlaceLevel level, Func<int> drawVictoriesBeforeBoss)
    {
        if (level.Boss is not null && VictoriesBeforeBoss is null)
        {
            VictoriesBeforeBoss = drawVictoriesBeforeBoss();
        }
    }

    internal void RecordVictory() => Victories++;

    /// <summary>The boss was beaten: moves on to the next level, or stays on the last one, and starts counting again.</summary>
    internal void CompleteLevel(PlaceDefinition place)
    {
        LevelIndex = Math.Min(LevelIndex + 1, Math.Max(0, place.Levels.Count - 1));
        Victories = 0;
        VictoriesBeforeBoss = null;
    }
}
