using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Party;

/// <summary>
/// A stack in a hero's inventory. Kind comes from the material catalog and decides which merchants buy it.
/// Crafted equipment has no kind and names the material it was made of. Items from the items catalog have no kind and
/// carry their <see cref="Uses"/>. A locked stack cannot be sold or discarded.
/// </summary>
public sealed record Item(string Name, int Level, float Weight, int Quantity, string Id = "", MaterialKind? Kind = null, string? Material = null,
    ItemUses? Uses = null, bool Locked = false)
{
    /// <summary>What tells this item from others of the same level in an inventory.</summary>
    public string Key => ContentKey.Of(Id, Name);

    public static Item FromTemplate(ItemTemplate template, int quantity) =>
        new(template.Name, template.Level, template.Weight, quantity, template.Id, Uses: template.Uses);

    public Item WithQuantity(int quantity) => this with { Quantity = quantity };
}
