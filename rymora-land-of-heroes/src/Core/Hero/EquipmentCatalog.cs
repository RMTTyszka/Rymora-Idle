using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>
/// Moves equipment between the two shapes it has: a stack in a backpack and a piece worn by a hero. A backpack stack
/// names the piece and its material (<c>pieceId:materialKey</c>, the key crafting stores it under) and a worn piece
/// carries its level and the name of its material; everything else is read from the current content.
/// </summary>
public sealed class EquipmentCatalog
{
    private const char MaterialSeparator = ':';

    private readonly Dictionary<string, IEquipmentTemplate> _templates = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, MaterialItem> _materialsByKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, MaterialItem> _materialsByName = new(StringComparer.OrdinalIgnoreCase);
    private readonly EquipmentFactory _factory = new();

    public EquipmentCatalog(
        IEnumerable<WeaponTemplate> weapons, IEnumerable<IEquipmentTemplate> otherEquipment, IEnumerable<MaterialItem> materials)
    {
        foreach (var template in weapons.Cast<IEquipmentTemplate>().Concat(otherEquipment))
        {
            _templates.TryAdd(KeyOf(template), template);
        }

        foreach (var material in materials)
        {
            _materialsByKey.TryAdd(MaterialKey(material), material);
            _materialsByName.TryAdd(material.Name, material);
        }
    }

    public static EquipmentCatalog Empty { get; } = new([], [], []);

    /// <summary>The piece a backpack stack holds, or null when the stack is not equipment of the current content.</summary>
    public IEquipmentInstance? CreateInstance(Item item)
    {
        if (item.Level < 1 || string.IsNullOrWhiteSpace(item.Id))
        {
            return null;
        }

        if (_templates.TryGetValue(item.Id, out var whole))
        {
            return _factory.Create(whole, item.Level);
        }

        var split = item.Id.LastIndexOf(MaterialSeparator);
        if (split <= 0 || !_templates.TryGetValue(item.Id[..split], out var template)
            || !_materialsByKey.TryGetValue(item.Id[(split + 1)..], out var material))
        {
            return null;
        }

        return _factory.Create(template, item.Level, material);
    }

    /// <summary>The backpack stack of one unit of a worn piece, stored under the id crafting gives the same piece.</summary>
    public Item CreateItem(IEquipmentInstance piece)
    {
        var key = KeyOf(piece);
        if (piece.Material is not { } materialName)
        {
            return new Item(piece.Name, piece.Level, piece.Weight, 1, key);
        }

        var materialKey = _materialsByName.TryGetValue(materialName, out var material) ? MaterialKey(material) : materialName;
        return new Item(piece.Name, piece.Level, piece.Weight, 1, $"{key}{MaterialSeparator}{materialKey}", Material: materialName);
    }

    private static string KeyOf(IEquipmentTemplate template) => string.IsNullOrWhiteSpace(template.Id) ? template.Name : template.Id;

    private static string MaterialKey(MaterialItem material) => string.IsNullOrWhiteSpace(material.Id) ? material.Name : material.Id;
}
