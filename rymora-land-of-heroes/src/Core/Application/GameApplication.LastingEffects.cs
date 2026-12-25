using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>
/// The effects a creature carries beyond combat act in play time outside combat exactly as they act in a fight (Ramiro,
/// 2026-12-24): bonuses count, damage and healing over time tick with the same interval and amount, and restrictions stop
/// what they take away. They act on every fighter of a party, heroes and animals alike. In combat the fighters carry them as
/// active effects, so only the combat makes them act there.
/// </summary>
public sealed partial class GameApplication
{
    /// <summary>
    /// Makes the effects every fighter carries act outside combat, then counts play time down from them everywhere. An animal
    /// they kill is gone for good, as one that falls in combat.
    /// </summary>
    private void AdvanceLastingEffects(float deltaTime)
    {
        foreach (var party in Parties.All)
        {
            foreach (var fighter in party.Fighters.ToArray())
            {
                var ticks = party.IsInCombat || !fighter.IsAlive ? [] : fighter.LastingEffects.TicksWithin(deltaTime);
                fighter.LastingEffects.Advance(deltaTime);
                foreach (var tick in ticks)
                {
                    ResolveLastingTick(party, fighter, tick);
                }

                FollowLastingVitality(fighter, party);
            }

            if (!party.IsInCombat)
            {
                RemoveFallenAnimals(party);
            }
        }
    }

    /// <summary>
    /// One tick of damage or healing over time. Effect damage ignores protection and fortitude but not the weaknesses and
    /// resistances of its type, and applies the effects the hero answers that type with; healing is healing over time.
    /// </summary>
    private void ResolveLastingTick(GameParty party, Creature fighter, LastingEffectTick tick)
    {
        if (!fighter.IsAlive)
        {
            return;
        }

        var amount = tick.Part.AmountFor(fighter.MaxLife);
        if (tick.Part is DamageOverTimePart damage)
        {
            TakeEffectDamage(party, fighter, tick.Effect, fighter.Traits.DamageReactions.FinalDamage(amount, damage.DamageType), damage.DamageType);
        }
        else
        {
            fighter.HealOverTime(amount);
        }
    }

    private void TakeEffectDamage(GameParty party, Creature fighter, LastingEffect effect, float damage, DamageType type)
    {
        fighter.TakeDamage(damage);
        if (!fighter.IsAlive)
        {
            if (party.Members.Contains(fighter))
            {
                RecordActivity(party, ActivityEventKind.HeroKilledByEffect, subject: effect.Definition.Name, actor: fighter);
            }

            return;
        }

        foreach (var reaction in fighter.Traits.DamageReactions.EffectsAppliedBy(type))
        {
            fighter.LastingEffects.Add(reaction, reaction.MinimumDuration);
        }
    }

    /// <summary>
    /// Outside combat the maximum life follows the Vitality of the effects the fighter carries beyond combat. In combat it
    /// follows all its active effects, these included.
    /// </summary>
    private static void FollowLastingVitality(Creature fighter, GameParty party)
    {
        if (!party.IsInCombat)
        {
            fighter.SetMaxLifeBonus(fighter.LastingEffects.Modifier(AttributeType.Vitality));
        }
    }
}
