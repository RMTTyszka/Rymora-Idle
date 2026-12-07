using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Crafting;

/// <summary>
/// What equipment that was not crafted is made of, such as a monster's weapon or a hero's first weapon: metal
/// equipment is made of ingots of the standard ore. Other equipment has no standard material.
/// </summary>
public sealed class StandardEquipmentMaterial
{
    private readonly MaterialItem _ingot;
    private readonly HashSet<string> _metalEquipmentIds;

    public StandardEquipmentMaterial(MaterialItem ore, MaterialProcessingConfig smelting, IEnumerable<CraftingRecipe> recipes)
    {
        ArgumentNullException.ThrowIfNull(ore);
        if (ore.Kind != MaterialKind.Ore)
            throw new ArgumentException($"The standard equipment material {ore.Name} must be an ore.", nameof(ore));

        var ingot = new CraftingOrder(CraftingRecipe.Ingot(smelting), ore).CreateItem();
        _ingot = new MaterialItem(ingot.Name, ingot.Level, ingot.Weight, ingot.Id, ingot.Kind);
        _metalEquipmentIds = recipes.Where(recipe => recipe.MaterialKind == MaterialKind.Ingot)
            .Select(recipe => recipe.EquipmentId).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public MaterialItem? For(IEquipmentTemplate template) => _metalEquipmentIds.Contains(template.Id) ? _ingot : null;
}
