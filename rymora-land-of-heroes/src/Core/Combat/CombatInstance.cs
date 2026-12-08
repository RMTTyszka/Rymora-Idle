using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Combat;

public sealed class CombatInstance
{
    private const int RecentEventCapacity = 100;

    private readonly CombatConfig _config;
    private readonly IRandomSource _randomSource;
    private readonly IRandomSource _progressionRandomSource;
    private readonly PowerCatalog _powers;
    private readonly Queue<CombatEvent> _recentEvents = new();

    public CombatInstance(
        IEnumerable<Creature> heroes,
        IEnumerable<Creature> monsters,
        CombatConfig config,
        IRandomSource? randomSource = null,
        IRandomSource? progressionRandomSource = null,
        IRandomSource? initiativeRandomSource = null,
        PowerCatalog? powers = null,
        CarryingConfig? carrying = null)
        : this(
            heroes.Select(hero => new Combatant(hero)).ToArray(),
            monsters.Select(monster => new Combatant(monster)).ToArray(),
            config,
            randomSource,
            progressionRandomSource,
            powers,
            carrying)
    {
        if (State == CombatState.Ongoing)
        {
            InitiativeRolls = RollInitiative(initiativeRandomSource ?? new SystemRandomSource());
        }
    }

    private CombatInstance(
        IReadOnlyList<Combatant> heroes,
        IReadOnlyList<Combatant> monsters,
        CombatConfig config,
        IRandomSource? randomSource,
        IRandomSource? progressionRandomSource,
        PowerCatalog? powers,
        CarryingConfig? carrying)
    {
        _config = config;
        _config.HitRollRange.Validate();
        _config.EvadeRollRange.Validate();
        _randomSource = randomSource ?? new SystemRandomSource();
        _progressionRandomSource = progressionRandomSource ?? new SystemRandomSource();
        _powers = powers ?? PowerCatalog.Default;
        Heroes = heroes;
        Monsters = monsters;
        if (carrying is not null)
        {
            foreach (var hero in heroes)
            {
                hero.ActionSpeed = carrying.GetSpeedMultiplier(hero.Creature);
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
        CarryingConfig? carrying = null)
    {
        return new CombatInstance(heroes.ToArray(), monsters.ToArray(), config, randomSource, progressionRandomSource, powers, carrying);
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

    private IReadOnlyList<RollResult> RollInitiative(IRandomSource random)
    {
        const int minRoll = 1;
        const int maxRoll = 100;
        var ranked = Heroes.Concat(Monsters).Where(combatant => combatant.Creature.IsAlive)
            .Select(combatant =>
            {
                var agility = combatant.Creature.Attributes[AttributeType.Agility].GetValue();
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

            rolls[rank] = new(RollKind.Initiative, entry.Roll, minRoll, maxRoll, entry.Total, Actor: entry.Combatant.Creature.Name);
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

        List<TimedAction>? actions = null;
        TickSide(Heroes, Monsters, deltaTime, ref actions);
        TickSide(Monsters, Heroes, deltaTime, ref actions);
        if (actions is null)
        {
            return;
        }

        foreach (var action in actions.OrderBy(action => action.DueAt))
        {
            if (!action.Source.Creature.IsAlive)
            {
                continue;
            }

            WeaponCooldown? attackedWith = null;
            if (action.Cast is { } cast)
            {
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
            else if (action.Weapon is { } cooldown && ChooseTarget(action.Opponents) is { } target)
            {
                ResolveAttack(action.Source, target, cooldown.Weapon, isCounter: false);
                cooldown.Reset();
                attackedWith = cooldown;
            }

            if (UpdateState() != CombatState.Ongoing)
            {
                return;
            }

            attackedWith?.Tick((deltaTime - action.DueAt) * action.Source.ActionSpeed);
        }
    }

    private void TickSide(IReadOnlyList<Combatant> attackers, IReadOnlyList<Combatant> defenders, float deltaTime,
        ref List<TimedAction>? actions)
    {
        foreach (var attacker in attackers.Where(combatant => combatant.Creature.IsAlive))
        {
            if (TickPowerStrategy(attacker, attackers, defenders, deltaTime) is { } cast)
            {
                (actions ??= []).Add(cast);
            }

            foreach (var cooldown in attacker.Cooldowns)
            {
                var dueAt = cooldown.CurrentCooldown / attacker.ActionSpeed;
                cooldown.Tick(deltaTime * attacker.ActionSpeed);
                if (cooldown.IsReady)
                {
                    (actions ??= []).Add(new(dueAt, attacker, defenders, Weapon: cooldown));
                }
            }
        }
    }

    private readonly record struct TimedAction(float DueAt, Combatant Source, IReadOnlyList<Combatant> Opponents,
        WeaponCooldown? Weapon = null, CombatPowerCast? Cast = null);

    private TimedAction? TickPowerStrategy(Combatant caster, IReadOnlyList<Combatant> allies, IReadOnlyList<Combatant> enemies, float deltaTime)
    {
        if (caster.ActiveCast is { Target.Creature.IsAlive: false } cancelled)
        {
            caster.ActiveCast = null;
            Publish(new(caster, cancelled.Target, CombatEventType.PowerCastCancelled, 0, false, false, cancelled.Power, PowerId: cancelled.PowerId));
        }

        if (caster.ActiveCast is null)
        {
            foreach (var rule in caster.Creature.CombatStrategy)
            {
                var target = FindPowerTarget(caster, rule, allies, enemies);
                if (target is null)
                {
                    continue;
                }

                var definition = _powers.Get(rule.Power, rule.PowerId);
                caster.ActiveCast = new(rule.Power, target, definition.CastingTime, definition.Id, definition);
                Publish(new(caster, target, CombatEventType.PowerCastStarted, 0, false, false, rule.Power, PowerId: definition.Id));
                break;
            }
        }

        if (caster.ActiveCast is not { } cast)
        {
            return null;
        }

        var speed = caster.Creature.Properties[PropertyType.CastingSpeed].GetValue();
        var speedMultiplier = Math.Max(0.01f, 1 + speed / 100) * caster.ActionSpeed;
        var dueAt = cast.RemainingSeconds / speedMultiplier;
        var remaining = cast.RemainingSeconds - deltaTime * speedMultiplier;
        if (remaining <= 0)
        {
            return new(dueAt, caster, enemies, Cast: cast);
        }

        cast.RemainingSeconds = remaining;
        return null;
    }

    private Combatant? FindPowerTarget(Combatant caster, CombatStrategyRule rule,
        IReadOnlyList<Combatant> allies, IReadOnlyList<Combatant> enemies)
    {
        if (rule.Target == CombatRuleTarget.Self)
        {
            return CombatConditionMatcher.Matches(rule, caster.Creature) ? caster : null;
        }

        var candidates = rule.Target == CombatRuleTarget.Allies ? allies : enemies;
        return rule.Condition switch
        {
            CombatRuleCondition.HighestAggro => OrderByAggro(candidates, highestFirst: true).FirstOrDefault(),
            CombatRuleCondition.LowestAggro => OrderByAggro(candidates, highestFirst: false).FirstOrDefault(),
            _ => candidates.FirstOrDefault(candidate => candidate.Creature.IsAlive && CombatConditionMatcher.Matches(rule, candidate.Creature))
        };
    }

    private void ResolvePower(Combatant caster, CombatPowerCast cast)
    {
        var target = cast.Target;
        var recordRoll = RollObserver;
        var definition = cast.Definition ?? _powers.Get(cast.Power, cast.PowerId);
        var challengeLevel = cast.Power == CombatPower.Heal
            ? Monsters.Count == 0 ? 0 : Monsters.Average(monster => (float)monster.Creature.Level)
            : target.Creature.Level;
        var bonus = 0f;
        foreach (var term in definition.Terms)
        {
            if (term.Multiplier == 0)
            {
                continue;
            }
            var value = term.Kind switch
            {
                PowerStatKind.Attribute => UseAttribute(caster, Enum.Parse<AttributeType>(term.Stat, true), challengeLevel, recordRoll),
                PowerStatKind.Skill => UseSkill(caster, Enum.Parse<SkillType>(term.Stat, true), challengeLevel, recordRoll),
                PowerStatKind.Property => caster.Creature.Properties[Enum.Parse<PropertyType>(term.Stat, true)].GetValue(),
                _ => throw new InvalidOperationException("Invalid power contribution.")
            };
            bonus += value * term.Multiplier;
        }
        // Old saves may contain the previous flag; migrate those casts to the bounded linear formula.
        var scaling = definition.LifeScaling ?? (definition.DivideByTargetLife ? new PowerLifeScaling(50, 1) : null);
        if (scaling is not null)
        {
            var difference = (scaling.NeutralPercent - target.Creature.LifePercent) / 100;
            var multiplier = Math.Max(0, 1 + scaling.Coefficient * difference);
            bonus = (float)(bonus * multiplier);
        }
        var amount = RollPowerAmount(caster, cast, definition.Minimum, definition.Maximum, bonus);
        if (cast.Power == CombatPower.Heal)
        {
            var lifeBefore = target.Creature.Life;
            target.Creature.Heal(amount);
            var healed = target.Creature.Life - lifeBefore;
            Publish(new(caster, target, CombatEventType.Healed, 0, false, false, cast.Power, HealedAmount: healed, PowerId: cast.PowerId));
            return;
        }

        target.Creature.TakeDamage(amount);
        Publish(new(caster, target, CombatEventType.PowerHit, amount, false, false, cast.Power, PowerId: cast.PowerId));
        PublishDeathIfNeeded(caster, target, isCounter: false);
    }

    private float RollPowerAmount(Combatant caster, CombatPowerCast cast, int min, int max, float bonus)
    {
        var roll = _randomSource.NextInclusive(min, max);
        var total = Math.Max(0, roll + bonus);
        RollObserver?.Invoke(new(RollKind.PowerAmount, roll, min, max, total,
            Actor: caster.Creature.Name, Target: cast.Target.Creature.Name, Subject: cast.PowerId ?? cast.Power.ToString()));
        return total;
    }

    private Combatant? ChooseTarget(IEnumerable<Combatant> candidates) => OrderByAggro(candidates, highestFirst: true).FirstOrDefault();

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
            + _config.Targeting.ThreatWeight * (creature.Properties[PropertyType.Threat].GetValue() + traitThreat);
    }

    private float GetWeaponTraitThreat(WeaponTemplate? weapon)
    {
        if (weapon is null) return 0;
        var result = 0f;
        if ((weapon.Traits & WeaponTrait.Ranged) != 0) result += _config.Targeting.RangedThreatModifier;
        if ((weapon.Traits & WeaponTrait.Exotic) != 0) result += _config.Targeting.ExoticThreatModifier;
        return result;
    }

    private void ResolveAttack(Combatant source, Combatant target, WeaponTemplate weapon, bool isCounter)
    {
        if (!RollHit(source, target, weapon))
        {
            Publish(new CombatEvent(source, target, CombatEventType.Miss, 0, IsCritical: false, IsCounter: isCounter));
            TryCounter(source, target, isCounter);
            return;
        }

        var damage = CalculateDamage(source, target, weapon);
        var critical = RollCritical(source.Creature, target.Creature);
        if (critical)
        {
            damage *= _config.BaseCriticalMultiplier + source.Creature.Properties[PropertyType.CriticalDamage].GetValue();
        }

        target.Creature.TakeDamage(damage);
        Publish(new CombatEvent(source, target, critical ? CombatEventType.Crit : CombatEventType.Hit, damage, critical, isCounter));
        PublishDeathIfNeeded(source, target, isCounter);
    }

    private void PublishDeathIfNeeded(Combatant source, Combatant target, bool isCounter)
    {
        if (!target.Creature.IsAlive)
        {
            target.ActiveCast = null;
            Publish(new CombatEvent(source, target, CombatEventType.Kill, 0, IsCritical: false, IsCounter: isCounter));
            Publish(new CombatEvent(target, target, CombatEventType.Death, 0, IsCritical: false, IsCounter: isCounter));
        }
    }

    /// <summary>
    /// Opposed test of the attacker's weapon skill and hit attribute against the target's Agility and Tactics, both in
    /// points. Only the side that wins the test may improve the stats it used.
    /// </summary>
    private bool RollHit(Combatant source, Combatant target, WeaponTemplate weapon)
    {
        var hitSkill = GetWeaponSkill(weapon);
        var hitAttribute = GetHitAttribute(weapon);
        var hitRange = _config.HitRollRange;
        var hitValue = Roll(hitRange);
        var hitRoll = hitValue
            + source.Creature.Skills[hitSkill].Points
            + source.Creature.Attributes[hitAttribute].Points
            + source.Creature.Properties[PropertyType.Hit].GetValue()
            + weapon.Stats.HitModifier;

        var evadeRange = _config.EvadeRollRange;
        var evadeValue = Roll(evadeRange);
        var evadeRoll = evadeValue
            + target.Creature.Attributes[AttributeType.Agility].Points
            + target.Creature.Skills[SkillType.Tactics].Points
            + target.Creature.Properties[PropertyType.Evasion].GetValue()
            + (target.Creature.Equipment.Chest?.Stats.Evasion ?? 0);

        var hit = hitRoll >= evadeRoll;
        var recordRoll = RollObserver;
        recordRoll?.Invoke(new RollResult(RollKind.Hit, hitValue, hitRange.Min, hitRange.Max, hitRoll, evadeRoll, hit,
            source.Creature.Name, target.Creature.Name));
        if (hit)
        {
            TrainSkill(source, hitSkill, target.Creature.Level, recordRoll);
            TrainAttribute(source, hitAttribute, target.Creature.Level, recordRoll);
        }

        recordRoll?.Invoke(new RollResult(RollKind.Evade, evadeValue, evadeRange.Min, evadeRange.Max, evadeRoll, hitRoll, !hit,
            target.Creature.Name, source.Creature.Name));
        if (!hit)
        {
            TrainAttribute(target, AttributeType.Agility, source.Creature.Level, recordRoll);
            TrainSkill(target, SkillType.Tactics, source.Creature.Level, recordRoll);
        }

        return hit;
    }

    private float CalculateDamage(Combatant source, Combatant target, WeaponTemplate weapon)
    {
        var recordRoll = RollObserver;
        var damage = weapon.Stats.BaseDamage * weapon.Stats.DamageMultiplier
            + UseSkill(source, GetWeaponSkill(weapon), target.Creature.Level, recordRoll)
            + UseSkill(source, SkillType.Armslore, target.Creature.Level, recordRoll)
            + UseAttribute(source, GetDamageAttribute(weapon), target.Creature.Level, recordRoll)
            + source.Creature.Properties[PropertyType.AttackDamage].GetValue();

        var fortitude = UseSkill(target, SkillType.Parry, source.Creature.Level, recordRoll)
            + UseAttribute(target, AttributeType.Vitality, source.Creature.Level, recordRoll)
            + target.Creature.Properties[PropertyType.Fortitude].GetValue();
        var protection = target.Creature.Properties[PropertyType.Protection].GetValue() + (target.Creature.Equipment.Chest?.Stats.Protection ?? 0);
        var penetration = weapon.Stats.Penetration + source.Creature.Properties[PropertyType.ArmorPenetration].GetValue();
        var effectiveProtection = Math.Max(0, protection - penetration);

        return Math.Max(0, damage - fortitude - effectiveProtection);
    }

    private bool RollCritical(Creature source, Creature target)
    {
        var chance = source.Properties[PropertyType.Critical].GetValue()
            - target.Properties[PropertyType.Resiliense].GetValue();

        return chance > 0 && RollPercent(RollKind.Critical, chance, source, target);
    }

    private void TryCounter(Combatant source, Combatant target, bool isCounter)
    {
        if (isCounter || !target.Creature.IsAlive || target.Creature.Equipment.MainHand is null)
        {
            return;
        }

        var chance = target.Creature.Properties[PropertyType.Counter].GetValue()
            + target.Creature.Equipment.MainHand.Stats.CounterPotential;
        if (chance <= 0 || !RollPercent(RollKind.Counter, chance, target.Creature, source.Creature))
        {
            return;
        }

        Publish(new CombatEvent(target, source, CombatEventType.Counter, 0, IsCritical: false, IsCounter: true));
        ResolveAttack(target, source, target.Creature.Equipment.MainHand, isCounter: true);
    }

    private int Roll(RollRange range) => _randomSource.NextInclusive(range.Min, range.Max);

    private bool RollPercent(RollKind kind, float chance, Creature actor, Creature target)
    {
        var roll = _randomSource.NextInclusive(1, 100);
        var success = roll <= chance;
        RollObserver?.Invoke(new RollResult(kind, roll, 1, 100, Threshold: chance, Success: success,
            Actor: actor.Name, Target: target.Name));
        return success;
    }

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
        var value = combatant.Creature.Attributes[attribute].GetValue();
        TrainAttribute(combatant, attribute, challengeLevel, recordRoll);
        return value;
    }

    private void TrainSkill(Combatant combatant, SkillType skill, float challengeLevel, Action<RollResult>? recordRoll)
    {
        if (challengeLevel > 0 && Heroes.Contains(combatant)
            && StatProgression.TrainSkill(combatant.Creature.Skills[skill], challengeLevel, _progressionRandomSource) is { } result)
        {
            recordRoll?.Invoke(result with { Actor = combatant.Creature.Name, Subject = skill.ToString() });
        }
    }

    private void TrainAttribute(Combatant combatant, AttributeType attribute, float challengeLevel, Action<RollResult>? recordRoll)
    {
        if (challengeLevel > 0 && Heroes.Contains(combatant)
            && StatProgression.TrainAttribute(combatant.Creature, attribute, challengeLevel, _progressionRandomSource) is { } result)
        {
            recordRoll?.Invoke(result with { Actor = combatant.Creature.Name, Subject = attribute.ToString() });
        }
    }

    private static SkillType GetWeaponSkill(WeaponTemplate weapon)
    {
        return weapon.DamageCategory switch
        {
            WeaponDamageCategory.Cutting => SkillType.Swordmanship,
            WeaponDamageCategory.Piercing => SkillType.Fencing,
            WeaponDamageCategory.Ranged => SkillType.Archery,
            WeaponDamageCategory.Thrown => SkillType.Archery,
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
            WeaponDamageCategory.Ranged => AttributeType.Agility,
            WeaponDamageCategory.Thrown => AttributeType.Agility,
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
            WeaponDamageCategory.Ranged => AttributeType.Agility,
            WeaponDamageCategory.Thrown => AttributeType.Strength,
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
