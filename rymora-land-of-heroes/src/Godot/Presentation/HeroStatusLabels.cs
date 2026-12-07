using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

internal static class HeroStatusLabels
{
    public static string Attribute(AttributeType attribute) => attribute switch
    {
        AttributeType.Strength => "Força",
        AttributeType.Agility => "Agilidade",
        AttributeType.Vitality => "Vitalidade",
        AttributeType.Wisdom => "Sabedoria",
        AttributeType.Intuition => "Intuição",
        AttributeType.Charisma => "Carisma",
        _ => attribute.ToString()
    };

    public static string Skill(SkillType skill) => skill switch
    {
        SkillType.Alchemy => "Alquimia",
        SkillType.Anatomy => "Anatomia",
        SkillType.AnimalTaming => "Domar animais",
        SkillType.Archery => "Arquearia",
        SkillType.Armorcrafting => "Fabricação de armaduras",
        SkillType.Armslore => "Conhecimento de armas",
        SkillType.Awareness => "Percepção",
        SkillType.Blacksmithing => "Ferraria",
        SkillType.Bowcrafting => "Fabricação de arcos",
        SkillType.Carpentery => "Carpintaria",
        SkillType.Fencing => "Esgrima",
        SkillType.Gathering => "Coleta",
        SkillType.Healing => "Cura",
        SkillType.Heavyweaponship => "Armas pesadas",
        SkillType.Jewelcrafting => "Joalheria",
        SkillType.Leatherworking => "Trabalho em couro",
        SkillType.Lore => "Conhecimento",
        SkillType.Lumberjacking => "Corte de madeira",
        SkillType.Magery => "Magia",
        SkillType.Mercantilism => "Mercantilismo",
        SkillType.Military => "Treinamento militar",
        SkillType.Mining => "Mineração",
        SkillType.Parry => "Aparar golpes",
        SkillType.Reflex => "Reflexos",
        SkillType.ResistSpells => "Resistência a feitiços",
        SkillType.Skinning => "Esfolamento",
        SkillType.Stealth => "Furtividade",
        SkillType.Swordmanship => "Espadas",
        SkillType.SpiritSpeaking => "Comunicação com espíritos",
        SkillType.Tactics => "Tática",
        SkillType.Tailoring => "Alfaiataria",
        SkillType.Wrestling => "Luta desarmada",
        _ => skill.ToString()
    };

    public static string Property(PropertyType property) => property switch
    {
        PropertyType.Critical => "Crítico",
        PropertyType.Resiliense => "Resiliência",
        PropertyType.Hit => "Acerto",
        PropertyType.PowerAttack => "Poder de ataque",
        PropertyType.Evasion => "Esquiva",
        PropertyType.PowerDefense => "Poder de defesa",
        PropertyType.SpiritPoints => "Pontos de espírito",
        PropertyType.Life => "Vida",
        PropertyType.ValiantPoints => "Pontos de bravura",
        PropertyType.Protection => "Proteção",
        PropertyType.Fortitude => "Fortitude",
        PropertyType.AttackDamage => "Dano de ataque",
        PropertyType.PowerDamage => "Dano de poder",
        PropertyType.AttackSpeed => "Velocidade de ataque",
        PropertyType.CastingSpeed => "Velocidade de conjuração",
        PropertyType.CriticalDamage => "Dano crítico",
        PropertyType.ArmorPenetration => "Penetração de armadura",
        PropertyType.Reaction => "Reação",
        PropertyType.Counter => "Contra-ataque",
        PropertyType.Threat => "Ameaça",
        _ => property.ToString()
    };
}
