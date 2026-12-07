using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Party;

/// <summary>
/// A stack in the group's inventory. Kind comes from the material catalog and decides which merchants buy it.
/// Crafted equipment has no kind and names the material it was made of.
/// </summary>
public sealed record Item(string Name, int Level, float Weight, int Quantity, string Id = "", MaterialKind? Kind = null, string? Material = null)
{
    public Item WithQuantity(int quantity) => this with { Quantity = quantity };
}
