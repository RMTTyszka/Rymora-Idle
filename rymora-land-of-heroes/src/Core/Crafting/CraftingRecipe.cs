using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Crafting;

/// <summary>
/// How one item is crafted: the kind of material it takes, how many units of it and the <see cref="Workshop"/> that
/// makes it. Any material of that kind can be used; the material chosen when crafting sets how hard it is. The product
/// weighs <see cref="Weight"/> plus <see cref="MaterialWeightMultiplier"/> times one unit of the material: weapons, shields and
/// chest armors follow <see cref="EquipmentMaterialRule"/>, other equipment weighs what its record says. A recipe that
/// <see cref="Produces"/> a material, such as an ingot, makes <see cref="ProductQuantity"/> units of that kind out of
/// the one it takes. A recipe with a <see cref="Setting"/> also takes that second material, such as the ingot of a ring.
/// A recipe for a <see cref="ProductItemId"/> makes that item of the items catalog out of one named material, such as a
/// potion brewed from one herb, or out of any material of its kind, such as a sleeping bag sewn from leather.
/// </summary>
public sealed record CraftingRecipe(string EquipmentId, string EquipmentName, MaterialKind MaterialKind, int MaterialQuantity,
    float Weight = 0)
{
    public const string IngotId = "ingot";
    public const string LeatherId = "leather";
    public const string PlankId = "plank";
    public const string TimberId = "timber";

    private const string WoolBandagesId = "bandages-wool";
    private const string CottonBandagesId = "bandages-cotton";

    private static readonly string[] ProcessingIds = [IngotId, LeatherId, PlankId, TimberId, WoolBandagesId, CottonBandagesId];

    public MaterialKind? Produces { get; init; }
    public int ProductQuantity { get; init; } = 1;
    public float MaterialWeightMultiplier { get; init; }
    public Workshop Workshop { get; init; }
    public bool UseRecipeNameForProduct { get; init; }
    public CraftingSetting? Setting { get; init; }

    /// <summary>The only material the recipe takes, by id, when any material of its kind won't do.</summary>
    public string? MaterialId { get; init; }

    /// <summary>The item of the items catalog the recipe makes, such as a potion; null when it makes equipment or a material.</summary>
    public string? ProductItemId { get; init; }

    /// <summary>Every recipe a workshop can follow: the ones of the content plus the material processing ones.</summary>
    public static IReadOnlyList<CraftingRecipe> WithProcessing(IEnumerable<CraftingRecipe> recipes, GameConfig config) =>
        [.. recipes, .. Processing(config)];

    /// <summary>Every material processing recipe available at workshops.</summary>
    public static IReadOnlyList<CraftingRecipe> Processing(GameConfig config) =>
    [
        Ingot(config.Smelting),
        Process(LeatherId, "Leather", MaterialKind.RawLeather, MaterialKind.Leather, Workshop.Tannery, config.Tanning),
        Process(PlankId, "Plank", MaterialKind.Wood, MaterialKind.Plank, Workshop.Sawmill, config.Sawing),
        Process(TimberId, "Timber", MaterialKind.Wood, MaterialKind.Timber, Workshop.Sawmill, config.Sawing),
        Bandages(WoolBandagesId, MaterialKind.Wool, config.BandageCrafting),
        Bandages(CottonBandagesId, MaterialKind.Cotton, config.BandageCrafting)
    ];

    /// <summary>Smelting: ores of one metal become an ingot of the same metal.</summary>
    public static CraftingRecipe Ingot(MaterialProcessingConfig smelting) =>
        Process(IngotId, "Ingot", MaterialKind.Ore, MaterialKind.Ingot, Workshop.Forge, smelting);

    private static CraftingRecipe Bandages(string id, MaterialKind fiber, MaterialProcessingConfig processing) =>
        Process(id, "Bandages", fiber, MaterialKind.Bandages, Workshop.Tailor, processing) with { UseRecipeNameForProduct = true };

    /// <summary>Whether <paramref name="equipmentId"/> is reserved for a material processing recipe.</summary>
    public static bool IsProcessingId(string equipmentId) => ProcessingIds.Contains(equipmentId, StringComparer.OrdinalIgnoreCase);

    public static CraftingRecipe Weapon(string id, string name, MaterialKind materialKind, WeaponSize size) =>
        FollowingMaterialRule(id, name, materialKind, EquipmentMaterialRule.MaterialQuantity(size));

    public static CraftingRecipe Shield(string id, string name, MaterialKind materialKind, ShieldSize size) =>
        FollowingMaterialRule(id, name, materialKind, EquipmentMaterialRule.MaterialQuantity(size));

    public static CraftingRecipe Armor(string id, string name, MaterialKind materialKind, ArmorCategory category) =>
        FollowingMaterialRule(id, name, materialKind, EquipmentMaterialRule.MaterialQuantity(category));

    /// <summary>Equipment whose material quantity and weight come from its record. Gem pieces are set in metal (<see cref="JewelryRule"/>).</summary>
    public static CraftingRecipe Equipment(string id, string name, MaterialKind materialKind, int materialQuantity, float weight) =>
        new(id, name, materialKind, materialQuantity, weight)
        {
            Workshop = WorkshopRules.ForEquipmentMaterial(materialKind),
            Setting = materialKind == MaterialKind.Gem ? JewelryRule.Setting : null
        };

    /// <summary>Alchemy: <paramref name="herbQuantity"/> units of one herb brew one unit of a catalog item, such as a potion or an elixir.</summary>
    public static CraftingRecipe Brew(ItemTemplate product, MaterialItem herb, int herbQuantity) =>
        new(product.Id, product.Name, MaterialKind.Herb, herbQuantity, product.Weight)
        {
            Workshop = Workshop.Apothecary,
            MaterialId = herb.Id,
            ProductItemId = product.Id
        };

    /// <summary>A catalog item crafted from any material of one kind, such as a sleeping bag sewn from leather. It takes the material's level.</summary>
    public static CraftingRecipe Item(ItemTemplate product, ItemCrafting crafting) =>
        new(product.Id, product.Name, crafting.Kind, crafting.Quantity, product.Weight)
        {
            Workshop = WorkshopRules.ForEquipmentMaterial(crafting.Kind),
            ProductItemId = product.Id
        };

    private static CraftingRecipe FollowingMaterialRule(string id, string name, MaterialKind materialKind, int quantity) =>
        new(id, name, materialKind, quantity)
        {
            MaterialWeightMultiplier = quantity * EquipmentMaterialRule.WeightPerMaterialWeight,
            Workshop = WorkshopRules.ForEquipmentMaterial(materialKind)
        };

    private static CraftingRecipe Process(string id, string name, MaterialKind from, MaterialKind produces, Workshop workshop,
        MaterialProcessingConfig processing) =>
        new(id, name, from, processing.MaterialQuantity)
        {
            Produces = produces,
            ProductQuantity = processing.ProductQuantity,
            MaterialWeightMultiplier = processing.WeightMultiplier,
            Workshop = workshop
        };

    public bool IsValid() => !string.IsNullOrWhiteSpace(EquipmentId) && !string.IsNullOrWhiteSpace(EquipmentName)
        && Enum.IsDefined(MaterialKind) && MaterialQuantity > 0 && float.IsFinite(Weight) && Weight >= 0
        && (Produces is null || Enum.IsDefined(Produces.Value)) && ProductQuantity > 0 && Enum.IsDefined(Workshop)
        && float.IsFinite(MaterialWeightMultiplier) && MaterialWeightMultiplier >= 0 && (Setting is null || Setting.IsValid())
        && (MaterialId is null || !string.IsNullOrWhiteSpace(MaterialId)) && (ProductItemId is null || Produces is null);

    public bool Accepts(MaterialItem material) => material.Kind == MaterialKind
        && (MaterialId is null || string.Equals(material.Id, MaterialId, StringComparison.OrdinalIgnoreCase));

    /// <summary>What one unit of the product weighs.</summary>
    public float GetProductWeight(MaterialItem material) => Weight + material.Weight * MaterialWeightMultiplier;

    /// <summary>Items crafted from this recipe are stored under this prefix followed by their material.</summary>
    public string ItemIdPrefix => $"{EquipmentId}:";

    public bool Crafted(Item item) => item.Id.StartsWith(ItemIdPrefix, StringComparison.OrdinalIgnoreCase);
}
