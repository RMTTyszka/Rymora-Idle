using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Content;

public sealed class MonsterArchetype
{
    public MonsterArchetype(string id, string name, IReadOnlyDictionary<SkillType, float>? skillBonuses = null,
        IReadOnlyDictionary<PropertyType, float>? propertyBonuses = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Id = id;
        Name = name;
        SkillBonuses = StatBonuses.Capture(skillBonuses, nameof(skillBonuses));
        PropertyBonuses = StatBonuses.CapturePropertyBonuses(propertyBonuses, nameof(propertyBonuses));
    }

    public string Id { get; }
    public string Name { get; }

    /// <summary>Skill points added to every monster of this archetype when it is instantiated.</summary>
    public IReadOnlyDictionary<SkillType, float> SkillBonuses { get; }

    /// <summary>Innate property points given to every monster of this archetype, fixed at any level.</summary>
    public IReadOnlyDictionary<PropertyType, float> PropertyBonuses { get; }
}
