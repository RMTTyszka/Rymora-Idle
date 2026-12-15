using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Content;

public sealed class Race
{
    /// <summary>The largest penalty a race can give to an attribute.</summary>
    public const float MaxAttributePenalty = 5;

    public Race(string id, string name, IReadOnlyDictionary<AttributeType, float>? attributeBonuses = null,
        bool isHeroRace = false, IReadOnlyDictionary<PropertyType, float>? propertyBonuses = null,
        CreatureTraits? traits = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Id = id;
        Name = name;
        IsHeroRace = isHeroRace;
        AttributeBonuses = StatBonuses.Capture(attributeBonuses, nameof(attributeBonuses));
        PropertyBonuses = StatBonuses.CapturePropertyBonuses(propertyBonuses, nameof(propertyBonuses));
        Traits = traits ?? CreatureTraits.None;
        if (!Traits.IsValid())
        {
            throw new ArgumentException($"Race {name} has an invalid innate effect or damage reaction.", nameof(traits));
        }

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

    /// <summary>Property points (bonuses and penalties) every creature of this race has, whatever its level.</summary>
    public IReadOnlyDictionary<PropertyType, float> PropertyBonuses { get; }

    /// <summary>The innate effects and damage reactions every creature of this race has.</summary>
    public CreatureTraits Traits { get; }
}
