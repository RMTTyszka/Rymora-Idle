using System.Text.Json.Serialization;

namespace RymoraLandOfHeroes.Core.Hero;

[JsonConverter(typeof(JsonStringEnumConverter<AttributeType>))]
public enum AttributeType
{
    Strength,
    Agility,
    Vitality,
    Wisdom,
    Intuition,
    Charisma
}

[JsonConverter(typeof(JsonStringEnumConverter<SkillType>))]
public enum SkillType
{
    Alchemy,
    Anatomy,
    AnimalTaming,
    Archery,
    Armslore,
    Awareness,
    Blacksmithing,
    Carpentery,
    Fencing,
    Fishing,
    Gathering,
    Healing,
    Heavyweaponship,
    Jewelcrafting,
    Leatherworking,
    Lore,
    Lumberjacking,
    Magery,
    Mercantilism,
    Military,
    Mining,
    Parry,
    Prospecting,
    Reflex,
    ResistSpells,
    Skinning,
    Stealth,
    Swordmanship,
    SpiritSpeaking,
    Tactics,
    Tailoring,
    Tinkering,
    Vigor,
    Wrestling,
    Persuasion
}

[JsonConverter(typeof(JsonStringEnumConverter<PropertyType>))]
public enum PropertyType
{
    Critical,
    Resiliense,
    Hit,
    PowerAttack,
    Evasion,
    PowerDefense,
    SpiritPoints,
    Life,
    ValiantPoints,
    Protection,
    Fortitude,
    AttackDamage,
    PowerDamage,
    AttackSpeed,
    CastingSpeed,
    CriticalDamage,
    ArmorPenetration,
    Reaction,
    Counter,
    Threat
}
