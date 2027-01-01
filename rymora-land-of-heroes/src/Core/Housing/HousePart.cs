using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Housing;

/// <summary>
/// One part of building a house (Ramiro, 2027-01-01): the house belongs to the three heroes, so it is built with several skills.
/// Each part is tested with its own skill and asks for its own material; AnimalTaming asks for tests only.
/// </summary>
public enum HousePart
{
    Carpentry,
    Blacksmithing,
    Gathering,
    AnimalTaming
}

public static class HousePartExtensions
{
    public static SkillType Skill(this HousePart part) => part switch
    {
        HousePart.Carpentry => SkillType.Carpentery,
        HousePart.Blacksmithing => SkillType.Blacksmithing,
        HousePart.Gathering => SkillType.Gathering,
        HousePart.AnimalTaming => SkillType.AnimalTaming,
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, "Unknown house part.")
    };

    /// <summary>The material the part is built from, or null for a part that only asks for tests.</summary>
    public static MaterialKind? Material(this HousePart part) => part switch
    {
        HousePart.Carpentry => MaterialKind.Plank,
        HousePart.Blacksmithing => MaterialKind.Ingot,
        HousePart.Gathering => MaterialKind.Herb,
        HousePart.AnimalTaming => null,
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, "Unknown house part.")
    };
}
