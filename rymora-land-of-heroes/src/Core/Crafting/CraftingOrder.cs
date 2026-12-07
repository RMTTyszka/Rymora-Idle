using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Crafting;

/// <summary>
/// A recipe made from one chosen material, such as a dagger made of silver. The crafted item takes the material's
/// level and is stored apart from the same equipment made of other materials.
/// </summary>
public sealed record CraftingOrder(CraftingRecipe Recipe, MaterialItem Material)
{
    /// <summary>The key the material is stored under in an inventory.</summary>
    public string MaterialKey => string.IsNullOrWhiteSpace(Material.Id) ? Material.Name : Material.Id;

    /// <summary>The key the crafted item is stored under in an inventory.</summary>
    public string ItemId => $"{Recipe.EquipmentId}:{MaterialKey}";

    public bool IsValid() => Recipe is not null && Recipe.IsValid() && Material is { Level: > 0 }
        && !string.IsNullOrWhiteSpace(Material.Name) && float.IsFinite(Material.Weight) && Material.Weight >= 0
        && Recipe.Accepts(Material);

    /// <summary>How many items the materials in <paramref name="inventory"/> are enough for.</summary>
    public int CountCraftable(Inventory inventory) => inventory.GetQuantity(MaterialKey, Material.Level) / Recipe.MaterialQuantity;

    public bool TryConsumeMaterial(Inventory inventory) => inventory.RemoveItem(MaterialKey, Material.Level, Recipe.MaterialQuantity);

    /// <summary>How much heavier the crafter gets when one item is made from its material.</summary>
    public float WeightChange => Recipe.Weight - Material.Weight * Recipe.MaterialQuantity;

    public Item CreateItem() => new(Recipe.EquipmentName, Material.Level, Recipe.Weight, 1, ItemId, Material: Material.Name);
}
