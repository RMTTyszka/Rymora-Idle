using System.Linq;
using RymoraLandOfHeroes.Core.CharacterCreation;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

internal static class CharacterCreationLabels
{
    private const string NoBonuses = "No race bonuses";

    public static string Issue(HeroDraftIssue issue) => issue switch
    {
        HeroDraftIssue.NameMissing => "Name required",
        HeroDraftIssue.NameTooLong => "Name too long",
        HeroDraftIssue.NameTaken => "Name already used",
        HeroDraftIssue.RaceMissing => "Race required",
        HeroDraftIssue.RaceNotForHeroes => "Race not available",
        HeroDraftIssue.WeaponMissing => "Weapon required",
        HeroDraftIssue.WeaponNotForMainHand => "Weapon not for the main hand",
        HeroDraftIssue.AttributePointsUnspent => "Attribute points left",
        HeroDraftIssue.AttributeAtZero => "Attribute at 0",
        HeroDraftIssue.SkillPointsUnspent => "Skill points left",
        _ => issue.ToString()
    };

    public static string RaceBonuses(Race? race)
    {
        var bonuses = race?.AttributeBonuses.Where(bonus => bonus.Value != 0).OrderBy(bonus => bonus.Key).ToArray() ?? [];
        return bonuses.Length == 0
            ? NoBonuses
            : string.Join(", ", bonuses.Select(bonus => $"{HeroStatusLabels.Attribute(bonus.Key)} {bonus.Value:+0.#;-0.#}"));
    }

    public static string Weapon(WeaponTemplate? weapon) =>
        weapon is null ? string.Empty : $"{EnumLabels.Words(weapon.Size)} · {EnumLabels.Words(weapon.DamageCategory)}";
}
