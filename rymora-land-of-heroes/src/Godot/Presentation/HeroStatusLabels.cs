using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

internal static class HeroStatusLabels
{
    public static string Attribute(AttributeType attribute) => EnumLabels.Words(attribute);

    public static string Skill(SkillType skill) => skill switch
    {
        SkillType.Armslore => "Arms lore",
        SkillType.Carpentery => "Carpentry",
        SkillType.Heavyweaponship => "Heavy weapons",
        SkillType.Military => "Military training",
        SkillType.Reflex => "Reflexes",
        SkillType.Swordmanship => "Swordsmanship",
        _ => EnumLabels.Words(skill)
    };

    public static string Property(PropertyType property) => property switch
    {
        PropertyType.Resiliense => "Resilience",
        PropertyType.Counter => "Counterattack",
        _ => EnumLabels.Words(property)
    };
}
