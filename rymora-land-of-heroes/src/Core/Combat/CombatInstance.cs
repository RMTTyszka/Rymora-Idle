using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Combat;

public sealed partial class CombatInstance
{
    private const int RecentEventCapacity = 100;
    private const float CastTimerTolerance = 0.000001f;

    private readonly CombatConfig _config;
    private readonly IRandomSource _randomSource;
    private readonly IRandomSource _progressionRandomSource;
    private readonly PowerCatalog _powers;
    private readonly EffectCatalog _effects;
    private readonly ItemCatalog _items;
    private readonly SkillTestConfig _skillTests;
    private readonly Queue<CombatEvent> _recentEvents = new();

    public CombatInstance(
        IEnumerable<Creature> heroes,
        IEnumerable<Creature> monsters,
        CombatConfig config,
        IRandomSource? randomSource = null,
        IRandomSource? progressionRandomSource = null,
        IRandomSource? initiativeRandomSource = null,
        PowerCatalog? powers = null,
        CarryingConfig? carrying = null,
        EffectCatalog? effects = null,
        SkillTestConfig? skillTests = null,
        IEnumerable<Creature>? companions = null,
        ItemCatalog? items = null,
        IRandomSource? powerDelayRandomSource = null)
        : this(
            heroes.Select(hero => new Combatant(hero, PassivePowers.EffectsOf(hero, powers ?? PowerCatalog.Default, effects ?? EffectCatalog.Empty)))
                .Concat((companions ?? []).Select(animal => new Combatant(animal, PassivePowers.EffectsOf(animal, powers ?? PowerCatalog.Default, effects ?? EffectCatalog.Empty))
                    { IsCompanion = true })).ToArray(),
            monsters.Select(monster => new Combatant(monster, PassivePowers.EffectsOf(monster, powers ?? PowerCatalog.Default, effects ?? EffectCatalog.Empty))).ToArray(),
            config,
            randomSource,
            progressionRandomSource,
            powers,
            carrying,
            effects,
            skillTests,
            items)
    {
        ApplyLastingEffects();
        if (State == CombatState.Ongoing)
        {
            InitiativeRolls = RollInitiative(initiativeRandomSource ?? new SystemRandomSource());
            PowerDelayRolls = RollPowerDelays(powerDelayRandomSource ?? new SystemRandomSource());
        }
    }

    /// <summary>
    /// The effects a fighter carries beyond combat, such as an elixir's, act in the combat for the play time they have left.
    /// Their strength is fixed.
    /// </summary>
    private void ApplyLastingEffects()
    {
        foreach (var combatant in Heroes.Concat(Monsters))
        foreach (var lasting in combatant.Creature.LastingEffects.All)
        {
            combatant.ApplyEffect(new ActiveEffect(lasting.Definition, scaling: 1, lasting.RemainingSeconds, source: combatant));
        }
    }

    private CombatInstance(
        IReadOnlyList<Combatant> heroes,
        IReadOnlyList<Combatant> monsters,
        CombatConfig config,
        IRandomSource? randomSource,
        IRandomSource? progressionRandomSource,
        PowerCatalog? powers,
        CarryingConfig? carrying,
        EffectCatalog? effects,
        SkillTestConfig? skillTests,
        ItemCatalog? items)
    {
        _config = config;
        _config.HitRollRange.Validate();
        _randomSource = randomSource ?? new SystemRandomSource();
        _progressionRandomSource = progressionRandomSource ?? new SystemRandomSource();
        _powers = powers ?? PowerCatalog.Default;
        _effects = effects ?? EffectCatalog.Empty;
        _items = items ?? ItemCatalog.Empty;
        _skillTests = skillTests ?? SkillTestConfig.Default;
        Heroes = heroes;
        Monsters = monsters;
        if (carrying is not null)
        {
            foreach (var combatant in heroes.Concat(monsters))
            {
                combatant.UseCarrying(carrying);
            }
        }

        UpdateState();
    }

    public static CombatInstance Restore(
        IEnumerable<Combatant> heroes,
        IEnumerable<Combatant> monsters,
        CombatConfig config,
        IRandomSource? randomSource = null,
        IRandomSource? progressionRandomSource = null,
        PowerCatalog? powers = null,
        CarryingConfig? carrying = null,
        EffectCatalog? effects = null,
        SkillTestConfig? skillTests = null,
        ItemCatalog? items = null)
    {
        return new CombatInstance(heroes.ToArray(), monsters.ToArray(), config, randomSource, progressionRandomSource, powers, carrying,
            effects, skillTests, items);
    }

    public IReadOnlyList<Combatant> Heroes { get; }
    public IReadOnlyList<Combatant> Monsters { get; }
    public string? EncounterId { get; internal set; }
    public CombatState State { get; private set; }
    public IReadOnlyCollection<CombatEvent> RecentEvents => _recentEvents;
    public long EventRevision { get; private set; }
    public event Action<CombatEvent>? OnEvent;
    internal Action<RollResult>? RollObserver { get; set; }
    internal IReadOnlyList<RollResult> InitiativeRolls { get; } = [];
    public IReadOnlyList<RollResult> PowerDelayRolls { get; } = [];

    private const int StartRollMinimum = 1;
    private const int StartRollMaximum = 100;

    private IReadOnlyList<RollResult> RollInitiative(IRandomSource random)
    {
        const int minRoll = StartRollMinimum;
        const int maxRoll = StartRollMaximum;
        var ranked = Heroes.Concat(Monsters).Where(combatant => combatant.Creature.IsAlive)
            .Select(combatant =>
            {
                var agility = combatant.GetAttribute(AttributeType.Agility);
                var roll = random.NextInclusive(minRoll, maxRoll);
                return (Combatant: combatant, Agility: agility, Roll: roll, Total: roll + agility);
            })
            .OrderByDescending(entry => entry.Total)
            .ThenByDescending(entry => entry.Agility)
            .ToArray();

        var lastRank = ranked.Length - 1;
        var rolls = new RollResult[ranked.Length];
        for (var rank = 0; rank < ranked.Length; rank++)
        {
            var entry = ranked[rank];
            var progress = 0.5f * (lastRank - rank) / lastRank;
            foreach (var cooldown in entry.Combatant.Cooldowns)
            {
                cooldown.StartWithProgress(progress);
            }

            rolls[rank] = new(RollKind.Initiative, entry.Roll, minRoll, maxRoll, entry.Total, Actor: entry.Combatant.Creature.Name,
                Detail: RollDetails.Of(entry.Combatant.Creature, null, attribute: AttributeType.Agility,
                    terms: RollDetail.TermsOf(("agility", entry.Agility))));
        }

        return rolls;
    }

    /// <summary>
    /// Every living combatant tests Tactics and Agility, in points, on a die once the combat starts; the total sets how many
    /// seconds it waits before it can use any power (<see cref="PowerDelayConfig.SecondsOf"/>). The test has no difficulty to pass,
    /// so it trains nothing.
    /// </summary>
    private IReadOnlyList<RollResult> RollPowerDelays(IRandomSource random)
    {
        var rolls = new List<RollResult>();
        foreach (var combatant in Heroes.Concat(Monsters).Where(combatant => combatant.Creature.IsAlive))
        {
            var roll = random.NextInclusive(StartRollMinimum, StartRollMaximum);
            var terms = new (string Name, float Value)[]
            {
                ("skillPoints", combatant.Creature.Skills[SkillType.Tactics].Points),
                ("attributePoints", combatant.GetAttributePoints(AttributeType.Agility))
            };
            var total = roll + terms.Sum(term => term.Value);
            combatant.PowerDelayRemaining = _config.PowerDelay.SecondsOf(total);
            rolls.Add(new(RollKind.PowerDelay, roll, StartRollMinimum, StartRollMaximum, total, Actor: combatant.Creature.Name,
                Subject: $"{combatant.PowerDelayRemaining:0.0} s",
                Detail: RollDetails.Of(combatant.Creature, null, SkillType.Tactics, AttributeType.Agility, RollDetail.TermsOf(terms))));
        }

        return rolls;
    }

    public void RunTurn(float deltaTime)
    {
        if (deltaTime < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaTime), "Delta time cannot be negative.");
        }

        if (State != CombatState.Ongoing || UpdateState() != CombatState.Ongoing)
        {
            return;
        }

        foreach (var combatant in Heroes.Concat(Monsters))
        {
            combatant.Creature.PowerCooldowns.Advance(deltaTime);
            combatant.AdvancePowerDelay(deltaTime);
        }

        var bearings = SnapshotEffects();
        List<TimedAction>? actions = null;
        List<ChanneledCast>? channels = null;
        TickSide(Heroes, Monsters, deltaTime, ref actions, ref channels);
        TickSide(Monsters, Heroes, deltaTime, ref actions, ref channels);
        ScheduleEffects(bearings, deltaTime, ref actions);
        if (actions is null)
        {
            AdvanceChannels(channels, deltaTime);
        }
        else if (!ResolveActions(actions, channels, deltaTime))
        {
            return;
        }

        AdvanceEffects(bearings, deltaTime);
    }

    /// <summary>Resolves what became due during the turn, in the order it became due. Returns false once the combat is over.</summary>
    private bool ResolveActions(List<TimedAction> actions, List<ChanneledCast>? channels, float deltaTime)
    {
        var pending = new PriorityQueue<TimedAction, (float DueAt, int Sequence)>(actions.Count);
        var sequence = 0;
        void Enqueue(TimedAction action) => pending.Enqueue(action, (action.DueAt, sequence++));

        foreach (var action in actions)
        {
            Enqueue(action);
        }

        var elapsed = 0f;
        while (pending.TryDequeue(out var action, out _))
        {
            AdvanceChannels(channels, action.DueAt - elapsed);
            elapsed = action.DueAt;
            if (!action.Source.Creature.IsAlive)
            {
                continue;
            }

            WeaponCooldown? attackedWith = null;
            if (action.Cast is { } cast)
            {
                if (action.Source.ActiveCast != cast)
                {
                    continue;
                }

                // Damage before the scheduled completion may have pushed the cast back.
                if (cast.RemainingSeconds > CastTimerTolerance
                    && channels?.Find(channel => channel.Cast == cast) is { Cast: not null } channel)
                {
                    var dueAt = elapsed + cast.RemainingSeconds / channel.Speed;
                    if (dueAt > elapsed)
                    {
                        if (dueAt <= deltaTime)
                        {
                            Enqueue(action with { DueAt = dueAt });
                        }
                        continue;
                    }
                }

                action.Source.ActiveCast = null;
                if (cast.Target.Creature.IsAlive)
                {
                    ResolvePower(action.Source, cast);
                }
                else
                {
                    Publish(new(action.Source, cast.Target, CombatEventType.PowerCastCancelled, 0, false, false, cast.Power, PowerId: cast.PowerId));
                }
            }
            else if (action.Weapon is not null && (action.Source.CannotAttack || IsChanneling(action.Source)))
            {
                continue;
            }
            else if (action.Weapon is { } cooldown && ChooseAttackTargets(action.Source, action.Opponents) is { Count: > 0 } targets)
            {
                ResolveAttack(action.Source, targets, cooldown.Weapon);
                cooldown.Reset();
                attackedWith = cooldown;
            }
            else if (action.Moment is { } moment)
            {
                ResolveEffectMoment(action.Source, moment);
            }

            if (UpdateState() != CombatState.Ongoing)
            {
                return false;
            }

            attackedWith?.Tick((deltaTime - action.DueAt) * action.Source.ActionSpeed);
            if (ResumeAttacksAfterChanneling(channels, elapsed, deltaTime) is { } resumed)
            {
                foreach (var attack in resumed)
                {
                    Enqueue(attack);
                }
            }
        }

        AdvanceChannels(channels, deltaTime - elapsed);
        return true;
    }

    private void TickSide(IReadOnlyList<Combatant> attackers, IReadOnlyList<Combatant> defenders, float deltaTime,
        ref List<TimedAction>? actions, ref List<ChanneledCast>? channels)
    {
        foreach (var attacker in attackers.Where(combatant => combatant.Creature.IsAlive))
        {
            var cast = TickPowerStrategy(attacker, attackers, defenders, deltaTime, ref channels);
            if (cast is { } scheduledCast)
            {
                (actions ??= []).Add(scheduledCast);
            }

            if (!attacker.CannotAttack && !IsChanneling(attacker))
            {
                ScheduleAttacks(attacker, defenders, 0, deltaTime, ref actions);
            }
        }
    }

    private static void ScheduleAttacks(Combatant attacker, IReadOnlyList<Combatant> defenders, float start, float end,
        ref List<TimedAction>? actions)
    {
        var speed = attacker.ActionSpeed;
        foreach (var cooldown in attacker.Cooldowns)
        {
            var dueAt = start + cooldown.CurrentCooldown / speed;
            cooldown.Tick((end - start) * speed);
            if (cooldown.IsReady)
            {
                (actions ??= []).Add(new(Math.Min(dueAt, end), attacker, defenders, Weapon: cooldown));
            }
        }
    }

    private static void AdvanceChannels(List<ChanneledCast>? channels, float seconds)
    {
        if (channels is null)
        {
            return;
        }

        foreach (var channel in channels)
        {
            channel.Cast.RemainingSeconds = Math.Max(0, channel.Cast.RemainingSeconds - seconds * channel.Speed);
        }
    }

    private static List<TimedAction>? ResumeAttacksAfterChanneling(List<ChanneledCast>? channels, float start, float end)
    {
        List<TimedAction>? attacks = null;
        if (channels is null)
        {
            return attacks;
        }

        for (var index = 0; index < channels.Count;)
        {
            var channel = channels[index];
            if (channel.Caster.ActiveCast == channel.Cast)
            {
                index++;
                continue;
            }

            channels.RemoveAt(index);
            if (channel.Caster.Creature.IsAlive && !channel.Caster.CannotAttack)
            {
                ScheduleAttacks(channel.Caster, channel.Opponents, start, end, ref attacks);
            }
        }
        return attacks;
    }

    private readonly record struct ChanneledCast(Combatant Caster, CombatPowerCast Cast, IReadOnlyList<Combatant> Opponents, float Speed);

    private readonly record struct TimedAction(float DueAt, Combatant Source, IReadOnlyList<Combatant> Opponents,
        WeaponCooldown? Weapon = null, CombatPowerCast? Cast = null, EffectMoment? Moment = null);

    private bool IsChanneling(Combatant combatant) =>
        combatant.ActiveCast is { } cast && _powers.Get(cast).Channeling;

    private TimedAction? TickPowerStrategy(Combatant caster, IReadOnlyList<Combatant> allies, IReadOnlyList<Combatant> enemies,
        float deltaTime, ref List<ChanneledCast>? channels)
    {
        if (caster.ActiveCast is { Target.Creature.IsAlive: false } cancelled)
        {
            caster.ActiveCast = null;
            Publish(new(caster, cancelled.Target, CombatEventType.PowerCastCancelled, 0, false, false, cancelled.Power, PowerId: cancelled.PowerId));
        }

        if (caster.ActiveCast is null && !caster.IsPowerDelayed)
        {
            foreach (var rule in caster.Creature.CombatStrategy)
            {
                var target = FindPowerTarget(caster, rule, allies, enemies);
                if (target is null)
                {
                    continue;
                }

                var definition = _powers.Get(rule.Power, rule.PowerId);
                if (caster.CannotUse(definition.Category) || !caster.Creature.PowerCooldowns.IsReady(definition.Id)
                    || !TryPayPowerCost(caster.Creature, definition, rule.ItemId))
                {
                    continue;
                }

                caster.Creature.PowerCooldowns.Start(definition);
                caster.ActiveCast = new(rule.Power, target, definition.CastingTime, definition.CastingTime, definition.Id, rule.ItemId);
                if (!definition.IsInstant)
                {
                    Publish(new(caster, target, CombatEventType.PowerCastStarted, 0, false, false, rule.Power, PowerId: definition.Id));
                }
                break;
            }
        }

        if (caster.ActiveCast is not { } cast)
        {
            return null;
        }

        var castingSpeedBonus = _config.CastingSpeed.BonusOf(caster.GetProperty(PropertyType.CastingSpeed));
        var isMeditating = cast.Power == CombatPower.Meditate;
        var speedMultiplier = isMeditating ? 1 : Math.Max(0.01f, 1 + castingSpeedBonus) * caster.ActionSpeed;
        var channeling = _powers.Get(cast).Channeling;
        if (channeling)
        {
            (channels ??= []).Add(new(caster, cast, enemies, speedMultiplier));
        }

        var dueAt = cast.RemainingSeconds <= 0 ? 0 : cast.RemainingSeconds / speedMultiplier;
        var remaining = cast.RemainingSeconds - deltaTime * speedMultiplier;
        if (remaining <= (isMeditating || channeling ? CastTimerTolerance : 0))
        {
            return new(Math.Min(dueAt, deltaTime), caster, enemies, Cast: cast);
        }

        if (!channeling)
        {
            cast.RemainingSeconds = remaining;
        }
        return null;
    }

    private Combatant? FindPowerTarget(Combatant caster, CombatStrategyRule rule,
        IReadOnlyList<Combatant> allies, IReadOnlyList<Combatant> enemies)
    {
        if (rule.Target == CombatRuleTarget.Self)
        {
            return CombatConditionMatcher.Matches(rule, caster, _powers) ? caster : null;
        }

        var candidates = rule.Target == CombatRuleTarget.Allies ? allies : enemies;
        return rule.Condition switch
        {
            CombatRuleCondition.HighestAggro => OrderByAggro(candidates, highestFirst: true).FirstOrDefault(),
            CombatRuleCondition.LowestAggro => OrderByAggro(candidates, highestFirst: false).FirstOrDefault(),
            _ => candidates.FirstOrDefault(candidate => candidate.Creature.IsAlive && CombatConditionMatcher.Matches(rule, candidate, _powers))
        };
    }

    /// <summary>The targets of a weapon attack: the highest aggro first and, for an area attack, as many as the rank of the attacker hits.</summary>
    private List<Combatant> ChooseAttackTargets(Combatant attacker, IEnumerable<Combatant> candidates) =>
        OrderByAggro(candidates, highestFirst: true).Take(attacker.Creature.Rank.AreaTargets).ToList();

    private IOrderedEnumerable<Combatant> OrderByAggro(IEnumerable<Combatant> candidates, bool highestFirst)
    {
        var living = candidates.Where(combatant => combatant.Creature.IsAlive);
        var ordered = highestFirst ? living.OrderByDescending(GetAggro) : living.OrderBy(GetAggro);
        return ordered.ThenBy(combatant => combatant.Creature.Name, StringComparer.Ordinal);
    }

    private float GetAggro(Combatant combatant)
    {
        var creature = combatant.Creature;
        var missingLifeRatio = creature.MaxLife <= 0 ? 0 : 1 - creature.Life / creature.MaxLife;
        var traitThreat = GetWeaponTraitThreat(creature.Equipment.MainHand) + GetWeaponTraitThreat(creature.Equipment.Offhand);
        return _config.Targeting.LowLifeWeight * missingLifeRatio
            + _config.Targeting.ThreatWeight * (combatant.GetProperty(PropertyType.Threat) + traitThreat);
    }

    private float GetWeaponTraitThreat(WeaponTemplate? weapon)
    {
        if (weapon is null) return 0;
        var result = 0f;
        if ((weapon.Traits & WeaponTrait.Ranged) != 0) result += _config.Targeting.RangedThreatModifier;
        if ((weapon.Traits & WeaponTrait.Exotic) != 0) result += _config.Targeting.ExoticThreatModifier;
        return result;
    }

    private void ResolveAttack(Combatant source, Combatant target, WeaponInstance weapon, bool isCounter)
    {
        ResolveStrike(source, target, weapon, isCounter);
        ApplyDamageOnAttack(source);
    }

    /// <summary>One attack that strikes each target in turn, rolling hit and damage apart for each, and applies the damage on attack once.</summary>
    private void ResolveAttack(Combatant source, IReadOnlyList<Combatant> targets, WeaponInstance weapon)
    {
        foreach (var target in targets.Where(target => target.Creature.IsAlive))
        {
            ResolveStrike(source, target, weapon, isCounter: false);
            if (!source.Creature.IsAlive)
            {
                return;
            }
        }

        ApplyDamageOnAttack(source);
    }

    private void ResolveStrike(Combatant source, Combatant target, WeaponInstance weapon, bool isCounter)
    {
        if (!RollHit(source, target, weapon))
        {
            Publish(new CombatEvent(source, target, CombatEventType.Miss, 0, IsCritical: false, IsCounter: isCounter));
            TryCounter(source, target, isCounter);
            return;
        }

        var damage = CalculateDamage(source, target, weapon);
        var critical = RollCritical(source, target);
        if (critical)
        {
            damage *= _config.BaseCriticalMultiplier + source.GetProperty(PropertyType.CriticalDamage);
        }

        damage = FinalDamage(target, damage, weapon.DamageType);
        ApplyDamage(target, damage);
        Publish(new CombatEvent(source, target, critical ? CombatEventType.Crit : CombatEventType.Hit, damage, critical, isCounter));
        PublishDeathIfNeeded(source, target, isCounter);
        ApplyDamageReactionEffects(source, target, weapon.DamageType);
    }

    private void ApplyDamage(Combatant target, float damage)
    {
        var lifeBefore = target.Creature.Life;
        target.Creature.TakeDamage(damage);
        if (target.Creature.IsAlive && target.Creature.Life < lifeBefore
            && target.ActiveCast is { } cast && _powers.Get(cast).Channeling)
        {
            cast.RemainingSeconds += (cast.TotalSeconds - cast.RemainingSeconds) * (_config.ChannelingProgressLossPercent / 100);
        }
    }

    private void PublishDeathIfNeeded(Combatant source, Combatant target, bool isCounter)
    {
        if (!target.Creature.IsAlive)
        {
            target.ActiveCast = null;
            target.ClearEffects();
            Publish(new CombatEvent(source, target, CombatEventType.Kill, 0, IsCritical: false, IsCounter: isCounter));
            Publish(new CombatEvent(target, target, CombatEventType.Death, 0, IsCritical: false, IsCounter: isCounter));
        }
    }

    /// <summary>
    /// Opposed test of the attacker's weapon skill and hit attribute, rolled on a die, against the target's Agility and
    /// Tactics, both in points, which do not roll: the target's total is the defense base plus its points. Only the side
    /// that wins the test may improve the stats it used.
    /// </summary>
    private bool RollHit(Combatant source, Combatant target, WeaponInstance weapon)
    {
        var hitSkill = GetWeaponSkill(weapon);
        var hitAttribute = GetHitAttribute(weapon);
        var hitRange = _config.HitRollRange;
        var hitValue = Roll(hitRange);
        var hitTerms = new (string Name, float Value)[]
        {
            ("skillPoints", source.Creature.Skills[hitSkill].Points),
            ("attributePoints", source.GetAttributePoints(hitAttribute)),
            ("hitProperty", source.GetProperty(PropertyType.Hit)),
            ("weaponHitBonus", source.Creature.WeaponBonus(weapon, PropertyType.Hit)),
            ("weaponHitModifier", weapon.Stats.HitModifier),
            ("shieldHitPenalty", -source.Creature.ShieldHitPenalty)
        };
        var hitRoll = hitValue + hitTerms.Sum(term => term.Value);

        var evadeBase = _config.DefenseBase;
        var evadeTerms = new (string Name, float Value)[]
        {
            ("defenseBase", evadeBase),
            ("agilityPoints", target.GetAttributePoints(AttributeType.Agility)),
            ("tacticsPoints", target.Creature.Skills[SkillType.Tactics].Points),
            ("evasionProperty", target.GetProperty(PropertyType.Evasion)),
            ("armorEvasion", target.Creature.Equipment.Chest?.Stats.Evasion ?? 0)
        };
        var evadeRoll = evadeTerms.Sum(term => term.Value);

        var hit = hitRoll >= evadeRoll;
        var recordRoll = RollObserver;
        recordRoll?.Invoke(new RollResult(RollKind.Hit, hitValue, hitRange.Min, hitRange.Max, hitRoll, evadeRoll, hit,
            source.Creature.Name, target.Creature.Name,
            Detail: RollDetails.Of(source.Creature, target.Creature.Level, hitSkill, hitAttribute, Opposed(hitTerms, evadeTerms))));
        if (hit)
        {
            TrainSkill(source, hitSkill, target.Creature.Level, recordRoll);
            TrainAttribute(source, hitAttribute, target.Creature.Level, recordRoll);
        }

        recordRoll?.Invoke(new RollResult(RollKind.Evade, evadeBase, evadeBase, evadeBase, evadeRoll, hitRoll, !hit,
            target.Creature.Name, source.Creature.Name,
            Detail: RollDetails.Of(target.Creature, source.Creature.Level, SkillType.Tactics, AttributeType.Agility, Opposed(evadeTerms, hitTerms))));
        if (!hit)
        {
            TrainAttribute(target, AttributeType.Agility, source.Creature.Level, recordRoll);
            TrainSkill(target, SkillType.Tactics, source.Creature.Level, recordRoll);
        }

        return hit;
    }

    private float CalculateDamage(Combatant source, Combatant target, WeaponInstance weapon)
    {
        var recordRoll = RollObserver;
        var damage = weapon.Stats.BaseDamage * weapon.Stats.DamageMultiplier
            + UseSkill(source, GetWeaponSkill(weapon), target.Creature.Level, recordRoll)
            + UseSkill(source, SkillType.Armslore, target.Creature.Level, recordRoll)
            + UseAttribute(source, GetDamageAttribute(weapon), target.Creature.Level, recordRoll)
            + source.GetProperty(PropertyType.AttackDamage)
            + source.Creature.WeaponBonus(weapon, PropertyType.AttackDamage);

        var fortitude = UseSkill(target, SkillType.Parry, source.Creature.Level, recordRoll)
            + target.Creature.OffhandSkillLevels(SkillType.Parry)
            + UseAttribute(target, AttributeType.Vitality, source.Creature.Level, recordRoll)
            + target.GetProperty(PropertyType.Fortitude);
        var protection = target.GetProperty(PropertyType.Protection) + (target.Creature.Equipment.Chest?.Protection ?? 0);
        var penetration = weapon.Penetration + source.GetProperty(PropertyType.ArmorPenetration);
        var effectiveProtection = Math.Max(0, protection - penetration);

        return ApplyProtection(Math.Max(0, damage - fortitude), effectiveProtection);
    }

    /// <summary>Protection reduces damage in proportion: D * D / (D + P), so it never brings positive damage to zero (Ramiro, 2026-12-15).</summary>
    public static float ApplyProtection(float damageAfterFortitude, float effectiveProtection) =>
        damageAfterFortitude <= 0 ? 0 : damageAfterFortitude * damageAfterFortitude / (damageAfterFortitude + effectiveProtection);

    private bool RollCritical(Combatant source, Combatant target)
    {
        var critical = source.GetProperty(PropertyType.Critical);
        var resilience = target.GetProperty(PropertyType.Resiliense);
        var chance = critical - resilience;

        return chance > 0 && RollPercent(RollKind.Critical, chance, source.Creature, target.Creature,
            Opposed([("criticalProperty", critical)], [("resilienceProperty", resilience)]));
    }

    private void TryCounter(Combatant source, Combatant target, bool isCounter)
    {
        if (isCounter || !target.Creature.IsAlive || target.CannotAttack || IsChanneling(target)
            || target.Creature.Equipment.MainHand is null)
        {
            return;
        }

        var counterProperty = target.GetProperty(PropertyType.Counter);
        var counterPotential = target.Creature.Equipment.MainHand.Stats.CounterPotential;
        var chance = counterProperty + counterPotential;
        if (chance <= 0 || !RollPercent(RollKind.Counter, chance, target.Creature, source.Creature,
                RollDetail.TermsOf(("counterProperty", counterProperty), ("weaponCounterPotential", counterPotential))))
        {
            return;
        }

        Publish(new CombatEvent(target, source, CombatEventType.Counter, 0, IsCritical: false, IsCounter: true));
        ResolveAttack(target, source, target.Creature.Equipment.MainHand, isCounter: true);
    }

    private int Roll(RollRange range) => _randomSource.NextInclusive(range.Min, range.Max);

    private bool RollPercent(RollKind kind, float chance, Creature actor, Creature target, IReadOnlyDictionary<string, float> terms)
    {
        var roll = _randomSource.NextInclusive(1, 100);
        var success = roll <= chance;
        RollObserver?.Invoke(new RollResult(kind, roll, 1, 100, Threshold: chance, Success: success,
            Actor: actor.Name, Target: target.Name, Detail: RollDetails.Of(actor, target.Level, terms: terms)));
        return success;
    }

    /// <summary>The terms of a roll against another side: its own, then the opponent's under the opponent prefix.</summary>
    private static IReadOnlyDictionary<string, float> Opposed(
        IEnumerable<(string Name, float Value)> own, IEnumerable<(string Name, float Value)> opponent) =>
        RollDetail.TermsOf([.. own, .. opponent.Select(term => (RollDetail.OpponentPrefix + term.Name, term.Value))]);

    /// <summary>Returns the value of the skill a combatant is using, then gives a hero's skill a chance to improve.</summary>
    private float UseSkill(Combatant combatant, SkillType skill, float challengeLevel, Action<RollResult>? recordRoll)
    {
        var value = combatant.Creature.Skills[skill].GetValue();
        TrainSkill(combatant, skill, challengeLevel, recordRoll);
        return value;
    }

    /// <summary>Returns the value of the attribute a combatant is using, then gives a hero's attribute a chance to improve.</summary>
    private float UseAttribute(Combatant combatant, AttributeType attribute, float challengeLevel, Action<RollResult>? recordRoll)
    {
        var value = combatant.GetAttribute(attribute);
        TrainAttribute(combatant, attribute, challengeLevel, recordRoll);
        return value;
    }

    private void TrainSkill(Combatant combatant, SkillType skill, float challengeLevel, Action<RollResult>? recordRoll)
    {
        if (challengeLevel > 0 && Heroes.Contains(combatant)
            && StatProgression.TrainSkill(combatant.Creature.Skills[skill], challengeLevel, _progressionRandomSource, _skillTests.StatGain) is { } result)
        {
            recordRoll?.Invoke(result.MadeBy(combatant.Creature, skill.ToString()));
            if (result.Success == true)
            {
                Publish(new(combatant, combatant, CombatEventType.SkillIncreased, 0, false, false,
                    StatName: skill.ToString(), StatValue: combatant.Creature.Skills[skill].Points));
            }
        }
    }

    private void TrainAttribute(Combatant combatant, AttributeType attribute, float challengeLevel, Action<RollResult>? recordRoll)
    {
        if (challengeLevel > 0 && Heroes.Contains(combatant)
            && StatProgression.TrainAttribute(combatant.Creature, attribute, challengeLevel, _progressionRandomSource, _skillTests.StatGain) is { } result)
        {
            recordRoll?.Invoke(result.MadeBy(combatant.Creature, attribute.ToString()));
            if (result.Success == true)
            {
                Publish(new(combatant, combatant, CombatEventType.AttributeIncreased, 0, false, false,
                    StatName: attribute.ToString(), StatValue: combatant.Creature.Attributes[attribute].Points));
            }
        }
    }

    private static SkillType GetWeaponSkill(WeaponTemplate weapon)
    {
        return weapon.DamageCategory switch
        {
            WeaponDamageCategory.Cutting => SkillType.Swordmanship,
            WeaponDamageCategory.Piercing => SkillType.Fencing,
            WeaponDamageCategory.Catalyst => SkillType.Magery,
            WeaponDamageCategory.None => SkillType.Wrestling,
            WeaponDamageCategory.Smashing => SkillType.Heavyweaponship,
            _ => throw new ArgumentOutOfRangeException(nameof(weapon), "Unknown weapon damage category.")
        };
    }

    private static AttributeType GetHitAttribute(WeaponTemplate weapon)
    {
        return weapon.DamageCategory switch
        {
            WeaponDamageCategory.Cutting => AttributeType.Strength,
            WeaponDamageCategory.Piercing => AttributeType.Agility,
            WeaponDamageCategory.Catalyst => AttributeType.Intuition,
            WeaponDamageCategory.None => AttributeType.Vitality,
            WeaponDamageCategory.Smashing => AttributeType.Vitality,
            _ => throw new ArgumentOutOfRangeException(nameof(weapon), "Unknown weapon damage category.")
        };
    }

    private static AttributeType GetDamageAttribute(WeaponTemplate weapon)
    {
        return weapon.DamageCategory switch
        {
            WeaponDamageCategory.Cutting => AttributeType.Strength,
            WeaponDamageCategory.Piercing => AttributeType.Agility,
            WeaponDamageCategory.Catalyst => AttributeType.Wisdom,
            WeaponDamageCategory.None => AttributeType.Vitality,
            WeaponDamageCategory.Smashing => AttributeType.Strength,
            _ => throw new ArgumentOutOfRangeException(nameof(weapon), "Unknown weapon damage category.")
        };
    }

    private CombatState UpdateState()
    {
        var heroesAlive = Heroes.Any(combatant => combatant.Creature.IsAlive);
        var monstersAlive = Monsters.Any(combatant => combatant.Creature.IsAlive);

        State = (heroesAlive, monstersAlive) switch
        {
            (true, true) => CombatState.Ongoing,
            (true, false) => CombatState.HeroesVictory,
            (false, true) => CombatState.MonstersVictory,
            _ => CombatState.MonstersVictory
        };

        if (State != CombatState.Ongoing)
        {
            ClearEffects();
        }

        return State;
    }

    private void Publish(CombatEvent combatEvent)
    {
        if (_recentEvents.Count == RecentEventCapacity)
        {
            _recentEvents.Dequeue();
        }

        _recentEvents.Enqueue(combatEvent);
        EventRevision++;
        OnEvent?.Invoke(combatEvent);
    }
}
