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

    /// <summary>Applying an effect the bearer already has replaces it with the new one, even when the new one is weaker.</summary>
    public void Apply(ActiveEffect effect)
    {
        if (Find(effect.Definition.Id) is { } current)
        {
            _effects.Remove(current);
        }

        _effects.Add(effect);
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
    public float Modifier(PropertyType property) => BestOf(_effects
        .SelectMany(effect => effect.Parts<PropertyModifierPart>())
        .Where(part => part.Property == property).Select(part => part.Value));

    /// <summary>What the effects add to an attribute, in points, with the same rule as <see cref="Modifier(PropertyType)"/>.</summary>
    public float Modifier(AttributeType attribute) => BestOf(_effects
        .SelectMany(effect => effect.Parts<AttributeModifierPart>())
        .Where(part => part.Attribute == attribute).Select(part => part.Value));

    /// <summary>Whether any of the effects stops the bearer from making weapon attacks.</summary>
    public bool BlocksAttacks => Restrictions.Any(restriction => restriction.BlocksAttacks());

    /// <summary>Whether any of the effects stops the bearer from using a power of this category.</summary>
    public bool BlocksPowers(PowerCategory category) => Restrictions.Any(restriction => restriction.BlocksPowers(category));

    private IEnumerable<Restriction> Restrictions => _effects.SelectMany(effect => effect.Parts<RestrictionPart>())
        .Select(part => part.Restriction);

    private static float BestOf(IEnumerable<float> values)
    {
        var all = values.ToArray();
        return all.Where(value => value > 0).DefaultIfEmpty(0).Max() + all.Where(value => value < 0).DefaultIfEmpty(0).Min();
    }

    private ActiveEffect? Find(string effectId) =>
        _effects.FirstOrDefault(effect => string.Equals(effect.Definition.Id, effectId, StringComparison.OrdinalIgnoreCase));
}
