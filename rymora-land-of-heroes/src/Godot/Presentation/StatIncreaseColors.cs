using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>The colors of the messages that announce a skill (green) or an attribute (yellow) going up.</summary>
internal static class StatIncreaseColors
{
    private static readonly Color Skill = new(0.45f, 0.80f, 0.45f);
    private static readonly Color Attribute = new(0.93f, 0.73f, 0.27f);

    public static Color? Of(ActivityEventKind kind) => kind switch
    {
        ActivityEventKind.SkillIncreased => Skill,
        ActivityEventKind.AttributeIncreased => Attribute,
        _ => null
    };

    public static Color? Of(CombatEventType type) => type switch
    {
        CombatEventType.SkillIncreased => Skill,
        CombatEventType.AttributeIncreased => Attribute,
        _ => null
    };
}
