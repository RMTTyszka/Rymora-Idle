using RymoraLandOfHeroes.Core.Effects;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>An effect a hero carries beyond combat, such as an elixir's, for <paramref name="RemainingSeconds"/> more of play time.</summary>
public sealed record LastingEffect(EffectDefinition Definition, float RemainingSeconds)
{
    public string EffectId => Definition.Id;
}

/// <summary>
/// The effects a hero carries beyond combat, each until its play time runs out (Ramiro, 2026-12-24). A save keeps only
/// each effect's id: what it does is read from the effects catalog when the save is loaded. Their bonuses count
/// everywhere the value is read, in and out of combat ("bonus de str é bonus de str").
/// </summary>
public sealed class LastingEffectSet
{
    private readonly List<LastingEffect> _effects = [];

    public IReadOnlyList<LastingEffect> All => _effects;

    /// <summary>
    /// Gaining an effect the hero already carries replaces it with the new one, as an effect applied again by a source of
    /// the same bonus type does in combat.
    /// </summary>
    public void Add(EffectDefinition definition, float seconds)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (!float.IsFinite(seconds) || seconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), "A lasting effect needs a positive duration.");
        }

        _effects.RemoveAll(effect => string.Equals(effect.EffectId, definition.Id, StringComparison.OrdinalIgnoreCase));
        _effects.Add(new LastingEffect(definition, seconds));
    }

    /// <summary>Counts <paramref name="seconds"/> of play time down from every effect and drops the ones that ran out.</summary>
    public void Advance(float seconds)
    {
        if (seconds <= 0)
        {
            return;
        }

        for (var index = _effects.Count - 1; index >= 0; index--)
        {
            var remaining = _effects[index].RemainingSeconds - seconds;
            if (remaining > 0)
                _effects[index] = _effects[index] with { RemainingSeconds = remaining };
            else
                _effects.RemoveAt(index);
        }
    }

    /// <summary>Puts back the effects of a save, skipping the ones <paramref name="find"/> no longer finds in the catalog.</summary>
    public void Restore(IEnumerable<(string EffectId, float RemainingSeconds)> effects, Func<string, EffectDefinition?> find)
    {
        _effects.Clear();
        foreach (var (effectId, remaining) in effects)
        {
            if (remaining > 0 && find(effectId) is { } definition)
            {
                Add(definition, remaining);
            }
        }
    }

    /// <summary>What the effects add to an attribute, in points. They have no bonus type, so only the best bonus and the worst penalty count.</summary>
    public float Modifier(AttributeType attribute) => BonusStacking.Total(_effects
        .SelectMany(effect => effect.Definition.Parts.OfType<AttributeModifierPart>().Where(part => part.Attribute == attribute))
        .Select(part => ((BonusType?)null, part.Value)));

    /// <summary>What the effects add to a property, with the same rule as <see cref="Modifier(AttributeType)"/>.</summary>
    public float Modifier(PropertyType property) => BonusStacking.Total(_effects
        .SelectMany(effect => effect.Definition.Parts.OfType<PropertyModifierPart>().Where(part => part.Property == property))
        .Select(part => ((BonusType?)null, part.Value)));
}
