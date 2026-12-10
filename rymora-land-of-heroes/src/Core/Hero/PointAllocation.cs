namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>
/// Points a player distributes among the stats of one kind while creating a hero. The initial points of each stat are not
/// part of the allocation, so the cap counts only the distributed points.
/// </summary>
public sealed class PointAllocation<TStat>
    where TStat : struct, Enum
{
    private readonly Dictionary<TStat, int> _points = new();

    public PointAllocation(int budget, int maxPerStat)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(budget);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxPerStat);
        Budget = budget;
        MaxPerStat = maxPerStat;
    }

    public int Budget { get; }
    public int MaxPerStat { get; }
    public int Spent => _points.Values.Sum();
    public int Remaining => Budget - Spent;
    public bool IsComplete => Remaining == 0;

    public int this[TStat stat] => _points.GetValueOrDefault(stat);

    public bool CanAdd(TStat stat) => Remaining > 0 && this[stat] < MaxPerStat;

    public bool CanRemove(TStat stat) => this[stat] > 0;

    public bool TryAdd(TStat stat)
    {
        if (!CanAdd(stat))
        {
            return false;
        }

        _points[stat] = this[stat] + 1;
        return true;
    }

    public bool TryRemove(TStat stat)
    {
        if (!CanRemove(stat))
        {
            return false;
        }

        _points[stat] = this[stat] - 1;
        return true;
    }
}
