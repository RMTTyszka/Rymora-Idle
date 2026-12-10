using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Content;

public sealed class Race
{
    /// <summary>The largest penalty a race can give to an attribute.</summary>
    public const float MaxAttributePenalty = 5;

    public Race(string id, string name, IReadOnlyDictionary<AttributeType, float>? attributeBonuses = null,
        bool isHeroRace = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Id = id;
        Name = name;
        IsHeroRace = isHeroRace;
        AttributeBonuses = StatBonuses.Capture(attributeBonuses, nameof(attributeBonuses));
        if (AttributeBonuses.Values.Any(bonus => bonus < -MaxAttributePenalty))
        {
            throw new ArgumentException($"Race {name} has an attribute penalty above {MaxAttributePenalty}.", nameof(attributeBonuses));
        }
    }

    public string Id { get; }
    public string Name { get; }

    /// <summary>Whether this is a race for heroes. Any race can also be given to monsters.</summary>
    public bool IsHeroRace { get; }

    /// <summary>Attribute points (bonuses and penalties) added to every creature of this race.</summary>
    public IReadOnlyDictionary<AttributeType, float> AttributeBonuses { get; }
}
