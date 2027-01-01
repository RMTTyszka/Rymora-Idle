using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Economy;

/// <summary>Prices the items heroes carry: materials by kind, level and rarity, crafted equipment by its recipe.</summary>
public sealed class ItemPricing
{
    private readonly SellingConfig _config;
    private readonly IReadOnlyList<MaterialItem> _rareMaterials;
    private readonly IReadOnlyList<CraftingRecipe> _recipes;
    private readonly ItemCatalog _items;
    private readonly double _seedPriceMultiplier;

    /// <param name="seedPriceMultiplier">How many times a seed is worth its herb.</param>
    public ItemPricing(SellingConfig config, IReadOnlyList<MaterialItem> rareMaterials, IReadOnlyList<CraftingRecipe> recipes,
        ItemCatalog? items = null, double seedPriceMultiplier = 2)
    {
        _seedPriceMultiplier = seedPriceMultiplier;
        _config = config;
        _rareMaterials = rareMaterials;
        _recipes = recipes;
        _items = items ?? ItemCatalog.Empty;
    }

    /// <summary>Coins a merchant pays for one unit of <paramref name="item"/>; zero when it has no price.</summary>
    public long GetUnitPrice(Item item)
    {
        var price = item switch
        {
            { Material: { } material } => PriceEquipment(item, material),
            { Uses: not null } => PriceItem(item),
            _ => PriceMaterial(item)
        };
        return (long)Math.Round(price, MidpointRounding.AwayFromZero);
    }

    /// <summary>Coins a merchant pays for <paramref name="quantity"/> units, capped at the most coins a group can hold.</summary>
    public long GetPrice(Item item, int quantity)
    {
        var unitPrice = GetUnitPrice(item);
        return quantity <= 0 ? 0 : unitPrice > long.MaxValue / quantity ? long.MaxValue : unitPrice * quantity;
    }

    private double PriceItem(Item item) => !_items.TryGet(item.Id, out var template) || !template.Has(ItemUses.Sellable) ? 0
        : template.Has(ItemUses.Seed) ? _seedPriceMultiplier * _config.GetMaterialPrice(MaterialKind.Herb, item.Level, isRare: false)
        : _config.GetItemPrice(template.BasePrice, item.Level);

    private double PriceMaterial(Item item) => item.Kind is { } kind
        ? _config.GetMaterialPrice(kind, item.Level, IsRare(SourceId(item), item.Name))
        : 0;

    /// <summary>
    /// The worth of the materials an item took, grown by the equipment multiplier. A setting, such as the ingot of a ring,
    /// adds its worth at the item's level, the lowest level it can have.
    /// </summary>
    private double PriceEquipment(Item item, string material)
    {
        if (_recipes.FirstOrDefault(recipe => recipe.Crafted(item)) is not { } recipe)
        {
            return 0;
        }

        var price = _config.GetEquipmentPrice(recipe.MaterialKind, item.Level, IsRare(null, material), recipe.MaterialQuantity);
        return recipe.Setting is { } setting
            ? price + _config.GetEquipmentPrice(setting.Kind, item.Level, isRare: false, setting.Quantity)
            : price;
    }

    /// <summary>The id of the gathered material an item is, or was processed from.</summary>
    private string SourceId(Item item) => _recipes.FirstOrDefault(recipe => recipe.Produces is not null && recipe.Crafted(item)) is { } processing
        ? item.Id[processing.ItemIdPrefix.Length..]
        : item.Id;

    /// <summary>A material processed from a rare one, such as the ingot of a rare ore, is as rare as what it was made from.</summary>
    private bool IsRare(string? id, string name) => _rareMaterials.Any(material =>
        string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(material.Id)
            ? string.Equals(material.Name, name, StringComparison.OrdinalIgnoreCase)
            : string.Equals(material.Id, id, StringComparison.OrdinalIgnoreCase));
}
