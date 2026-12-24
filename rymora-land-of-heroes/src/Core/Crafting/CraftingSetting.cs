using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Crafting;

/// <summary>
/// A second material a recipe takes besides its main one, such as the ingot a ring is set in. It must be of the main
/// material's level or higher; the main material alone sets the item's level, name and the test's difficulty.
/// </summary>
public sealed record CraftingSetting(MaterialKind Kind, int Quantity)
{
    public bool IsValid() => Enum.IsDefined(Kind) && Quantity > 0;

    public bool Accepts(MaterialItem setting, MaterialItem main) => setting.Kind == Kind && setting.Level >= main.Level;
}
