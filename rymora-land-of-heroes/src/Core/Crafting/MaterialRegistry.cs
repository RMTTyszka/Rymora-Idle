using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Crafting;

/// <summary>
/// Every material a piece can be made of: the ones of the material catalog and the ones workshops process them into, such as the
/// ingot of each ore. A processed material has the name of what it was made from, so a piece of equipment, which keeps only that
/// name, tells which one it is by the kind of material its recipe takes.
/// </summary>
public sealed class MaterialRegistry
{
    private readonly Dictionary<string, MaterialItem> _byKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, MaterialKind> _kindsByEquipmentId;

    public MaterialRegistry(IEnumerable<MaterialItem> materials, IReadOnlyCollection<CraftingRecipe> recipes)
    {
        foreach (var material in materials)
        {
            _byKey.TryAdd(ContentKey.Of(material), material);
        }

        var processed = recipes.Where(recipe => recipe.Produces is not null)
            .SelectMany(recipe => _byKey.Values.Where(recipe.Accepts).Select(material => new CraftingOrder(recipe, material).CreateItem()))
            .ToArray();
        foreach (var item in processed)
        {
            _byKey.TryAdd(item.Key, new MaterialItem(item.Name, item.Level, item.Weight, item.Id, item.Kind));
        }

        _kindsByEquipmentId = recipes.Where(recipe => recipe.Produces is null && recipe.ProductItemId is null)
            .ToDictionary(recipe => recipe.EquipmentId, recipe => recipe.MaterialKind, StringComparer.OrdinalIgnoreCase);
    }

    public MaterialItem? Find(string key) => _byKey.GetValueOrDefault(key);

    /// <summary>The material called <paramref name="name"/> that <paramref name="equipment"/> is made of.</summary>
    public MaterialItem? FindFor(IEquipmentTemplate equipment, string name)
    {
        var named = _byKey.Values.Where(material => string.Equals(material.Name, name, StringComparison.OrdinalIgnoreCase)).ToArray();
        return _kindsByEquipmentId.TryGetValue(equipment.Id, out var kind)
            ? named.FirstOrDefault(material => material.Kind == kind) ?? named.FirstOrDefault()
            : named.FirstOrDefault();
    }
}
