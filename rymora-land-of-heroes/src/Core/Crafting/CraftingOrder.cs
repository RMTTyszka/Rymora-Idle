using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Crafting;

/// <summary>
/// A recipe made from one chosen material, such as a dagger made of silver. The crafted item takes the material's
/// level and is stored apart from the same item made of other materials.
/// </summary>
public sealed record CraftingOrder(CraftingRecipe Recipe, MaterialItem Material)
{
    /// <summary>The key the material is stored under in an inventory.</summary>
    public string MaterialKey => string.IsNullOrWhiteSpace(Material.Id) ? Material.Name : Material.Id;

    /// <summary>The key the crafted item is stored under in an inventory.</summary>
    public string ItemId => Recipe.ItemIdPrefix + MaterialKey;

    public bool IsValid() => Recipe is not null && Recipe.IsValid() && Material is { Level: > 0 }
        && !string.IsNullOrWhiteSpace(Material.Name) && float.IsFinite(Material.Weight) && Material.Weight >= 0
        && Recipe.Accepts(Material);

    /// <summary>How many items the materials in <paramref name="inventory"/> are enough for.</summary>
    public int CountCraftable(Inventory inventory) => inventory.GetQuantity(MaterialKey, Material.Level) / Recipe.MaterialQuantity;

    public bool TryConsumeMaterial(Inventory inventory) => inventory.RemoveItem(MaterialKey, Material.Level, Recipe.MaterialQuantity);

    /// <summary>How much heavier the crafter gets when one attempt succeeds.</summary>
    public float WeightChange => ProductWeight * Recipe.ProductQuantity - Material.Weight * Recipe.MaterialQuantity;

    /// <summary>What one unit of the product weighs.</summary>
    public float ProductWeight => Recipe.GetProductWeight(Material);

    public string ProductName => Recipe.Produces is null || Recipe.UseRecipeNameForProduct ? Recipe.EquipmentName : Material.Name;

    public Item CreateItem() => Recipe.Produces is { } kind
        ? new Item(ProductName, Material.Level, ProductWeight, Recipe.ProductQuantity, ItemId, kind)
        : new Item(Recipe.EquipmentName, Material.Level, ProductWeight, 1, ItemId, Material: Material.Name);
}
