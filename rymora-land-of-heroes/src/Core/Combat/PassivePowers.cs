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
    /// Every creature (hero, animal or monster) has the passive powers it keeps active: they come active when learned
    /// (<see cref="CombatKnowledge.LearnPower(string, PowerCatalog)"/>) and the player can turn a hero's or an animal's off.
    /// </summary>
    public static IEnumerable<EffectDefinition> EffectsOf(Creature creature, PowerCatalog powers, EffectCatalog effects)
    {
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(powers);
        ArgumentNullException.ThrowIfNull(effects);
        return creature.Knowledge.ActivePassiveIds
            .Select(powers.Find)
            .Where(power => power is { IsPassive: true })
            .Select(power => effects.Get(power!.Effects[0].EffectId))
            .ToArray();
    }
}
