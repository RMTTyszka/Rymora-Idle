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
    /// Applying an effect the bearer already has from a source of the same bonus type replaces it with the new one, even when
    /// the new one is weaker. The same effect from a source of another type is a separate effect and both stay (Ramiro, 2026-12-22).
    /// An effect the bearer has as innate is never replaced: the application is blocked and this returns false.
    /// </summary>
    public bool Apply(ActiveEffect effect)
    {
        if (Find(effect.Definition.Id) is { IsInnate: true })
        {
            return false;
        }

        var current = _effects.FirstOrDefault(other => SameEffectAndType(other, effect));
        if (current is not null)
        {
            _effects.Remove(current);
        }

        _effects.Add(effect);
        return true;
    }

    /// <summary>Puts back the timed effects of a saved combat. The innate effects stay.</summary>
    public void Restore(IEnumerable<ActiveEffect> effects)
    {
        Clear();
        _effects.AddRange(effects.Where(effect => !effect.IsInnate));
    }

    public bool Remove(ActiveEffect effect) => _effects.Remove(effect);

    /// <summary>Takes away every timed effect. The innate effects stay for the whole combat.</summary>
    public void Clear() => _effects.RemoveAll(effect => !effect.IsInnate);

    /// <summary>Adds an effect the bearer has from its race or its kind.</summary>
    public void AddInnate(ActiveEffect effect)
    {
        _effects.RemoveAll(current => current.IsInnate && StringComparer.OrdinalIgnoreCase.Equals(current.Definition.Id, effect.Definition.Id));
        _effects.Add(effect);
    }

    /// <summary>
    /// What the effects add to a property. Bonuses of different types add up. Innate bonuses (innate effects and passive
    /// powers) all add up; within any other type only the highest bonus and the worst penalty count. Effects with no
    /// type yet are one group of their own that follows that same rule.
    /// </summary>
    public float Modifier(PropertyType property) => Total(_effects
        .SelectMany(effect => effect.Parts<PropertyModifierPart>().Where(part => part.Property == property).Select(part => (effect.BonusType, part.Value))));

    /// <summary>What the effects add to an attribute, in points, with the same rule as <see cref="Modifier(PropertyType)"/>.</summary>
    public float Modifier(AttributeType attribute) => Total(_effects
        .SelectMany(effect => effect.Parts<AttributeModifierPart>().Where(part => part.Attribute == attribute).Select(part => (effect.BonusType, part.Value))));

    /// <summary>Whether any of the effects stops the bearer from making weapon attacks.</summary>
    public bool BlocksAttacks => Restrictions.Any(part => part.CannotAttack);

    /// <summary>Whether any of the effects stops the bearer from using a power of this category.</summary>
    public bool BlocksPowers(PowerCategory category) => Restrictions.Any(part => part.BlocksPowers(category));

    /// <summary>Whether any of the effects stops the bearer from regenerating: its passive life recovery and its heal over time.</summary>
    public bool BlocksRegeneration => Restrictions.Any(part => part.CannotHealOverTime);

    /// <summary>Whether any of the effects stops heal powers from healing the bearer.</summary>
    public bool BlocksDirectHeals => Restrictions.Any(part => part.CannotBeDirectHealed);

    private IEnumerable<RestrictionPart> Restrictions => _effects.SelectMany(effect => effect.Parts<RestrictionPart>());

    private static float Total(IEnumerable<(BonusType? Type, float Value)> bonuses) => bonuses
        .GroupBy(bonus => bonus.Type)
        .Sum(group => group.Key == BonusType.Innate ? group.Sum(bonus => bonus.Value) : BestOf(group.Select(bonus => bonus.Value)));

    private static float BestOf(IEnumerable<float> values)
    {
        var all = values.ToArray();
        return all.Where(value => value > 0).DefaultIfEmpty(0).Max() + all.Where(value => value < 0).DefaultIfEmpty(0).Min();
    }

    private static bool SameEffectAndType(ActiveEffect first, ActiveEffect second) =>
        string.Equals(first.Definition.Id, second.Definition.Id, StringComparison.OrdinalIgnoreCase) && first.BonusType == second.BonusType;

    private ActiveEffect? Find(string effectId) =>
        _effects.FirstOrDefault(effect => string.Equals(effect.Definition.Id, effectId, StringComparison.OrdinalIgnoreCase));
}
