using RymoraLandOfHeroes.Core.Effects;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>
/// An effect a hero carries beyond combat, such as an elixir's, for <paramref name="RemainingSeconds"/> more of play time.
/// <paramref name="ElapsedSeconds"/> is how long it has lasted, which places the ticks of its damage and healing over time.
/// </summary>
public sealed record LastingEffect(EffectDefinition Definition, float RemainingSeconds, float ElapsedSeconds = 0)
{
    public string EffectId => Definition.Id;
}

/// <summary>One tick of damage or healing over time, <paramref name="DueAt"/> seconds from now.</summary>
public readonly record struct LastingEffectTick(float DueAt, LastingEffect Effect, OverTimePart Part);

/// <summary>
/// The effects a hero carries beyond combat, each until its play time runs out (Ramiro, 2026-12-24). A save keeps only
/// each effect's id: what it does is read from the effects catalog when the save is loaded. They act in and out of combat:
/// their bonuses count everywhere the value is read ("bonus de str é bonus de str"), and outside combat their damage and
/// healing over time tick in play time and their restrictions stop what they take away.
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

        Put(new LastingEffect(definition, seconds));
    }

    private void Put(LastingEffect effect)
    {
        _effects.RemoveAll(carried => string.Equals(carried.EffectId, effect.EffectId, StringComparison.OrdinalIgnoreCase));
        _effects.Add(effect);
    }

    /// <summary>
    /// Whether an effect takes away healing over time: the passive life recovery and the heal over time effects stop while
    /// it lasts.
    /// </summary>
    public bool BlocksHealOverTime => _effects.Any(effect => effect.Definition.Parts.OfType<RestrictionPart>().Any(part => part.CannotHealOverTime));

    /// <summary>The ticks of damage and healing over time that fall within the next <paramref name="seconds"/>, in the order they happen.</summary>
    public IReadOnlyList<LastingEffectTick> TicksWithin(float seconds) => _effects
        .SelectMany(effect => effect.Definition.Parts.OfType<OverTimePart>()
            .SelectMany(part => part.TickTimes(effect.ElapsedSeconds, Math.Min(seconds, effect.RemainingSeconds))
                .Select(dueAt => new LastingEffectTick(dueAt, effect, part))))
        .OrderBy(tick => tick.DueAt)
        .ToArray();

    /// <summary>Counts <paramref name="seconds"/> of play time down from every effect and drops the ones that ran out.</summary>
    public void Advance(float seconds)
    {
        if (seconds <= 0)
        {
            return;
        }

        for (var index = _effects.Count - 1; index >= 0; index--)
        {
            var effect = _effects[index];
            if (effect.RemainingSeconds > seconds)
                _effects[index] = effect with { RemainingSeconds = effect.RemainingSeconds - seconds, ElapsedSeconds = effect.ElapsedSeconds + seconds };
            else
                _effects.RemoveAt(index);
        }
    }

    /// <summary>Puts back the effects of a save, skipping the ones <paramref name="find"/> no longer finds in the catalog.</summary>
    public void Restore(IEnumerable<(string EffectId, float RemainingSeconds, float ElapsedSeconds)> effects, Func<string, EffectDefinition?> find)
    {
        _effects.Clear();
        foreach (var (effectId, remaining, elapsed) in effects)
        {
            if (float.IsFinite(remaining) && remaining > 0 && find(effectId) is { } definition)
            {
                Put(new LastingEffect(definition, remaining, float.IsFinite(elapsed) ? Math.Max(0, elapsed) : 0));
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
