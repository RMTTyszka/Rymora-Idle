using RymoraLandOfHeroes.Core.Combat;

namespace RymoraLandOfHeroes.Core.Data;

/// <summary>
/// Clears removed powers and legacy knowledge of powers that must now be learned.
/// </summary>
internal static class SaveRemovedPowers
{
    internal const string LegacyMeditationSkill = "Meditation";

    public static SaveData Forget(SaveData save, PowerCatalog powers) => save with
    {
        Parties = save.Parties.Select(party => party with
        {
            Members = party.Members.Select(hero => Forget(hero, powers, HadGrantedMeditate(hero)) with
            {
                Companion = hero.Companion is { } animal ? animal with { Creature = Forget(animal.Creature, powers) } : null,
                Mount = hero.Mount is { } mount ? Forget(mount, powers) : null
            }).ToArray()
        }).ToArray(),
        ActiveCombats = save.ActiveCombats.Select(combat =>
            Forget(combat, save.Parties.FirstOrDefault(party => party.PartyId == combat.PartyId), powers)).ToArray()
    };

    private static CombatSaveData Forget(CombatSaveData combat, PartySaveData? party, PowerCatalog powers) => combat with
    {
        Heroes = combat.Heroes.Select(hero => hero with
        {
            ActiveCast = Forget(hero.ActiveCast, powers, HadGrantedMeditate(party?.Members.ElementAtOrDefault(hero.MemberIndex)))
        }).ToArray(),
        Monsters = combat.Monsters.Select(monster => monster with
        {
            Creature = Forget(monster.Creature, powers),
            ActiveCast = Forget(monster.ActiveCast, powers)
        }).ToArray()
    };

    // The original automatic grant always came with a separate Meditation skill in the same save.
    private static bool HadGrantedMeditate(CreatureSaveData? hero) =>
        hero?.Skills.Keys.Contains(LegacyMeditationSkill, StringComparer.OrdinalIgnoreCase) == true;

    private static CreatureSaveData Forget(CreatureSaveData creature, PowerCatalog powers, bool hadGrantedMeditate = false) => creature with
    {
        Knowledge = creature.Knowledge is { } knowledge
            ? knowledge with
            {
                PowerIds = knowledge.PowerIds?.Where(id => powers.Find(id) is { } power
                    && (!hadGrantedMeditate || power.Behavior != CombatPower.Meditate)).ToArray(),
                ActivePassiveIds = knowledge.ActivePassiveIds?.Where(id => powers.Find(id)?.IsPassive == true).ToArray(),
                Values = knowledge.Values?.Where(powers.SupportsValue).ToArray()
            }
            : null,
        CombatStrategy = creature.CombatStrategy?.Where(rule =>
            (!hadGrantedMeditate || rule.Power != CombatPower.Meditate) && powers.SupportsValue(rule.Value)
            && powers.TryGet(rule.Power, rule.PowerId, out _)).ToArray()
    };

    private static CombatPowerCastSaveData? Forget(CombatPowerCastSaveData? cast, PowerCatalog powers, bool hadGrantedMeditate = false) =>
        cast is not null && (!hadGrantedMeditate || cast.Power != CombatPower.Meditate)
            && powers.TryGet(cast.Power, cast.PowerId, out _) ? cast : null;
}
