namespace RymoraLandOfHeroes.Core.CharacterCreation;

/// <summary>A reason a hero draft cannot start the game yet.</summary>
public enum HeroDraftIssue
{
    NameMissing,
    NameTooLong,
    NameTaken,
    RaceMissing,
    RaceNotForHeroes,
    WeaponMissing,
    WeaponNotForMainHand,
    AttributePointsUnspent,
    AttributeAtZero,
    SkillPointsUnspent
}
