using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Data;

/// <summary>
/// Turns saved items, carried or on the ground, back into items of the current content. A save keeps which item it was, its level
/// and how many; its name, kind, weight and uses are read from the current material, catalog item or recipe, so a change of
/// content or rule applies to items already saved. An item that left the content stays as it was saved.
/// </summary>
internal sealed class ItemResolver
{
    private readonly MaterialRegistry _materials;
    private readonly ItemCatalog _catalog;
    private readonly IReadOnlyList<CraftingRecipe> _recipes;
    private readonly Dictionary<string, string> _equipmentNamesById;

    public ItemResolver(MaterialRegistry materials, ItemCatalog catalog, IReadOnlyList<CraftingRecipe> recipes,
        IEnumerable<IEquipmentTemplate> equipment)
    {
        _materials = materials;
        _catalog = catalog;
        _recipes = recipes;
        _equipmentNamesById = equipment
            .Where(template => !string.IsNullOrWhiteSpace(template.Id))
            .DistinctBy(template => template.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(template => template.Id, template => template.Name, StringComparer.OrdinalIgnoreCase);
    }

    public Item Resolve(ItemSaveData save)
    {
        var item = new Item(save.Name, save.Level, save.Weight, save.Quantity, save.Id, save.Kind, save.Material, save.Uses, save.Locked);
        if (string.IsNullOrWhiteSpace(item.Id))
        {
            return item;
        }

        if (_materials.Find(item.Id) is { } material)
        {
            return item with { Name = material.Name, Weight = material.Weight, Kind = material.Kind ?? item.Kind };
        }

        if (_catalog.TryGet(item.Id, out var template))
        {
            return item with { Name = template.Name, Weight = template.Weight, Uses = template.Uses };
        }

        if (FindCrafted(item) is { } crafted)
        {
            return item with { Name = crafted.Name, Weight = crafted.Weight, Material = crafted.Material };
        }

        return _equipmentNamesById.TryGetValue(item.Id, out var name) ? item with { Name = name } : item;
    }

    /// <summary>What crafting makes today for a crafted piece of equipment, whose id names its recipe and its material.</summary>
    private Item? FindCrafted(Item item) =>
        _recipes.FirstOrDefault(recipe => recipe is { Produces: null, ProductItemId: null } && recipe.Crafted(item)) is { } recipe
        && _materials.Find(item.Id[recipe.ItemIdPrefix.Length..]) is { } material
            ? new CraftingOrder(recipe, material).CreateItem()
            : null;
}
