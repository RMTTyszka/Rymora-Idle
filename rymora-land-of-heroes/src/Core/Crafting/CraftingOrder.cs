using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Crafting;

/// <summary>
/// A recipe made from one chosen material, such as a dagger made of silver. The crafted item takes the material's
/// level and is stored apart from the same item made of other materials. A recipe with a setting also names the
/// <paramref name="Setting"/> material it takes, such as the ingot a ruby ring is set in.
/// </summary>
public sealed record CraftingOrder(CraftingRecipe Recipe, MaterialItem Material, MaterialItem? Setting = null)
{
    /// <summary>The key the material is stored under in an inventory.</summary>
    public string MaterialKey => KeyOf(Material);

    /// <summary>The key the crafted item is stored under in an inventory.</summary>
    public string ItemId => Recipe.ItemIdPrefix + MaterialKey;

    public bool IsValid() => Recipe is not null && Recipe.IsValid() && IsValidMaterial(Material) && Recipe.Accepts(Material)
        && HasValidSetting();

    /// <summary>How many items the materials in <paramref name="inventory"/> are enough for.</summary>
    public int CountCraftable(Inventory inventory)
    {
        var byMaterial = inventory.GetQuantity(MaterialKey, Material.Level) / Recipe.MaterialQuantity;
        return (Recipe.Setting, Setting) switch
        {
            (null, _) => byMaterial,
            ({ } required, { } setting) => Math.Min(byMaterial, inventory.GetQuantity(KeyOf(setting), setting.Level) / required.Quantity),
            _ => 0
        };
    }

    /// <summary>Takes from <paramref name="inventory"/> everything one item uses, or nothing when anything is missing.</summary>
    public bool TryConsumeMaterial(Inventory inventory)
    {
        if (CountCraftable(inventory) == 0)
        {
            return false;
        }

        inventory.RemoveItem(MaterialKey, Material.Level, Recipe.MaterialQuantity);
        if (Recipe.Setting is { } required && Setting is { } setting)
        {
            inventory.RemoveItem(KeyOf(setting), setting.Level, required.Quantity);
        }

        return true;
    }

    /// <summary>How much heavier the crafter gets when one attempt succeeds.</summary>
    public float WeightChange => ProductWeight * Recipe.ProductQuantity - Material.Weight * Recipe.MaterialQuantity - SettingWeight;

    /// <summary>What one unit of the product weighs.</summary>
    public float ProductWeight => Recipe.GetProductWeight(Material);

    public string ProductName => Recipe.Produces is null || Recipe.UseRecipeNameForProduct ? Recipe.EquipmentName : Material.Name;

    /// <summary>
    /// The item one success makes. A catalog item, such as a potion, is read from <paramref name="items"/> and takes the
    /// material's level, as every crafted item does.
    /// </summary>
    public Item CreateItem(ItemCatalog items) => Recipe.ProductItemId is { } productId
        ? Item.FromTemplate(items.Get(productId), Recipe.ProductQuantity) with { Level = Material.Level }
        : CreateItem();

    /// <summary>The material or equipment one success makes.</summary>
    public Item CreateItem() => Recipe.Produces is { } kind
        ? new Item(ProductName, Material.Level, ProductWeight, Recipe.ProductQuantity, ItemId, kind)
        : new Item(Recipe.EquipmentName, Material.Level, ProductWeight, 1, ItemId, Material: Material.Name);

    /// <summary>The key <paramref name="material"/> is stored under in an inventory.</summary>
    public static string KeyOf(MaterialItem material) => string.IsNullOrWhiteSpace(material.Id) ? material.Name : material.Id;

    private float SettingWeight => Recipe.Setting is { } required && Setting is { } setting ? setting.Weight * required.Quantity : 0;

    private bool HasValidSetting() => Recipe.Setting is { } required
        ? Setting is not null && IsValidMaterial(Setting) && required.Accepts(Setting, Material)
        : Setting is null;

    private static bool IsValidMaterial(MaterialItem? material) => material is { Level: > 0 }
        && !string.IsNullOrWhiteSpace(material.Name) && float.IsFinite(material.Weight) && material.Weight >= 0;
}
