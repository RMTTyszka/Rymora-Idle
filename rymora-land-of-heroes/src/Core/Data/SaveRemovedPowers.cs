using RymoraLandOfHeroes.Core.Combat;

namespace RymoraLandOfHeroes.Core.Data;

/// <summary>
/// A power can be removed from the content after a save was written. The save forgets it: creatures stop knowing it,
/// their strategy rules that used it are dropped, and a cast of it that is still being prepared is cancelled.
/// </summary>
internal static class SaveRemovedPowers
{
    public static SaveData Forget(SaveData save, PowerCatalog powers) => save with
    {
        Parties = save.Parties.Select(party => party with
        {
            Members = party.Members.Select(creature => Forget(creature, powers)).ToArray()
        }).ToArray(),
        ActiveCombats = save.ActiveCombats.Select(combat => combat with
        {
            Heroes = combat.Heroes.Select(hero => hero with { ActiveCast = Forget(hero.ActiveCast, powers) }).ToArray(),
            Monsters = combat.Monsters.Select(monster => monster with
            {
                Creature = Forget(monster.Creature, powers),
                ActiveCast = Forget(monster.ActiveCast, powers)
            }).ToArray()
        }).ToArray()
    };

    private static CreatureSaveData Forget(CreatureSaveData creature, PowerCatalog powers) => creature with
    {
        Knowledge = creature.Knowledge is { } knowledge
            ? knowledge with { PowerIds = knowledge.PowerIds?.Where(powers.Contains).ToArray() }
            : null,
        CombatStrategy = creature.CombatStrategy?.Where(rule => powers.TryGet(rule.Power, rule.PowerId, out _)).ToArray()
    };

    private static CombatPowerCastSaveData? Forget(CombatPowerCastSaveData? cast, PowerCatalog powers) =>
        cast is null || powers.TryGet(cast.Power, cast.PowerId, out _) ? cast : null;
}
