using RymoraLandOfHeroes.Core.Effects;

namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>What the active effects do while the combat runs: damage and healing over time, damage on attack and expiry.</summary>
public sealed partial class CombatInstance
{
    private readonly record struct EffectBearing(Combatant Bearer, ActiveEffect Effect);

    /// <summary>A moment of an effect during a turn: one tick of its damage or healing over time, or its expiry when no tick is given.</summary>
    private readonly record struct EffectMoment(ActiveEffect Effect, OverTimePart? Tick);

    private EffectBearing[] SnapshotEffects() => Heroes.Concat(Monsters)
        .Where(combatant => combatant.Creature.IsAlive)
        .SelectMany(combatant => combatant.ActiveEffects.Select(effect => new EffectBearing(combatant, effect)))
        .ToArray();

    /// <summary>Schedules the ticks and the expiry the effects reach within the turn, so they are ordered with the attacks.</summary>
    private static void ScheduleEffects(IEnumerable<EffectBearing> bearings, float deltaTime, ref List<TimedAction>? actions)
    {
        foreach (var (bearer, effect) in bearings)
        {
            var horizon = Math.Min(deltaTime, effect.RemainingSeconds);
            foreach (var tick in effect.Parts<OverTimePart>())
            foreach (var dueAt in TickTimes(tick, effect.ElapsedSeconds, horizon))
            {
                (actions ??= []).Add(new(dueAt, bearer, [], Moment: new(effect, tick)));
            }

            if (effect.RemainingSeconds <= deltaTime)
            {
                (actions ??= []).Add(new(effect.RemainingSeconds, bearer, [], Moment: new(effect, null)));
            }
        }
    }

    /// <summary>When the ticks of a damage or healing over time fall within the next <paramref name="horizon"/> seconds.</summary>
    private static IEnumerable<float> TickTimes(OverTimePart part, float elapsed, float horizon)
    {
        for (var tick = MathF.Floor(elapsed / part.IntervalSeconds) + 1; ; tick++)
        {
            var dueAt = tick * part.IntervalSeconds - elapsed;
            if (dueAt > horizon)
            {
                yield break;
            }

            yield return dueAt;
        }
    }

    /// <summary>Counts the turn down on the effects that were there when it started; effects applied during it start counting at the next.</summary>
    private static void AdvanceEffects(IEnumerable<EffectBearing> bearings, float deltaTime)
    {
        foreach (var bearing in bearings.Where(bearing => bearing.Bearer.IsAffectedBy(bearing.Effect)))
        {
            bearing.Effect.Advance(deltaTime);
        }
    }

    private void ResolveEffectMoment(Combatant bearer, EffectMoment moment)
    {
        if (!bearer.IsAffectedBy(moment.Effect))
        {
            return;
        }

        if (moment.Tick is { } tick)
        {
            ResolveTick(moment.Effect, bearer, tick);
            return;
        }

        bearer.RemoveEffect(moment.Effect);
        Publish(new(bearer, bearer, CombatEventType.EffectExpired, 0, false, false,
            EffectName: moment.Effect.Name));
    }

    private void ResolveTick(ActiveEffect effect, Combatant bearer, OverTimePart tick)
    {
        var amount = tick.AmountFor(bearer.Creature.MaxLife);
        if (tick is DamageOverTimePart damage)
        {
            DamageFromEffect(effect, bearer, amount, damage.DamageType);
        }
        else if (!bearer.CannotRegenerate)
        {
            HealFromEffect(effect, bearer, amount);
        }
    }

    /// <summary>A weapon attack costs the attacker the damage of its poison-like effects, hit or miss.</summary>
    private void ApplyDamageOnAttack(Combatant attacker)
    {
        foreach (var effect in attacker.ActiveEffects.ToArray())
        {
            foreach (var part in effect.Parts<DamageOnAttackPart>())
            {
                if (attacker.Creature.IsAlive)
                {
                    DamageFromEffect(effect, attacker, part.Damage, part.DamageType);
                }
            }
        }
    }

    /// <summary>
    /// Effect damage ignores protection and fortitude but not the weaknesses and resistances of its type, and a kill by it
    /// counts for whoever applied the effect.
    /// </summary>
    private void DamageFromEffect(ActiveEffect effect, Combatant bearer, float damage, DamageType type)
    {
        damage = AfterDamageReactions(bearer, damage, type);
        ApplyDamage(bearer, damage);
        Publish(new(effect.Source, bearer, CombatEventType.EffectDamage, damage, false, false,
            EffectName: effect.Name));
        PublishDeathIfNeeded(effect.Source, bearer, isCounter: false);
        ApplyDamageReactionEffects(effect.Source, bearer, type, damage);
    }

    /// <summary>Healing over time never goes past the maximum life; a tick on a full life says nothing.</summary>
    private void HealFromEffect(ActiveEffect effect, Combatant bearer, float amount)
    {
        var lifeBefore = bearer.Creature.Life;
        bearer.Creature.Heal(amount);
        var healed = bearer.Creature.Life - lifeBefore;
        if (healed > 0)
        {
            Publish(new(effect.Source, bearer, CombatEventType.EffectHealed, 0, false, false, HealedAmount: healed,
                EffectName: effect.Name));
        }
    }

    private void ClearEffects()
    {
        foreach (var combatant in Heroes.Concat(Monsters))
        {
            combatant.ClearEffects();
        }
    }
}
