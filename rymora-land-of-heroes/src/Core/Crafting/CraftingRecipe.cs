using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Crafting;

/// <summary>
/// How one piece of equipment is crafted: the kind of material it takes and how many units of it. Any material of
/// that kind can be used; the material chosen when crafting sets how hard it is.
/// </summary>
public sealed record CraftingRecipe(string EquipmentId, string EquipmentName, MaterialKind MaterialKind, int MaterialQuantity)
{
    public bool IsValid() => !string.IsNullOrWhiteSpace(EquipmentId) && !string.IsNullOrWhiteSpace(EquipmentName)
        && Enum.IsDefined(MaterialKind) && MaterialQuantity > 0;

    public bool Accepts(MaterialItem material) => material.Kind == MaterialKind;
}
