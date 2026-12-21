using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>
/// Finds the effects a creature carries through a combat because of its active passive powers. The effects are read from
/// the catalogs every time, so a change in a power or its effect applies to every creature at once.
/// </summary>
public static class PassivePowers
{
    /// <summary>
    /// A hero has the passive powers it turned on. A monster cannot choose, so every passive power it knows is active
    /// (the loader refuses a monster with two in the same category).
    /// </summary>
    public static IEnumerable<EffectDefinition> EffectsOf(Creature creature, bool isMonster, PowerCatalog powers, EffectCatalog effects)
    {
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(powers);
        ArgumentNullException.ThrowIfNull(effects);
        var powerIds = isMonster ? creature.Knowledge.PowerIds : creature.Knowledge.ActivePassiveIds;
        return powerIds
            .Select(powers.Find)
            .Where(power => power is { IsPassive: true })
            .Select(power => effects.Get(power!.Effects[0].EffectId))
            .ToArray();
    }
}
