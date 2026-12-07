namespace RymoraLandOfHeroes.Core.Content;

/// <summary>The items catalog, looked up by item id.</summary>
public sealed class ItemCatalog
{
    private readonly Dictionary<string, ItemTemplate> _items;

    public ItemCatalog(IEnumerable<ItemTemplate> items)
    {
        _items = new Dictionary<string, ItemTemplate>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            if (!_items.TryAdd(item.Id, item))
            {
                throw new ArgumentException($"Item catalog has a duplicate id: {item.Id}.", nameof(items));
            }
        }
    }

    public static ItemCatalog Empty { get; } = new([]);

    public IReadOnlyCollection<ItemTemplate> All => _items.Values;

    public ItemTemplate Get(string id) => _items.TryGetValue(id, out var item)
        ? item
        : throw new KeyNotFoundException($"Item not found: {id}.");

    public bool TryGet(string id, out ItemTemplate item) => _items.TryGetValue(id, out item!);
}
