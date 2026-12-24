using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Crafting;

/// <summary>
/// Jewelry, the gear made of gems at the jeweler, is set in metal: besides its gems every piece takes one ingot of the
/// gems' level or higher (Ramiro, 2026-12-24).
/// </summary>
public static class JewelryRule
{
    public static CraftingSetting Setting { get; } = new(MaterialKind.Ingot, 1);
}
