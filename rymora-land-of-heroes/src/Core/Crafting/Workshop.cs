using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Crafting;

/// <summary>A place service where materials are processed and equipment is crafted.</summary>
public enum Workshop
{
    Forge,
    Tannery,
    Sawmill,
    Jeweler,
    Tailor,
    Apothecary
}

public static class WorkshopRules
{
    /// <summary>The skill every attempt at <paramref name="workshop"/> tests.</summary>
    public static SkillType Skill(this Workshop workshop) => workshop switch
    {
        Workshop.Forge => SkillType.Blacksmithing,
        Workshop.Tannery => SkillType.Leatherworking,
        Workshop.Sawmill => SkillType.Carpentery,
        Workshop.Jeweler => SkillType.Tinkering,
        Workshop.Tailor => SkillType.Tailoring,
        Workshop.Apothecary => SkillType.Alchemy,
        _ => throw new ArgumentOutOfRangeException(nameof(workshop), workshop, "Unknown workshop.")
    };

    /// <summary>
    /// Equipment is crafted where its material is worked: metal at the forge, leather at the tannery, timber at the sawmill
    /// and gems at the jeweler. Planks are sawn pieces too: furniture is made of them at the sawmill (Ramiro, 2027-01-01).
    /// </summary>
    public static Workshop ForEquipmentMaterial(MaterialKind kind) => kind switch
    {
        MaterialKind.Ingot => Workshop.Forge,
        MaterialKind.Leather => Workshop.Tannery,
        MaterialKind.Timber or MaterialKind.Plank => Workshop.Sawmill,
        MaterialKind.Gem => Workshop.Jeweler,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Equipment cannot be crafted from this material.")
    };
}
