using System.Collections.Frozen;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Content;

public sealed class MonsterTemplate
{
    public MonsterTemplate(string name, LifeConfig life, SpriteReference sprite, EquipmentPool equipment,
        IReadOnlyDictionary<AttributeType, float>? attributeBonuses = null, IReadOnlyDictionary<SkillType, float>? skillBonuses = null,
        string monsterClass = "Combatant")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(equipment);
        ArgumentException.ThrowIfNullOrWhiteSpace(monsterClass);
        Name = name;
        Class = monsterClass;
        Life = life;
        Sprite = sprite;
        Equipment = equipment;
        AttributeBonuses = CaptureBonuses(attributeBonuses, nameof(attributeBonuses));
        SkillBonuses = CaptureBonuses(skillBonuses, nameof(skillBonuses));
    }

    public string Name { get; }
    public string Class { get; }
    public LifeConfig Life { get; }
    public SpriteReference Sprite { get; }
    public EquipmentPool Equipment { get; }
    public IReadOnlyDictionary<AttributeType, float> AttributeBonuses { get; }
    public IReadOnlyDictionary<SkillType, float> SkillBonuses { get; }

    private static IReadOnlyDictionary<TStat, float> CaptureBonuses<TStat>(
        IReadOnlyDictionary<TStat, float>? bonuses, string argument) where TStat : struct, Enum
    {
        if (bonuses is null)
        {
            return FrozenDictionary<TStat, float>.Empty;
        }

        if (bonuses.Any(entry => !Enum.IsDefined(entry.Key) || !float.IsFinite(entry.Value)))
        {
            throw new ArgumentException("Monster stat bonuses must specify a valid stat and a finite amount.", argument);
        }

        return bonuses.ToFrozenDictionary();
    }
}
