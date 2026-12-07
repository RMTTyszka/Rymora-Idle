using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Loot;

namespace RymoraLandOfHeroes.Core.Content;

public sealed class MonsterTemplate
{
    public MonsterTemplate(string name, MonsterArchetype archetype, LifeConfig life, SpriteReference sprite, EquipmentPool equipment,
        IReadOnlyDictionary<AttributeType, float>? attributeBonuses = null, IReadOnlyDictionary<SkillType, float>? skillBonuses = null,
        Race? race = null, IReadOnlyList<ItemDrop>? drops = null)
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
        Drops = CaptureDrops(drops);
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

    /// <summary>What the monster can drop when it dies. Each item appears at most once.</summary>
    public IReadOnlyList<ItemDrop> Drops { get; }

    private static IReadOnlyList<ItemDrop> CaptureDrops(IReadOnlyList<ItemDrop>? drops)
    {
        if (drops is null)
        {
            return [];
        }

        if (drops.Any(drop => drop is null))
        {
            throw new ArgumentException("Drop list cannot contain empty entries.", nameof(drops));
        }

        if (drops.DistinctBy(drop => drop.Item.Id, StringComparer.OrdinalIgnoreCase).Count() != drops.Count)
        {
            throw new ArgumentException("Drop list cannot repeat an item.", nameof(drops));
        }

        return drops.ToArray();
    }
}
