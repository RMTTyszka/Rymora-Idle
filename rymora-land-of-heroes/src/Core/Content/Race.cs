using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Content;

public sealed class Race
{
    public Race(string id, string name, IReadOnlyDictionary<AttributeType, float>? attributeBonuses = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Id = id;
        Name = name;
        AttributeBonuses = StatBonuses.Capture(attributeBonuses, nameof(attributeBonuses));
    }

    public string Id { get; }
    public string Name { get; }

    /// <summary>Attribute points (bonuses and penalties) added to every creature of this race.</summary>
    public IReadOnlyDictionary<AttributeType, float> AttributeBonuses { get; }
}
