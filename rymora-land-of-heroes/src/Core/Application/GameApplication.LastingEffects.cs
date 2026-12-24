using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>
/// The effects heroes carry beyond combat act in play time outside combat exactly as they act in a fight (Ramiro,
/// 2026-12-24): bonuses count, damage and healing over time tick with the same interval and amount, and restrictions stop
/// what they take away. In combat the fighters carry them as active effects, so only the combat makes them act there.
/// </summary>
public sealed partial class GameApplication
{
    /// <summary>Makes the effects every hero carries act outside combat, then counts play time down from them everywhere.</summary>
    private void AdvanceLastingEffects(float deltaTime)
    {
        foreach (var party in Parties.All)
        foreach (var hero in party.Members)
        {
            var ticks = party.IsInCombat || !hero.IsAlive ? [] : hero.LastingEffects.TicksWithin(deltaTime);
            hero.LastingEffects.Advance(deltaTime);
            foreach (var tick in ticks)
            {
                ResolveLastingTick(party, hero, tick);
            }

            FollowLastingVitality(hero, party);
        }
    }

    /// <summary>
    /// One tick of damage or healing over time. Effect damage ignores protection and fortitude but not the weaknesses and
    /// resistances of its type, and applies the effects the hero answers that type with; healing stops while an effect
    /// takes healing over time away and never goes past the maximum life.
    /// </summary>
    private void ResolveLastingTick(GameParty party, Creature hero, LastingEffectTick tick)
    {
        if (!hero.IsAlive)
        {
            return;
        }

        var amount = tick.Part.AmountFor(hero.MaxLife);
        if (tick.Part is DamageOverTimePart damage)
        {
            TakeEffectDamage(party, hero, tick.Effect, hero.Traits.DamageReactions.FinalDamage(amount, damage.DamageType), damage.DamageType);
        }
        else if (!hero.LastingEffects.BlocksHealOverTime)
        {
            hero.Heal(amount);
        }
    }

    private void TakeEffectDamage(GameParty party, Creature hero, LastingEffect effect, float damage, DamageType type)
    {
        hero.TakeDamage(damage);
        if (!hero.IsAlive)
        {
            RecordActivity(party, ActivityEventKind.HeroKilledByEffect, subject: effect.Definition.Name, actor: hero);
            return;
        }

        foreach (var reaction in hero.Traits.DamageReactions.EffectsAppliedBy(type))
        {
            hero.LastingEffects.Add(reaction, reaction.MinimumDuration);
        }
    }

    /// <summary>
    /// Outside combat the maximum life follows the Vitality of the effects the hero carries beyond combat. In combat the
    /// fighter follows all its active effects, these included.
    /// </summary>
    private static void FollowLastingVitality(Creature hero, GameParty party)
    {
        if (!party.IsInCombat)
        {
            hero.SetMaxLifeBonus(hero.LastingEffects.Modifier(AttributeType.Vitality));
        }
    }
}
