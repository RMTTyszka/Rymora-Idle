using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Crafting;

/// <summary>
/// How one piece of equipment is crafted: the kind of material it takes and how many units of it. Any material of
/// that kind can be used; the material chosen when crafting sets how hard it is. The crafted item weighs what the
/// equipment record says.
/// </summary>
public sealed record CraftingRecipe(string EquipmentId, string EquipmentName, MaterialKind MaterialKind, int MaterialQuantity,
    float Weight = 0)
{
    public bool IsValid() => !string.IsNullOrWhiteSpace(EquipmentId) && !string.IsNullOrWhiteSpace(EquipmentName)
        && Enum.IsDefined(MaterialKind) && MaterialQuantity > 0 && float.IsFinite(Weight) && Weight >= 0;

    public bool Accepts(MaterialItem material) => material.Kind == MaterialKind;

    /// <summary>Items crafted from this recipe are stored under this prefix followed by their material.</summary>
    public string ItemIdPrefix => $"{EquipmentId}:";

    public bool Crafted(Item item) => item.Id.StartsWith(ItemIdPrefix, StringComparison.OrdinalIgnoreCase);
}
