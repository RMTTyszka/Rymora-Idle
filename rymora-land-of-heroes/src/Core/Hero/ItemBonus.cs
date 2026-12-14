namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>What an equipped item gives for its level.</summary>
public abstract record ItemBonus(float Amount);

/// <summary>Adds to a Property of the wearer, as an innate bonus.</summary>
public sealed record PropertyBonus(PropertyType Property, float Amount) : ItemBonus(Amount);

/// <summary>Adds levels to a skill, which count as the skill's value (points divided by the skill's divisor), not points.</summary>
public sealed record SkillLevelBonus(SkillType Skill, float Amount) : ItemBonus(Amount);
