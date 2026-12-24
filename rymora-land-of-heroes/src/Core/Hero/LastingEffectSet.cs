namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>An effect a hero carries beyond combat, such as an elixir's, for <paramref name="RemainingSeconds"/> more of play time.</summary>
public sealed record LastingEffect(string EffectId, float RemainingSeconds);

/// <summary>
/// The effects a hero carries beyond combat, each until its play time runs out (Ramiro, 2026-12-24). Only the effect's id
/// is kept: what it does is read from the effects catalog every time.
/// </summary>
public sealed class LastingEffectSet
{
    private readonly List<LastingEffect> _effects = [];

    public IReadOnlyList<LastingEffect> All => _effects;

    /// <summary>
    /// Gaining an effect the hero already carries replaces it with the new one, as an effect applied again by a source of
    /// the same bonus type does in combat.
    /// </summary>
    public void Add(string effectId, float seconds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(effectId);
        if (!float.IsFinite(seconds) || seconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), "A lasting effect needs a positive duration.");
        }

        _effects.RemoveAll(effect => SameEffect(effect, effectId));
        _effects.Add(new LastingEffect(effectId, seconds));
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

    /// <summary>Puts back the effects of a save, skipping the ones <paramref name="isKnown"/> no longer finds in the catalog.</summary>
    public void Restore(IEnumerable<LastingEffect> effects, Func<string, bool> isKnown)
    {
        _effects.Clear();
        foreach (var effect in effects.Where(effect => effect.RemainingSeconds > 0 && isKnown(effect.EffectId)))
        {
            Add(effect.EffectId, effect.RemainingSeconds);
        }
    }

    private static bool SameEffect(LastingEffect effect, string effectId) =>
        string.Equals(effect.EffectId, effectId, StringComparison.OrdinalIgnoreCase);
}
