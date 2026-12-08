using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>The effects acting on one combatant, and the rules that decide which of them count.</summary>
internal sealed class ActiveEffectSet
{
    private readonly List<ActiveEffect> _effects = [];

    public IReadOnlyList<ActiveEffect> All => _effects;

    public bool Has(string effectId) => Find(effectId) is not null;

    public bool Contains(ActiveEffect effect) => _effects.Contains(effect);

    /// <summary>
    /// A higher tier replaces the effect it finds, the same tier refreshes it to the new duration and a lower tier
    /// does nothing. Returns whether the effect was applied.
    /// </summary>
    public bool TryApply(ActiveEffect effect)
    {
        if (Find(effect.Definition.Id) is { } current)
        {
            if (effect.Tier < current.Tier)
            {
                return false;
            }

            _effects.Remove(current);
        }

        _effects.Add(effect);
        return true;
    }

    public void Restore(IEnumerable<ActiveEffect> effects)
    {
        _effects.Clear();
        _effects.AddRange(effects);
    }

    public bool Remove(ActiveEffect effect) => _effects.Remove(effect);

    public void Clear() => _effects.Clear();

    /// <summary>
    /// What the effects add to a property: of all the bonuses only the highest counts, and of all the penalties only
    /// the worst, whichever effects they come from.
    /// </summary>
    public float Modifier(PropertyType property)
    {
        var values = _effects.SelectMany(effect => effect.Parts<PropertyModifierPart>())
            .Where(part => part.Property == property).Select(part => part.Value).ToArray();
        return values.Where(value => value > 0).DefaultIfEmpty(0).Max() + values.Where(value => value < 0).DefaultIfEmpty(0).Min();
    }

    private ActiveEffect? Find(string effectId) =>
        _effects.FirstOrDefault(effect => string.Equals(effect.Definition.Id, effectId, StringComparison.OrdinalIgnoreCase));
}
