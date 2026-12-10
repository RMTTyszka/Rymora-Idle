using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.CharacterCreation;

/// <summary>What the player has chosen so far for one starting hero.</summary>
public sealed class HeroDraft(PointAllocation<AttributeType> attributes, PointAllocation<SkillType> skills)
{
    public string Name { get; set; } = string.Empty;
    public Race? Race { get; set; }
    public WeaponTemplate? Weapon { get; set; }

    public PointAllocation<AttributeType> Attributes { get; } = attributes;

    public PointAllocation<SkillType> Skills { get; } = skills;

    /// <summary>The name without the whitespace around it, which is what the hero is called.</summary>
    public string TrimmedName => Name.Trim();
}
