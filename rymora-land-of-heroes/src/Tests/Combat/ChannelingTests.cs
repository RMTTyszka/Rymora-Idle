using System.Text.Json;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class ChannelingTests
{
    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    public void Only_channeling_blocks_basic_attacks_from_both_hands(bool channeling, int expectedAttacks)
    {
        var caster = CreateFighter("Caster", 1, dualWield: true);
        var opponent = CreateFighter("Opponent", 10);
        var combat = StartCombat(caster, opponent, channeling);

        combat.RunTurn(1);

        Assert.NotNull(caster.ActiveCast);
        Assert.Equal(expectedAttacks, combat.RecentEvents.Count(entry => IsBasicAttack(entry, caster)));
    }

    [Fact]
    public void A_creature_cannot_counterattack_while_channeling()
    {
        var hero = CreateFighter("Hero", 1);
        var monster = CreateFighter("Monster", 10);
        monster.Creature.Properties[PropertyType.Counter].AddPoints(100);
        monster.Creature.Properties[PropertyType.Evasion].AddPoints(1000);
        var combat = StartCombat(monster, hero, channeling: true, monsterCaster: true);

        combat.RunTurn(1);

        Assert.NotNull(monster.ActiveCast);
        Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.Miss && entry.Source == hero);
        Assert.DoesNotContain(combat.RecentEvents, entry => entry.Type == CombatEventType.Counter && entry.Source == monster);
    }

    [Fact]
    public void The_attack_timer_resumes_from_its_previous_value_after_channeling()
    {
        var caster = CreateFighter("Caster", 3);
        var opponent = CreateFighter("Opponent", 10);
        var combat = StartCombat(caster, opponent, channeling: true);

        combat.RunTurn(1);
        Assert.Equal(3, caster.MainHandCooldown.CurrentCooldown);
        combat.RunTurn(2);

        Assert.Null(caster.ActiveCast);
        Assert.Equal(2, caster.MainHandCooldown.CurrentCooldown);
        Assert.DoesNotContain(combat.RecentEvents, entry => IsBasicAttack(entry, caster));
    }

    [Fact]
    public void A_cast_can_finish_before_the_basic_attack_in_the_same_turn()
    {
        var caster = CreateFighter("Caster", 1);
        var opponent = CreateFighter("Opponent", 10);
        var combat = StartCombat(caster, opponent, channeling: true);

        combat.RunTurn(3.5f);

        Assert.Null(caster.ActiveCast);
        Assert.Collection(combat.RecentEvents.Where(entry => entry.Source == caster),
            entry => Assert.Equal(CombatEventType.PowerCastStarted, entry.Type),
            entry => Assert.Equal(CombatEventType.Healed, entry.Type),
            entry => Assert.True(IsBasicAttack(entry, caster)));
    }

    [Fact]
    public void A_hit_removes_twenty_percent_of_current_channeling_progress_and_postpones_completion()
    {
        var caster = CreateFighter("Caster", 1);
        var attacker = CreateFighter("Opponent", 10);
        var opponent = Combatant.Restore(attacker.Creature, WeaponCooldown.Restore(attacker.MainHandCooldown.Weapon, 1, 10), null);
        opponent.Creature.Properties[PropertyType.Hit].AddPoints(1000);
        var combat = StartCombat(caster, opponent, channeling: true);

        combat.RunTurn(2.1f);

        Assert.True(caster.Creature.Life < caster.Creature.MaxLife);
        Assert.Equal(0.95f, Assert.IsType<CombatPowerCast>(caster.ActiveCast).Progress, precision: 3);
        Assert.Equal(1, caster.MainHandCooldown.CurrentCooldown);
        Assert.DoesNotContain(combat.RecentEvents, entry => entry.Type == CombatEventType.Healed);

        combat.RunTurn(0.11f);

        Assert.Null(caster.ActiveCast);
        Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.Healed);
    }

    [Theory]
    [InlineData(3f, 0.2f, false)]
    [InlineData(3.25f, 0.95f, true)]
    public void Power_damage_delays_the_channel_and_weapon_timer_within_the_same_turn(
        float turnSeconds, float expectedCooldown, bool attacks)
    {
        var caster = CreateFighter("Caster", 1);
        var opponent = CreateFighter("Opponent", 10);
        var channel = new PowerDefinition("Heal", "Heal", CombatPower.Heal, 2, 1, 1, []) { Channeling = true };
        var punch = new PowerDefinition("GoblinPunch", "Punch", CombatPower.GoblinPunch, 1, 5, 5, []).WithTest();
        caster.Creature.SetCombatStrategy([new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.Always)]);
        opponent.Creature.SetCombatStrategy([new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always)]);
        TestObjectMother.MakePowersUnresistible(opponent.Creature);
        var combat = CombatInstance.Restore([caster], [opponent], TestObjectMother.CreateGameConfig().Combat,
            new FixedRandomSource(1), powers: new PowerCatalog([channel, punch]));

        combat.RunTurn(turnSeconds);

        Assert.Null(caster.ActiveCast);
        Assert.Equal(expectedCooldown, caster.MainHandCooldown.CurrentCooldown, precision: 3);
        Assert.Equal(attacks, combat.RecentEvents.Any(entry => IsBasicAttack(entry, caster)));
        Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit && entry.Target == caster);
        Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.Healed && entry.Source == caster);
    }

    [Theory]
    [InlineData(true, 0.36f)]
    [InlineData(false, 0.5f)]
    public void Consecutive_periodic_hits_reduce_the_progress_at_each_hit_only_for_channeling(bool channeling, float expected)
    {
        var caster = CreateFighter("Caster", 10);
        var opponent = CreateFighter("Opponent", 10);
        var burn = new EffectDefinition("burn", "Burn", 5, [new DamageOverTimePart(OverTimeMode.Fixed, 1, 0.5f, DamageType.Fire)]);
        caster.ApplyEffect(new ActiveEffect(burn, 1, burn.MinimumDuration, opponent));
        var combat = StartCombat(caster, opponent, channeling);

        combat.RunTurn(1);

        Assert.Equal(2, combat.RecentEvents.Count(entry => entry.Type == CombatEventType.EffectDamage));
        Assert.Equal(expected, caster.ActiveCast!.Progress, precision: 3);
    }

    [Fact]
    public void A_zero_damage_hit_does_not_reduce_channeling_progress()
    {
        var caster = CreateFighter("Caster", 10);
        var opponent = CreateFighter("Opponent", 1);
        opponent.Creature.Properties[PropertyType.Hit].AddPoints(1000);
        caster.Creature.Properties[PropertyType.Fortitude].AddPoints(1000);
        var combat = StartCombat(caster, opponent, channeling: true);

        combat.RunTurn(1);

        var hit = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.Hit);
        Assert.Equal(0, hit.Damage);
        Assert.Equal(0.5f, caster.ActiveCast!.Progress, precision: 3);
    }

    [Fact]
    public void Losing_the_target_releases_the_attack_lock()
    {
        var caster = CreateFighter("Caster", 1);
        var ally = CreateFighter("Ally", 10);
        var opponent = CreateFighter("Opponent", 10);
        var power = new PowerDefinition("Heal", "Heal", CombatPower.Heal, 2, 1, 1, []) { Channeling = true };
        var rule = new CombatStrategyRule(CombatPower.Heal, CombatRuleTarget.Allies, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(50));
        caster.Creature.SetCombatStrategy([rule]);
        ally.Creature.TakeDamage(75);
        var combat = CombatInstance.Restore([caster, ally], [opponent], TestObjectMother.CreateGameConfig().Combat,
            new FixedRandomSource(1), powers: new PowerCatalog([power]));

        combat.RunTurn(0.5f);
        Assert.Same(ally, caster.ActiveCast?.Target);
        ally.Creature.TakeDamage(25);
        combat.RunTurn(1);

        Assert.Null(caster.ActiveCast);
        Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerCastCancelled && entry.Source == caster);
        Assert.Single(combat.RecentEvents, entry => IsBasicAttack(entry, caster));
    }

    private static bool IsBasicAttack(CombatEvent entry, Combatant source) =>
        entry.Source == source && !entry.IsCounter
        && entry.Type is CombatEventType.Hit or CombatEventType.Miss or CombatEventType.Crit;

    private static Combatant CreateFighter(string name, float attackTime, bool dualWield = false)
    {
        var creature = TestObjectMother.CreateCreature(name, new(100, 0)).WithoutAgility();
        creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Sword", attackTime);
        if (dualWield)
        {
            creature.Equipment.Offhand = TestObjectMother.CreateWeapon("Dagger", attackTime);
        }
        return new Combatant(creature);
    }

    private static CombatInstance StartCombat(Combatant caster, Combatant opponent, bool channeling, bool monsterCaster = false)
    {
        var record = JsonSerializer.SerializeToNode(new PowerDefinition("heal", "Heal", CombatPower.Heal, 2, 1, 1, []))!;
        record["Channeling"] = channeling;
        var power = record.Deserialize<PowerDefinition>()!;
        caster.Creature.SetCombatStrategy([new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.Always)]);
        return CombatInstance.Restore([monsterCaster ? opponent : caster], [monsterCaster ? caster : opponent],
            TestObjectMother.CreateGameConfig().Combat, new FixedRandomSource(1), powers: new PowerCatalog([power]));
    }
}
