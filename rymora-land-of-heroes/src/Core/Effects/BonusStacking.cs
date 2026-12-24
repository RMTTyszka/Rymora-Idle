namespace RymoraLandOfHeroes.Core.Effects;

/// <summary>
/// How bonuses and penalties to one value add up. Bonuses of different types add up. Innate bonuses (innate effects and
/// passive powers) all add up; within any other type only the highest bonus and the worst penalty count. Effects with
/// no type are one group of their own that follows that same rule.
/// </summary>
public static class BonusStacking
{
    public static float Total(IEnumerable<(BonusType? Type, float Value)> bonuses) => bonuses
        .GroupBy(bonus => bonus.Type)
        .Sum(group => group.Key == BonusType.Innate ? group.Sum(bonus => bonus.Value) : BestOf(group.Select(bonus => bonus.Value)));

    private static float BestOf(IEnumerable<float> values)
    {
        var all = values.ToArray();
        return all.Where(value => value > 0).DefaultIfEmpty(0).Max() + all.Where(value => value < 0).DefaultIfEmpty(0).Min();
    }
}
