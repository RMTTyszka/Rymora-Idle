using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.CharacterCreation;

/// <summary>What the player has chosen so far for one starting hero.</summary>
public sealed class HeroDraft(CharacterCreationConfig config)
{
    public string Name { get; set; } = string.Empty;
    public Race? Race { get; set; }
    public WeaponTemplate? Weapon { get; set; }

    public PointAllocation<AttributeType> Attributes { get; } =
        new(config.AttributePointsToDistribute, config.MaxDistributedPointsPerAttribute);

    public PointAllocation<SkillType> Skills { get; } =
        new(config.SkillPointsToDistribute, config.MaxDistributedPointsPerSkill);

    /// <summary>The name without the whitespace around it, which is what the hero is called.</summary>
    public string TrimmedName => Name.Trim();
}
