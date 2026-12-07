using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Crafting;

/// <summary>
/// How one piece of equipment is crafted: the material it takes and how many units of it. The material, not the
/// equipment, sets how hard the craft is, and the crafted item takes the material's level.
/// </summary>
public sealed record CraftingRecipe(string EquipmentId, string EquipmentName, MaterialItem Material, int MaterialQuantity)
{
    /// <summary>The key the material is stored under in an inventory.</summary>
    public string MaterialKey => string.IsNullOrWhiteSpace(Material.Id) ? Material.Name : Material.Id;

    public bool IsValid() => !string.IsNullOrWhiteSpace(EquipmentId) && !string.IsNullOrWhiteSpace(EquipmentName)
        && Material is { Level: > 0 } && !string.IsNullOrWhiteSpace(Material.Name)
        && float.IsFinite(Material.Weight) && Material.Weight >= 0 && MaterialQuantity > 0;

    /// <summary>How many items the materials in <paramref name="inventory"/> are enough for.</summary>
    public int CountCraftable(Inventory inventory) => inventory.GetQuantity(MaterialKey, Material.Level) / MaterialQuantity;

    public bool TryConsumeMaterial(Inventory inventory) => inventory.RemoveItem(MaterialKey, Material.Level, MaterialQuantity);

    public Item CreateItem() => new(EquipmentName, Material.Level, Material.Weight * MaterialQuantity, 1, EquipmentId);
}
