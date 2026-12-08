namespace RymoraLandOfHeroes.Core.World;

/// <summary>
/// The percentages every gathering table follows. <see cref="LevelChances"/> holds one list for each count of material
/// levels a hazard level reaches (one, two or three), from the oldest level to the newest. When the materials include a
/// rare one for the hazard level, <see cref="RareChance"/> is taken from the newest level.
/// </summary>
public sealed record GatheringChances(IReadOnlyList<IReadOnlyList<int>> LevelChances, int RareChance)
{
    public static GatheringChances Default { get; } = new([[100], [90, 10], [30, 60, 10]], 1);

    public bool IsValid => LevelChances is { Count: > 0 } && RareChance >= 0
        && LevelChances.Select((chances, index) => chances.Count == index + 1 && chances.All(chance => chance > 0)
            && chances.Sum() == 100 && chances[^1] > RareChance).All(valid => valid);
}
