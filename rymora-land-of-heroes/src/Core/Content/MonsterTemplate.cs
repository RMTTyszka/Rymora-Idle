using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Content;

public sealed class MonsterTemplate
{
    public MonsterTemplate(string name, MonsterClass monsterClass, LifeConfig life, SpriteReference sprite, EquipmentPool equipment,
        IReadOnlyDictionary<AttributeType, float>? attributeBonuses = null, IReadOnlyDictionary<SkillType, float>? skillBonuses = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(monsterClass);
        ArgumentNullException.ThrowIfNull(equipment);
        Name = name;
        Class = monsterClass;
        Life = life;
        Sprite = sprite;
        Equipment = equipment;
        AttributeBonuses = StatBonuses.Capture(attributeBonuses, nameof(attributeBonuses));
        SkillBonuses = StatBonuses.Sum(monsterClass.SkillBonuses, StatBonuses.Capture(skillBonuses, nameof(skillBonuses)));
    }

    public string Name { get; }
    public MonsterClass Class { get; }
    public LifeConfig Life { get; }
    public SpriteReference Sprite { get; }
    public EquipmentPool Equipment { get; }
    public IReadOnlyDictionary<AttributeType, float> AttributeBonuses { get; }

    /// <summary>The class skill points plus the monster's own skill points.</summary>
    public IReadOnlyDictionary<SkillType, float> SkillBonuses { get; }
}
