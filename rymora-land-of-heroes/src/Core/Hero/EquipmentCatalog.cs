using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>
/// Moves equipment between the two shapes it has: a stack in a backpack and a piece worn by a hero. A backpack stack
/// names the piece and its material (<c>pieceId:materialKey</c>, the key crafting stores it under, whose material can be a
/// processed one, such as <c>swordId:ingot:oreId</c>) and a worn piece
/// carries its level and the name of its material; everything else is read from the current content.
/// </summary>
public sealed class EquipmentCatalog
{
    private const char MaterialSeparator = ':';

    private readonly Dictionary<string, IEquipmentTemplate> _templates = new(StringComparer.OrdinalIgnoreCase);
    private readonly MaterialRegistry _materials;
    private readonly EquipmentFactory _factory = new();

    public EquipmentCatalog(
        IEnumerable<WeaponTemplate> weapons, IEnumerable<IEquipmentTemplate> otherEquipment, MaterialRegistry materials)
    {
        _materials = materials;
        foreach (var template in weapons.Cast<IEquipmentTemplate>().Concat(otherEquipment))
        {
            _templates.TryAdd(ContentKey.Of(template), template);
        }
    }

    public static EquipmentCatalog Empty { get; } = new([], [], new MaterialRegistry([], []));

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

        var split = item.Id.IndexOf(MaterialSeparator);
        if (split <= 0 || !_templates.TryGetValue(item.Id[..split], out var template)
            || _materials.Find(item.Id[(split + 1)..]) is not { } material)
        {
            return null;
        }

        return _factory.Create(template, item.Level, material);
    }

    /// <summary>One unit of the material or piece stored in backpacks under <paramref name="key"/>, or null when the content has none.</summary>
    public Item? FindItem(string key, int level)
    {
        if (_materials.Find(key) is { } material)
        {
            return new Item(material.Name, level, material.Weight, 1, material.Id, material.Kind);
        }

        return CreateInstance(new Item(key, level, 0, 1, key)) is { } piece ? CreateItem(piece) : null;
    }

    /// <summary>The backpack stack of one unit of a worn piece, stored under the id crafting gives the same piece.</summary>
    public Item CreateItem(IEquipmentInstance piece)
    {
        var key = ContentKey.Of(piece);
        if (piece.Material is not { } materialName)
        {
            return new Item(piece.Name, piece.Level, piece.Weight, 1, key);
        }

        var materialKey = _materials.FindFor(piece, materialName) is { } material ? ContentKey.Of(material) : materialName;
        return new Item(piece.Name, piece.Level, piece.Weight, 1, $"{key}{MaterialSeparator}{materialKey}", Material: materialName);
    }
}
