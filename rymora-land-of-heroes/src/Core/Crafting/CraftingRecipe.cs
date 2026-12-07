using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Crafting;

/// <summary>
/// How one item is crafted: the kind of material it takes and how many units of it. Any material of that kind can be
/// used; the material chosen when crafting sets how hard it is. The product weighs <see cref="Weight"/> plus
/// <see cref="MaterialWeightMultiplier"/> times one unit of the material: weapons and chest armors follow
/// <see cref="EquipmentMaterialRule"/>, other equipment weighs what its record says. A recipe that
/// <see cref="Produces"/> a material, such as an ingot, makes a material of that kind out of the one it takes.
/// </summary>
public sealed record CraftingRecipe(string EquipmentId, string EquipmentName, MaterialKind MaterialKind, int MaterialQuantity,
    float Weight = 0)
{
    public const string IngotId = "ingot";

    public MaterialKind? Produces { get; init; }
    public float MaterialWeightMultiplier { get; init; }

    /// <summary>Smelting: ores of one metal become an ingot of the same metal.</summary>
    public static CraftingRecipe Ingot(SmeltingConfig smelting) =>
        new(IngotId, "Lingote", MaterialKind.Ore, smelting.OresPerIngot)
        {
            Produces = MaterialKind.Ingot,
            MaterialWeightMultiplier = smelting.WeightMultiplier
        };

    public static CraftingRecipe Weapon(string id, string name, MaterialKind materialKind, WeaponSize size) =>
        FollowingMaterialRule(id, name, materialKind, EquipmentMaterialRule.MaterialQuantity(size));

    public static CraftingRecipe Armor(string id, string name, MaterialKind materialKind, ArmorCategory category) =>
        FollowingMaterialRule(id, name, materialKind, EquipmentMaterialRule.MaterialQuantity(category));

    private static CraftingRecipe FollowingMaterialRule(string id, string name, MaterialKind materialKind, int quantity) =>
        new(id, name, materialKind, quantity)
        {
            MaterialWeightMultiplier = quantity * EquipmentMaterialRule.WeightPerMaterialWeight
        };

    public bool IsValid() => !string.IsNullOrWhiteSpace(EquipmentId) && !string.IsNullOrWhiteSpace(EquipmentName)
        && Enum.IsDefined(MaterialKind) && MaterialQuantity > 0 && float.IsFinite(Weight) && Weight >= 0
        && (Produces is null || Enum.IsDefined(Produces.Value))
        && float.IsFinite(MaterialWeightMultiplier) && MaterialWeightMultiplier >= 0;

    public bool Accepts(MaterialItem material) => material.Kind == MaterialKind;

    public float GetProductWeight(MaterialItem material) => Weight + material.Weight * MaterialWeightMultiplier;

    /// <summary>Items crafted from this recipe are stored under this prefix followed by their material.</summary>
    public string ItemIdPrefix => $"{EquipmentId}:";

    public bool Crafted(Item item) => item.Id.StartsWith(ItemIdPrefix, StringComparison.OrdinalIgnoreCase);
}
