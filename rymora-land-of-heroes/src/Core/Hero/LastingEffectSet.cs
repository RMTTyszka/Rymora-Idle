using RymoraLandOfHeroes.Core.Effects;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>
/// An effect a hero carries beyond combat, such as an elixir's, for <paramref name="RemainingSeconds"/> more of play time.
/// <paramref name="ElapsedSeconds"/> is how long it has lasted, which places the ticks of its damage and healing over time.
/// <paramref name="Elixir"/> tells an elixir's effect, of which a creature carries only one. <paramref name="Bonus"/> is the type
/// of the bonus its source gives (furniture gives Furniture bonuses), or null for the ones with no type, such as an item's.
/// </summary>
public sealed record LastingEffect(EffectDefinition Definition, float RemainingSeconds, float ElapsedSeconds = 0, bool Elixir = false,
    BonusType? Bonus = null)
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
public sealed class LastingEffectSet : IEffectRestrictions
{
    private readonly List<LastingEffect> _effects = [];

    public IReadOnlyList<LastingEffect> All => _effects;

    /// <summary>
    /// Gaining an effect the creature already carries replaces it with the new one, as an effect applied again by a source
    /// of the same bonus type does in combat. A creature carries one elixir at a time (Ramiro, 2026-12-24): an
    /// <paramref name="elixir"/>'s effect replaces the one of the elixir it carried before. Returns the effects it replaced.
    /// </summary>
    public IReadOnlyList<LastingEffect> Add(EffectDefinition definition, float seconds, bool elixir = false, BonusType? bonus = null)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (!float.IsFinite(seconds) || seconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), "A lasting effect needs a positive duration.");
        }

        return Put(new LastingEffect(definition, seconds, Elixir: elixir, Bonus: bonus));
    }

    private List<LastingEffect> Put(LastingEffect effect)
    {
        var replaced = _effects.FindAll(carried => (string.Equals(carried.EffectId, effect.EffectId, StringComparison.OrdinalIgnoreCase)
            && carried.Bonus == effect.Bonus) || (effect.Elixir && carried.Elixir));
        _effects.RemoveAll(replaced.Contains);
        _effects.Add(effect);
        return replaced;
    }

    public bool BlocksHealOverTime => Restrictions.Any(part => part.CannotHealOverTime);

    public bool BlocksDirectHeals => Restrictions.Any(part => part.CannotBeDirectHealed);

    private IEnumerable<RestrictionPart> Restrictions => _effects.SelectMany(effect => effect.Definition.Parts.OfType<RestrictionPart>());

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
    public void Restore(IEnumerable<(string EffectId, float RemainingSeconds, float ElapsedSeconds, bool Elixir, BonusType? Bonus)> effects,
        Func<string, EffectDefinition?> find)
    {
        _effects.Clear();
        foreach (var (effectId, remaining, elapsed, elixir, bonus) in effects)
        {
            if (float.IsFinite(remaining) && remaining > 0 && find(effectId) is { } definition)
            {
                Put(new LastingEffect(definition, remaining, float.IsFinite(elapsed) ? Math.Max(0, elapsed) : 0, elixir, bonus));
            }
        }
    }

    /// <summary>
    /// Removes the effects a source of <paramref name="bonus"/> gave, such as the bonuses of furniture when the creature rests again.
    /// Returns whether it carried any.
    /// </summary>
    public bool RemoveBonus(BonusType bonus) => _effects.RemoveAll(effect => effect.Bonus == bonus) > 0;

    /// <summary>What the effects add to an attribute, in points. Bonuses of different types add up; within a type only the best bonus and the worst penalty count.</summary>
    public float Modifier(AttributeType attribute) => BonusStacking.Total(_effects
        .SelectMany(effect => effect.Definition.Parts.OfType<AttributeModifierPart>().Where(part => part.Attribute == attribute)
            .Select(part => (effect.Bonus, part.Value))));

    /// <summary>What the effects add to a property, with the same rule as <see cref="Modifier(AttributeType)"/>.</summary>
    public float Modifier(PropertyType property) => BonusStacking.Total(_effects
        .SelectMany(effect => effect.Definition.Parts.OfType<PropertyModifierPart>().Where(part => part.Property == property)
            .Select(part => (effect.Bonus, part.Value))));
}
