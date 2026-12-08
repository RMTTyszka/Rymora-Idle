using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Automation;

/// <summary>Decides what emptying a backpack throws away.</summary>
public static class BackpackEmptying
{
    /// <summary>Checks that there is at least one condition and that no kind of condition repeats.</summary>
    public static IReadOnlyList<BackpackCondition> Validate(IEnumerable<BackpackCondition> conditions)
    {
        ArgumentNullException.ThrowIfNull(conditions);
        var list = conditions.ToArray();
        if (list.Length == 0 || list.Any(condition => condition is null))
        {
            throw new ArgumentException("Emptying a backpack needs at least one condition.", nameof(conditions));
        }

        if (list.DistinctBy(condition => condition.Kind).Count() != list.Length)
        {
            throw new ArgumentException("A backpack condition cannot be repeated.", nameof(conditions));
        }

        return list;
    }

    /// <summary>The units of each unlocked stack that satisfies every condition.</summary>
    public static IReadOnlyList<(Item Item, int Quantity)> Plan(IEnumerable<Item> stacks, IReadOnlyList<BackpackCondition> conditions)
    {
        var keep = conditions.FirstOrDefault(condition => condition.Kind == BackpackConditionKind.UnitsAbove)?.Value;
        return stacks
            .Where(stack => !stack.Locked && conditions.All(condition => Satisfies(stack, condition)))
            .Select(stack => (Item: stack, Quantity: keep is { } units ? stack.Quantity - (int)Math.Floor(units) : stack.Quantity))
            .Where(discard => discard.Quantity > 0)
            .ToArray();
    }

    private static bool Satisfies(Item stack, BackpackCondition condition) => condition.Kind switch
    {
        BackpackConditionKind.LevelAbove => stack.Level > condition.Value,
        BackpackConditionKind.LevelBelow => stack.Level < condition.Value,
        BackpackConditionKind.WeightAbove => stack.Weight * stack.Quantity > condition.Value,
        BackpackConditionKind.WeightBelow => stack.Weight * stack.Quantity < condition.Value,
        BackpackConditionKind.UnitsAbove => stack.Quantity > condition.Value,
        _ => false
    };
}
