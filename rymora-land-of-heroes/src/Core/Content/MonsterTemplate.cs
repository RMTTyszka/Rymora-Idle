using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Content;

public sealed class MonsterTemplate
{
    public MonsterTemplate(string name, MonsterArchetype archetype, LifeConfig life, SpriteReference sprite, EquipmentPool equipment,
        IReadOnlyDictionary<AttributeType, float>? attributeBonuses = null, IReadOnlyDictionary<SkillType, float>? skillBonuses = null,
        Race? race = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(archetype);
        ArgumentNullException.ThrowIfNull(equipment);
        Name = name;
        Race = race;
        Archetype = archetype;
        Life = life;
        Sprite = sprite;
        Equipment = equipment;
        AttributeBonuses = StatBonuses.Sum(race?.AttributeBonuses ?? StatBonuses.None<AttributeType>(),
            StatBonuses.Capture(attributeBonuses, nameof(attributeBonuses)));
        SkillBonuses = StatBonuses.Sum(archetype.SkillBonuses, StatBonuses.Capture(skillBonuses, nameof(skillBonuses)));
    }

    public string Name { get; }

    /// <summary>The race of the monster, or null when it has none.</summary>
    public Race? Race { get; }

    public MonsterArchetype Archetype { get; }
    public LifeConfig Life { get; }
    public SpriteReference Sprite { get; }
    public EquipmentPool Equipment { get; }
    /// <summary>The race attribute points plus the monster's own attribute points.</summary>
    public IReadOnlyDictionary<AttributeType, float> AttributeBonuses { get; }

    /// <summary>The archetype skill points plus the monster's own skill points.</summary>
    public IReadOnlyDictionary<SkillType, float> SkillBonuses { get; }
}
