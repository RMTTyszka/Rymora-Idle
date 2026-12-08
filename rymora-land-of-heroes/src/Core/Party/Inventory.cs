namespace RymoraLandOfHeroes.Core.Party;

public sealed class Inventory
{
    private readonly Dictionary<ItemKey, Item> _items = new();

    public IReadOnlyList<Item> Items => _items.Values.ToArray();

    public float TotalWeight => _items.Values.Sum(item => item.Weight * item.Quantity);

    public void AddItem(Item item)
    {
        ValidateItem(item);

        var key = new ItemKey(string.IsNullOrWhiteSpace(item.Id) ? item.Name : item.Id, item.Level);
        if (!_items.TryGetValue(key, out var existing))
        {
            _items[key] = item;
            return;
        }

        if (!NearlyEqual(existing.Weight, item.Weight))
        {
            throw new InvalidOperationException("Grouped items with same name and level must have same weight.");
        }

        _items[key] = existing with { Name = item.Name, Quantity = existing.Quantity + item.Quantity };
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

    public bool RemoveItem(string name, int level, int quantity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");
        }

        var key = FindKey(name, level);
        if (!_items.TryGetValue(key, out var existing) || existing.Quantity < quantity)
        {
            return false;
        }

        var remaining = existing.Quantity - quantity;
        if (remaining == 0)
        {
            _items.Remove(key);
            return true;
        }

        _items[key] = existing.WithQuantity(remaining);
        return true;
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
