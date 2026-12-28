using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>
/// Resolving a power: the heal or damage it rolls, and the tests that decide whether its damage and effects land.
/// </summary>
public sealed partial class CombatInstance
{
    /// <summary>How a test turned out and by how much the winner won, which sets how long an effect lasts.</summary>
    private readonly record struct PowerTestResult(bool Landed, float Margin);

    /// <summary>
    /// The caster pays when the cast begins: Spirit Points, the material cost and, for Use item, one unit of the item the rule
    /// names, which it must carry.
    /// </summary>
    private bool TryPayPowerCost(Creature caster, PowerDefinition power, string? itemId)
    {
        var item = power.Behavior == CombatPower.UseItem ? UsableStack(caster, itemId) : null;
        if (power.SpiritPointCost > caster.SpiritPoints || (power.Behavior == CombatPower.UseItem && item is null)
            || (power.MaterialCost is { } cost && !caster.Inventory.TryConsumeMaterial(cost.Kind, cost.Quantity)))
        {
            return false;
        }

        if (item is not null)
        {
            caster.Inventory.RemoveItem(item.Id, item.Level, 1);
        }

        return caster.TrySpendSpiritPoints(power.SpiritPointCost);
    }

    private void ResolvePower(Combatant caster, CombatPowerCast cast)
    {
        var definition = _powers.Get(cast);
        var effects = definition.Effects.Select(effect => _effects.Get(effect.EffectId)).ToArray();

        if (cast.Power == CombatPower.Heal)
        {
            Heal(caster, cast, definition);
        }
        else if (cast.Power == CombatPower.UseItem)
        {
            UseItem(caster, cast);
        }
        else if (cast.Power == CombatPower.Meditate)
        {
            var amount = definition.Minimum == definition.Maximum && definition.Terms.Count == 0
                ? Math.Max(0, definition.Minimum + int.CreateSaturating(caster.GetProperty(PropertyType.SpecialPower)))
                : int.CreateSaturating(RollPowerAmount(caster, cast, definition, AverageEnemyLevel(caster)));
            var recovered = caster.Creature.RecoverSpiritPoints(amount);
            if (recovered > 0)
            {
                Publish(new(caster, cast.Target, CombatEventType.SpiritPointsRecovered, 0, false, false, cast.Power,
                    PowerId: cast.PowerId, RecoveredSpiritPoints: recovered));
            }
        }

        if (cast.Power.DealsDamage() || effects.Length > 0)
        {
            ResolveTestedPart(caster, cast, definition, effects);
        }
    }

    private void Heal(Combatant caster, CombatPowerCast cast, PowerDefinition definition)
    {
        var target = cast.Target;
        var healed = target.Restrictions.BlocksDirectHeals
            ? 0
            : target.HealDirectly(RollPowerAmount(caster, cast, definition, AverageEnemyLevel(caster)));
        Publish(new(caster, target, CombatEventType.Healed, 0, false, false, cast.Power, HealedAmount: healed, PowerId: cast.PowerId));
    }

    /// <summary>
    /// The damage and the effects of a power land only when its test is passed: the opposed test against the target's resistance
    /// when the power has one, otherwise the test against the difficulty of the enemies' level.
    /// </summary>
    private void ResolveTestedPart(Combatant caster, CombatPowerCast cast, PowerDefinition definition, EffectDefinition[] effects)
    {
        var target = cast.Target;
        var test = definition.Resistance is null
            ? RollDifficultyTest(caster, cast, definition)
            : RollOpposedTest(caster, target, definition);
        if (!test.Landed)
        {
            PublishFailedTest(caster, cast, definition, effects);
            return;
        }

        if (cast.Power.DealsDamage())
        {
            var amount = FinalDamage(target, RollPowerAmount(caster, cast, definition, target.Creature.Level), definition.DamageType);
            ApplyDamage(target, amount);
            Publish(new(caster, target, CombatEventType.PowerHit, amount, false, false, cast.Power, PowerId: cast.PowerId));
            PublishDeathIfNeeded(caster, target, isCounter: false);
            ApplyDamageReactionEffects(caster, target, definition.DamageType);
        }

        if (target.Creature.IsAlive)
        {
            ApplyEffects(caster, target, definition, effects, test.Margin);
        }
    }

    /// <summary>A resisted power says so; a power that failed its difficulty says that its effects failed.</summary>
    private void PublishFailedTest(Combatant caster, CombatPowerCast cast, PowerDefinition definition, EffectDefinition[] effects)
    {
        var resisted = definition.Resistance is not null;
        if (cast.Power.DealsDamage())
        {
            Publish(new(caster, cast.Target, CombatEventType.PowerResisted, 0, false, false, cast.Power, PowerId: cast.PowerId));
        }

        foreach (var effect in effects)
        {
            PublishEffect(resisted ? CombatEventType.EffectResisted : CombatEventType.EffectFailed, caster, cast.Target, effect);
        }
    }

    /// <summary>
    /// The test of a power without resistance: the caster's die plus test skill and attribute against the difficulty of the
    /// enemies' average level, like a skill test. Only a pass lets the caster improve the stats it used.
    /// </summary>
    private PowerTestResult RollDifficultyTest(Combatant caster, CombatPowerCast cast, PowerDefinition definition)
    {
        var skill = definition.TestSkill!.Value;
        var attribute = definition.TestAttribute!.Value;
        var enemyLevel = AverageEnemyLevel(caster);
        var difficulty = _skillTests.GetDifficulty(enemyLevel);
        var roll = RollTestDie();
        var skillPoints = caster.Creature.Skills[skill].Points;
        var attributePoints = caster.GetAttributePoints(attribute);
        var total = roll + skillPoints + attributePoints;
        var passed = total > difficulty;
        RollObserver?.Invoke(new(RollKind.EffectTest, roll, SkillTester.RollMinimum, SkillTester.RollMaximum, total, difficulty, passed,
            caster.Creature.Name, cast.Target.Creature.Name, cast.PowerId ?? cast.Power.ToString(),
            RollDetails.Of(caster.Creature, enemyLevel, skill, attribute,
                RollDetail.TermsOf(("skillPoints", skillPoints), ("attributePoints", attributePoints)))));
        if (passed)
        {
            TrainSkill(caster, skill, enemyLevel, RollObserver);
            TrainAttribute(caster, attribute, enemyLevel, RollObserver);
        }

        return new(passed, total - difficulty);
    }

    /// <summary>
    /// Opposed test of the caster's die plus test skill and attribute plus special hit against the target's resistance skill
    /// and attribute plus power defense, all skill and attribute values in points. The target does not roll: its total is the
    /// defense base plus those points. The caster wins a tie, as in the hit test, and only the winner may improve the stats it used.
    /// The target may be the caster itself, which then resists its own power.
    /// </summary>
    private PowerTestResult RollOpposedTest(Combatant caster, Combatant target, PowerDefinition definition)
    {
        var skill = definition.TestSkill!.Value;
        var attribute = definition.TestAttribute!.Value;
        var resistSkill = definition.Resistance!.Value;
        var resistAttribute = _config.PowerTests.GetResistanceAttribute(resistSkill);
        var subject = definition.Id;

        var casterRoll = RollTestDie();
        var casterTerms = new (string Name, float Value)[]
        {
            ("skillPoints", caster.Creature.Skills[skill].Points),
            ("attributePoints", caster.GetAttributePoints(attribute)),
            ("specialHitProperty", caster.GetProperty(PropertyType.SpecialHit)),
            ("offhandSpecialHit", caster.Creature.OffhandBonus(PropertyType.SpecialHit))
        };
        var casterTotal = casterRoll + casterTerms.Sum(term => term.Value);
        var defenseBase = _config.DefenseBase;
        var targetTerms = new (string Name, float Value)[]
        {
            ("defenseBase", defenseBase),
            ("skillPoints", target.Creature.Skills[resistSkill].Points),
            ("attributePoints", target.GetAttributePoints(resistAttribute)),
            ("powerDefenseProperty", target.GetProperty(PropertyType.PowerDefense))
        };
        var targetTotal = targetTerms.Sum(term => term.Value);

        var landed = casterTotal >= targetTotal;
        var recordRoll = RollObserver;
        recordRoll?.Invoke(new(RollKind.PowerTest, casterRoll, SkillTester.RollMinimum, SkillTester.RollMaximum, casterTotal, targetTotal,
            landed, caster.Creature.Name, target.Creature.Name, subject,
            RollDetails.Of(caster.Creature, target.Creature.Level, skill, attribute, Opposed(casterTerms, targetTerms))));
        if (landed)
        {
            TrainSkill(caster, skill, target.Creature.Level, recordRoll);
            TrainAttribute(caster, attribute, target.Creature.Level, recordRoll);
        }

        recordRoll?.Invoke(new(RollKind.PowerResistance, defenseBase, defenseBase, defenseBase, targetTotal,
            casterTotal, !landed, target.Creature.Name, caster.Creature.Name, subject,
            RollDetails.Of(target.Creature, caster.Creature.Level, resistSkill, resistAttribute, Opposed(targetTerms, casterTerms))));
        if (!landed)
        {
            TrainSkill(target, resistSkill, caster.Creature.Level, recordRoll);
            TrainAttribute(target, resistAttribute, caster.Creature.Level, recordRoll);
        }

        return new(landed, casterTotal - targetTotal);
    }

    private int RollTestDie() => _randomSource.NextInclusive(SkillTester.RollMinimum, SkillTester.RollMaximum);

    /// <summary>
    /// A landed effect lasts its minimum duration plus the seconds the margin of the test earns. Its scaling parts are
    /// multiplied once, now, by the caster's points in the power's test skill and attribute. The caster's SpecialPower
    /// counts as extra points for the scaling and as extra margin for the duration, since the power has already landed. An effect the target already
    /// has is replaced by the new one, even when the new one is weaker.
    /// </summary>
    private void ApplyEffects(Combatant caster, Combatant target, PowerDefinition power, IEnumerable<EffectDefinition> effects, float margin)
    {
        var specialPower = caster.GetProperty(PropertyType.SpecialPower);
        var scaling = _config.PowerTests.GetEffectScaling(
            caster.Creature.Skills[power.TestSkill!.Value].Points + caster.GetAttributePoints(power.TestAttribute!.Value) + specialPower);
        foreach (var effect in effects)
        {
            PutEffect(caster, target, effect, scaling, _config.PowerTests.GetDuration(effect.MinimumDuration, margin + specialPower), power.BonusType);
        }

        CancelBlockedCast(target);
    }

    /// <summary>Puts an effect on the target and says so in the combat log.</summary>
    private void PutEffect(Combatant source, Combatant target, EffectDefinition effect, float scaling, float duration, BonusType? bonusType = null)
    {
        target.ApplyEffect(new ActiveEffect(effect, scaling, duration, source, bonusType: bonusType));
        PublishEffect(CombatEventType.EffectApplied, source, target, effect);
    }

    /// <summary>A restriction that lands cancels the power its bearer is casting when it blocks that power's category.</summary>
    private void CancelBlockedCast(Combatant bearer)
    {
        if (bearer.ActiveCast is not { } cast || !bearer.CannotUse(_powers.Get(cast).Category))
        {
            return;
        }

        bearer.ActiveCast = null;
        Publish(new(bearer, cast.Target, CombatEventType.PowerCastCancelled, 0, false, false, cast.Power, PowerId: cast.PowerId));
    }

    private void PublishEffect(CombatEventType type, Combatant source, Combatant target, EffectDefinition effect) =>
        Publish(new(source, target, type, 0, false, false, EffectName: effect.Name));

    private float AverageEnemyLevel(Combatant caster)
    {
        var enemies = Heroes.Contains(caster) ? Monsters : Heroes;
        return enemies.Count == 0 ? 0 : enemies.Average(enemy => (float)enemy.Creature.Level);
    }

    /// <summary>
    /// Rolls what the power heals or damages: the random value plus its stat contributions, which the caster may improve by
    /// using, plus the caster's SpecialPower.
    /// </summary>
    private float RollPowerAmount(Combatant caster, CombatPowerCast cast, PowerDefinition definition, float challengeLevel)
    {
        var recordRoll = RollObserver;
        var bonus = 0f;
        var contributions = new List<(string Name, float Value)>();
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
                PowerStatKind.Property => caster.GetProperty(Enum.Parse<PropertyType>(term.Stat, true)),
                _ => throw new InvalidOperationException("Invalid power contribution.")
            };
            bonus += value * term.Multiplier;
            contributions.Add(($"term.{term.Stat}", value * term.Multiplier));
        }
        // Old saves may contain the previous flag; migrate those casts to the bounded linear formula.
        var scaling = definition.LifeScaling ?? (definition.DivideByTargetLife ? new PowerLifeScaling(50, 1) : null);
        if (scaling is not null)
        {
            var difference = (scaling.NeutralPercent - cast.Target.Creature.LifePercent) / 100;
            var multiplier = Math.Max(0, 1 + scaling.Coefficient * difference);
            bonus = (float)(bonus * multiplier);
            contributions.Add(("lifeScalingMultiplier", (float)multiplier));
        }

        var roll = _randomSource.NextInclusive(definition.Minimum, definition.Maximum);
        var specialPower = caster.GetProperty(PropertyType.SpecialPower);
        var total = Math.Max(0, roll + bonus + specialPower);
        contributions.Add(("specialPowerProperty", specialPower));
        recordRoll?.Invoke(new(RollKind.PowerAmount, roll, definition.Minimum, definition.Maximum, total,
            Actor: caster.Creature.Name, Target: cast.Target.Creature.Name, Subject: cast.PowerId ?? cast.Power.ToString(),
            Detail: RollDetails.Of(caster.Creature, challengeLevel, terms: RollDetail.TermsOf([.. contributions]))));
        return total;
    }
}
