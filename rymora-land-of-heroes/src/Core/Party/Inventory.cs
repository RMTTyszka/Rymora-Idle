using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Party;

/// <summary>
/// What a hero carries, in stacks of the same item and level. Every unit remembers when it entered the backpack, so the
/// stack is kept as batches of units that arrived together.
/// </summary>
public sealed class Inventory
{
    private readonly Dictionary<ItemKey, Item> _items = new();
    private readonly Dictionary<ItemKey, List<ItemBatch>> _batches = new();

    public IReadOnlyList<Item> Items => _items.Values.ToArray();

    public float TotalWeight => _items.Values.Sum(item => item.Weight * item.Quantity);

    /// <summary>Adds units that entered the backpack at <paramref name="acquiredAtSeconds"/> of play time.</summary>
    public void AddItem(Item item, double acquiredAtSeconds = 0) =>
        AddItem(item, [new ItemBatch(item.Quantity, acquiredAtSeconds)]);

    /// <summary>Adds units that keep the times they entered a backpack at. The batches must add up to the item's quantity.</summary>
    public void AddItem(Item item, IReadOnlyList<ItemBatch> batches)
    {
        ValidateItem(item);
        if (batches.Any(batch => batch.Quantity <= 0) || batches.Sum(batch => batch.Quantity) != item.Quantity)
        {
            throw new ArgumentException("Batches must be positive and add up to the item quantity.", nameof(batches));
        }

        var key = new ItemKey(string.IsNullOrWhiteSpace(item.Id) ? item.Name : item.Id, item.Level);
        if (!_items.TryGetValue(key, out var existing))
        {
            _items[key] = item;
            _batches[key] = [];
        }
        else
        {
            if (!NearlyEqual(existing.Weight, item.Weight))
            {
                throw new InvalidOperationException("Grouped items with same name and level must have same weight.");
            }

            _items[key] = existing with { Name = item.Name, Quantity = existing.Quantity + item.Quantity };
        }

        foreach (var batch in batches)
        {
            AddBatch(_batches[key], batch);
        }
    }

    /// <summary>Locks or unlocks every unit of a stack. Returns false when the hero does not carry it.</summary>
    public bool SetLocked(string idOrName, int level, bool locked)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idOrName);
        var key = FindKey(idOrName, level);
        if (!_items.TryGetValue(key, out var existing))
        {
            return false;
        }

        _items[key] = existing with { Locked = locked };
        return true;
    }

    /// <summary>Removes units, the ones that entered the backpack first going first.</summary>
    public bool RemoveItem(string name, int level, int quantity) => TakeItem(name, level, quantity) is not null;

    /// <summary>Consumes the required units across carried stacks, only if the full quantity is available.</summary>
    internal bool TryConsumeMaterial(MaterialKind kind, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        var stacks = _items.Values.Where(item => item.Kind == kind).ToArray();
        if (stacks.Sum(item => (long)item.Quantity) < quantity)
        {
            return false;
        }

        var remaining = quantity;
        foreach (var stack in stacks)
        {
            var units = Math.Min(remaining, stack.Quantity);
            RemoveItem(string.IsNullOrWhiteSpace(stack.Id) ? stack.Name : stack.Id, stack.Level, units);
            remaining -= units;
            if (remaining == 0)
            {
                break;
            }
        }

        return true;
    }

    /// <summary>Removes units, the ones that entered the backpack first going first, and tells when they entered.</summary>
    public IReadOnlyList<ItemBatch>? TakeItem(string name, int level, int quantity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");
        }

        var key = FindKey(name, level);
        if (!_items.TryGetValue(key, out var existing) || existing.Quantity < quantity)
        {
            return null;
        }

        var taken = new List<ItemBatch>();
        var left = quantity;
        foreach (var batch in _batches[key].OrderBy(batch => batch.AcquiredAtSeconds).ToArray())
        {
            if (left == 0)
            {
                break;
            }

            var units = Math.Min(left, batch.Quantity);
            taken.Add(new ItemBatch(units, batch.AcquiredAtSeconds));
            left -= units;
        }

        Remove(key, taken);
        return taken;
    }

    /// <summary>Removes exactly these units, each batch from the units that entered at its time. Returns false if they are not all carried.</summary>
    public bool RemoveBatches(string idOrName, int level, IReadOnlyList<ItemBatch> batches)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idOrName);
        var key = FindKey(idOrName, level);
        if (!_batches.TryGetValue(key, out var carried) || batches.Count == 0
            || batches.Any(batch => batch.Quantity <= 0 || carried.Where(owned => owned.AcquiredAtSeconds == batch.AcquiredAtSeconds).Sum(owned => owned.Quantity) < batch.Quantity))
        {
            return false;
        }

        Remove(key, batches);
        return true;
    }

    /// <summary>When each batch of a stack entered the backpack, the oldest first.</summary>
    public IReadOnlyList<ItemBatch> GetBatches(string idOrName, int level)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idOrName);
        return _batches.TryGetValue(FindKey(idOrName, level), out var batches)
            ? batches.OrderBy(batch => batch.AcquiredAtSeconds).ToArray()
            : [];
    }

    public int GetQuantity(string name, int level)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return _items.TryGetValue(FindKey(name, level), out var item) ? item.Quantity : 0;
    }

    public Item? GetItem(string name, int level)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return _items.TryGetValue(FindKey(name, level), out var item) ? item : null;
    }

    private void Remove(ItemKey key, IReadOnlyList<ItemBatch> removed)
    {
        var batches = _batches[key];
        foreach (var batch in removed)
        {
            var left = batch.Quantity;
            for (var index = 0; index < batches.Count && left > 0; index++)
            {
                if (batches[index].AcquiredAtSeconds != batch.AcquiredAtSeconds)
                {
                    continue;
                }

                var units = Math.Min(left, batches[index].Quantity);
                left -= units;
                batches[index] = batches[index] with { Quantity = batches[index].Quantity - units };
            }
        }

        batches.RemoveAll(batch => batch.Quantity == 0);
        var remaining = batches.Sum(batch => batch.Quantity);
        if (remaining == 0)
        {
            _items.Remove(key);
            _batches.Remove(key);
            return;
        }

        _items[key] = _items[key].WithQuantity(remaining);
    }

    private static void AddBatch(List<ItemBatch> batches, ItemBatch batch)
    {
        var index = batches.FindIndex(existing => existing.AcquiredAtSeconds == batch.AcquiredAtSeconds);
        if (index < 0)
        {
            batches.Add(batch);
            return;
        }

        batches[index] = batches[index] with { Quantity = batches[index].Quantity + batch.Quantity };
    }

    private ItemKey FindKey(string idOrName, int level)
    {
        var direct = new ItemKey(idOrName, level);
        if (_items.ContainsKey(direct)) return direct;
        foreach (var (key, item) in _items)
            if (item.Level == level && item.Name == idOrName) return key;
        return direct;
    }

    private static void ValidateItem(Item item)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(item.Name);
        if (item.Quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(item), "Item quantity must be positive.");
        }
    }

    private static bool NearlyEqual(float left, float right) => Math.Abs(left - right) < 0.0001f;

    private readonly record struct ItemKey(string Name, int Level);
}
