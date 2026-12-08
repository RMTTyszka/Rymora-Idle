using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Automation;

/// <summary>The units of one stack that emptying the backpack throws away.</summary>
public sealed record BackpackDiscard(Item Item, IReadOnlyList<ItemBatch> Batches)
{
    public int Quantity => Batches.Sum(batch => batch.Quantity);
}

/// <summary>Decides what emptying a backpack throws away.</summary>
public static class BackpackEmptying
{
    private const double SecondsPerMinute = 60;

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

    /// <summary>
    /// What to throw away from <paramref name="inventory"/> at <paramref name="nowSeconds"/> of play time. A stack must satisfy the
    /// level, weight and unit conditions as a whole; the time conditions pick its units one by one, the oldest first. With a
    /// units condition, no more units go than the stack has above it.
    /// </summary>
    public static IReadOnlyList<BackpackDiscard> Plan(Inventory inventory, IReadOnlyList<BackpackCondition> conditions, double nowSeconds)
    {
        var keep = conditions.FirstOrDefault(condition => condition.Kind == BackpackConditionKind.UnitsAbove)?.Value;
        var plan = new List<BackpackDiscard>();
        foreach (var stack in inventory.Items.Where(stack => !stack.Locked && conditions.All(condition => SatisfiesStack(stack, condition))))
        {
            var limit = keep is { } units ? stack.Quantity - (int)Math.Floor(units) : stack.Quantity;
            var batches = TakeUnits(inventory.GetBatches(IdOrName(stack), stack.Level), conditions, nowSeconds, limit);
            if (batches.Count > 0)
            {
                plan.Add(new BackpackDiscard(stack, batches));
            }
        }

        return plan;
    }

    private static IReadOnlyList<ItemBatch> TakeUnits(IEnumerable<ItemBatch> batches, IReadOnlyList<BackpackCondition> conditions,
        double nowSeconds, int limit)
    {
        var taken = new List<ItemBatch>();
        foreach (var batch in batches.Where(batch => conditions.All(condition => SatisfiesBatch(batch, condition, nowSeconds))))
        {
            var units = Math.Min(batch.Quantity, limit);
            if (units <= 0)
            {
                break;
            }

            taken.Add(new ItemBatch(units, batch.AcquiredAtSeconds));
            limit -= units;
        }

        return taken;
    }

    private static string IdOrName(Item stack) => string.IsNullOrEmpty(stack.Id) ? stack.Name : stack.Id;

    private static bool SatisfiesStack(Item stack, BackpackCondition condition) => condition.Kind switch
    {
        BackpackConditionKind.LevelAbove => stack.Level > condition.Value,
        BackpackConditionKind.LevelBelow => stack.Level < condition.Value,
        BackpackConditionKind.WeightAbove => stack.Weight * stack.Quantity > condition.Value,
        BackpackConditionKind.WeightBelow => stack.Weight * stack.Quantity < condition.Value,
        BackpackConditionKind.UnitsAbove => stack.Quantity > condition.Value,
        _ => true
    };

    private static bool SatisfiesBatch(ItemBatch batch, BackpackCondition condition, double nowSeconds)
    {
        var minutes = (nowSeconds - batch.AcquiredAtSeconds) / SecondsPerMinute;
        return condition.Kind switch
        {
            BackpackConditionKind.MinutesMoreThan => minutes > condition.Value,
            BackpackConditionKind.MinutesLessThan => minutes < condition.Value,
            _ => true
        };
    }
}
