using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class CombatEffectTests
{
    private static ActiveEffect ApplyTo(Combatant bearer, EffectDefinition effect, Combatant source, float seconds = 10, float scaling = 1)
    {
        var active = Active(effect, seconds, source, scaling);
        bearer.ApplyEffect(active);
        return active;
    }

    private static Combatant Attacker(string name, float attackTime, float baseDamage = 1)
    {
        var fighter = QuietFighter(name);
        fighter.Creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Quick weapon", attackTime, baseDamage);
        return new Combatant(fighter.Creature);
    }

    private static IEnumerable<CombatEvent> Of(CombatInstance combat, CombatEventType type) =>
        combat.RecentEvents.Where(entry => entry.Type == type);

    [Fact]
    public void Poison_hurts_its_bearer_every_time_it_makes_a_weapon_attack()
    {
        var hero = Attacker("Hero", attackTime: 1);
        var monster = QuietFighter("Monster");
        ApplyTo(hero, Poison, monster);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(1));

        combat.RunTurn(1);
        combat.RunTurn(1);

        Assert.Equal(994, hero.Creature.Life);
        Assert.All(Of(combat, CombatEventType.EffectDamage), entry => Assert.Equal(("Poison", 3f), (entry.EffectName, entry.Damage)));
    }

    [Fact]
    public void Poison_does_not_hurt_when_its_bearer_casts_a_power()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        hero.Creature.SetCombatStrategy([new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.Always)]);
        ApplyTo(hero, Poison, monster);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(5));

        combat.RunTurn(6);

        Assert.Single(Of(combat, CombatEventType.Healed));
        Assert.Empty(Of(combat, CombatEventType.EffectDamage));
    }

    [Fact]
    public void Poison_hurts_when_a_counterattack_is_made()
    {
        var hero = QuietFighter("Hero");
        var monster = Attacker("Monster", attackTime: 1);
        hero.Creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Counter weapon", 100);
        hero.Creature.Properties[PropertyType.Counter].AddPoints(100);
        hero.Creature.Properties[PropertyType.Evasion].AddPoints(1000);
        ApplyTo(hero, Poison, monster);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(1));

        combat.RunTurn(1);

        Assert.Single(Of(combat, CombatEventType.Counter));
        Assert.Equal(997, hero.Creature.Life);
    }

    [Fact]
    public void Burn_takes_a_percent_of_maximum_life_every_interval()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        ApplyTo(monster, Burn, hero);
        var combat = CombatBetween(hero, monster);

        combat.RunTurn(4);

        Assert.Equal(800, monster.Creature.Life);
        Assert.Equal([100f, 100f], Of(combat, CombatEventType.EffectDamage).Select(entry => entry.Damage));
    }

    [Fact]
    public void A_fixed_damage_over_time_takes_the_same_life_every_interval()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        ApplyTo(monster, Bleed, hero);
        var combat = CombatBetween(hero, monster);

        combat.RunTurn(4);

        Assert.Equal(940, monster.Creature.Life);
        Assert.Equal([30f, 30f], Of(combat, CombatEventType.EffectDamage).Select(entry => entry.Damage));
    }

    [Fact]
    public void Regeneration_recovers_a_percent_of_maximum_life_every_interval()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        hero.Creature.TakeDamage(500);
        ApplyTo(hero, Regeneration, hero);
        var combat = CombatBetween(hero, monster);

        combat.RunTurn(4);

        Assert.Equal(700, hero.Creature.Life);
        Assert.Equal([100f, 100f], Of(combat, CombatEventType.EffectHealed).Select(entry => entry.HealedAmount));
        Assert.All(Of(combat, CombatEventType.EffectHealed), entry => Assert.Equal(("Regeneration", hero, hero),
            (entry.EffectName, entry.Source, entry.Target)));
    }

    [Fact]
    public void A_fixed_heal_over_time_recovers_the_same_life_every_interval()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        hero.Creature.TakeDamage(500);
        ApplyTo(hero, Mending, monster);
        var combat = CombatBetween(hero, monster);

        combat.RunTurn(4);

        Assert.Equal(560, hero.Creature.Life);
    }

    [Fact]
    public void A_heal_over_time_never_goes_past_the_maximum_life_and_a_tick_on_full_life_is_not_published()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        hero.Creature.TakeDamage(150);
        ApplyTo(hero, Regeneration, hero);
        var combat = CombatBetween(hero, monster);

        combat.RunTurn(6);

        Assert.Equal(1000, hero.Creature.Life);
        Assert.Equal([100f, 50f], Of(combat, CombatEventType.EffectHealed).Select(entry => entry.HealedAmount));
    }

    [Fact]
    public void A_heal_over_time_counts_the_time_between_turns_and_ends_with_the_effect()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        hero.Creature.TakeDamage(900);
        ApplyTo(hero, Regeneration, hero);
        var combat = CombatBetween(hero, monster);

        combat.RunTurn(1);
        Assert.Equal(100, hero.Creature.Life);
        combat.RunTurn(1);
        Assert.Equal(200, hero.Creature.Life);
        combat.RunTurn(50);

        Assert.Equal(600, hero.Creature.Life);
        Assert.Empty(hero.ActiveEffects);
    }

    [Fact]
    public void Burn_counts_the_time_between_turns()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        ApplyTo(monster, Burn, hero);
        var combat = CombatBetween(hero, monster);

        combat.RunTurn(1);
        Assert.Equal(1000, monster.Creature.Life);
        combat.RunTurn(1);

        Assert.Equal(900, monster.Creature.Life);
    }

    [Fact]
    public void A_long_turn_ticks_every_interval_until_the_effect_ends_and_not_beyond()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        ApplyTo(monster, Burn, hero);
        var combat = CombatBetween(hero, monster);

        combat.RunTurn(50);

        Assert.Equal(500, monster.Creature.Life);
        Assert.Empty(monster.ActiveEffects);
    }

    [Fact]
    public void Effect_damage_ignores_protection_and_fortitude()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        monster.Creature.Properties[PropertyType.Protection].AddPoints(500);
        monster.Creature.Properties[PropertyType.Fortitude].AddPoints(500);
        ApplyTo(monster, Burn, hero);
        var combat = CombatBetween(hero, monster);

        combat.RunTurn(2);

        Assert.Equal(900, monster.Creature.Life);
    }

    [Fact]
    public void Effect_damage_can_kill_and_the_kill_is_published_for_whoever_applied_the_effect()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        monster.Creature.TakeDamage(950);
        ApplyTo(monster, Burn, hero);
        var combat = CombatBetween(hero, monster);

        combat.RunTurn(2);

        var kill = Assert.Single(Of(combat, CombatEventType.Kill));
        Assert.Equal((hero, monster), (kill.Source, kill.Target));
        Assert.Single(Of(combat, CombatEventType.Death));
        Assert.Equal(CombatState.HeroesVictory, combat.State);
    }

    [Fact]
    public void Poison_can_kill_its_bearer()
    {
        var hero = Attacker("Hero", attackTime: 1);
        var monster = QuietFighter("Monster");
        hero.Creature.TakeDamage(999);
        ApplyTo(hero, Poison, monster);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(1));

        combat.RunTurn(1);

        Assert.Equal(CombatState.MonstersVictory, combat.State);
        Assert.Equal(hero, Assert.Single(Of(combat, CombatEventType.Death)).Target);
    }

    [Fact]
    public void An_effect_expires_when_its_duration_runs_out()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        ApplyTo(monster, Slow, hero, seconds: 10);
        var combat = CombatBetween(hero, monster);

        combat.RunTurn(6);
        Assert.Equal(4, Assert.Single(monster.ActiveEffects).RemainingSeconds);
        combat.RunTurn(6);

        Assert.Empty(monster.ActiveEffects);
        var expired = Assert.Single(Of(combat, CombatEventType.EffectExpired));
        Assert.Equal("Slow", expired.EffectName);
    }

    [Fact]
    public void An_expired_effect_no_longer_changes_the_property()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        ApplyTo(monster, Focus, hero, seconds: 3);
        var combat = CombatBetween(hero, monster);

        combat.RunTurn(3);

        Assert.Equal(0, monster.GetProperty(PropertyType.Hit));
    }

    [Fact]
    public void Effects_end_with_the_combat_and_never_stay_on_the_hero()
    {
        var strong = TestObjectMother.CreateCreature("Hero", new LifeConfig(1000, 0));
        strong.Equipment.MainHand = TestObjectMother.CreateWeapon("Greatsword", attackSpeed: 1, baseDamage: 5000);
        var hero = new Combatant(strong);
        var weakMonster = TestObjectMother.CreateCreature("Weak", new(1, 0));
        weakMonster.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow", 100);
        var monster = new Combatant(weakMonster);
        ApplyTo(hero, Focus, monster, seconds: 100);
        ApplyTo(monster, Slow, hero, seconds: 100);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(1));

        combat.RunTurn(1);

        Assert.Equal(CombatState.HeroesVictory, combat.State);
        Assert.Empty(hero.ActiveEffects);
        Assert.Empty(monster.ActiveEffects);
        Assert.Equal(0, hero.Creature.Properties[PropertyType.Hit].GetValue());
    }

    [Fact]
    public void A_dead_combatant_loses_its_effects()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        monster.Creature.TakeDamage(950);
        ApplyTo(monster, Burn, hero);
        ApplyTo(monster, Slow, hero);
        var combat = CombatBetween(hero, monster);

        combat.RunTurn(2);

        Assert.Empty(monster.ActiveEffects);
    }

    [Fact]
    public void A_speed_effect_changes_how_soon_the_weapon_attacks()
    {
        var hero = Attacker("Hero", attackTime: 2);
        var monster = QuietFighter("Monster");
        ApplyTo(hero, Haste, hero);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(1));

        combat.RunTurn(1);

        Assert.Single(Of(combat, CombatEventType.Hit));
    }

    [Fact]
    public void Without_the_speed_effect_the_weapon_is_not_ready_yet()
    {
        var hero = Attacker("Hero", attackTime: 2);
        var combat = CombatBetween(hero, QuietFighter("Monster"), new FixedRandomSource(1));

        combat.RunTurn(1);

        Assert.Empty(Of(combat, CombatEventType.Hit));
    }

    [Theory]
    [InlineData(PropertyType.AttackDamage, true, 5, 16)]
    [InlineData(PropertyType.Fortitude, false, 4, 7)]
    [InlineData(PropertyType.Protection, false, 3, 121f / 14)]
    public void Weapon_damage_reads_the_effective_properties(PropertyType property, bool onAttacker, float bonus, float expectedDamage)
    {
        var hero = Attacker("Hero", attackTime: 1, baseDamage: 10);
        var monster = QuietFighter("Monster");
        var bearer = onAttacker ? hero : monster;
        ApplyTo(bearer, PropertyEffect("modifier", property, bonus), hero);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(1));

        combat.RunTurn(1);

        Assert.Equal(expectedDamage, Of(combat, CombatEventType.Hit).Concat(Of(combat, CombatEventType.Crit)).Single().Damage);
    }

    [Fact]
    public void Critical_damage_is_a_percentage_read_from_the_effective_property()
    {
        var hero = Attacker("Hero", attackTime: 1, baseDamage: 10);
        hero.Creature.Properties[PropertyType.Critical].AddPoints(100);
        var monster = QuietFighter("Monster");
        ApplyTo(hero, PropertyEffect("deadly", PropertyType.CriticalDamage, 50), monster);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(1));

        combat.RunTurn(1);

        Assert.Equal(22, Of(combat, CombatEventType.Crit).Single().Damage);
    }

    [Theory]
    [InlineData(PropertyType.Hit, true, -1000, CombatEventType.Miss)]
    [InlineData(PropertyType.Evasion, false, 1000, CombatEventType.Miss)]
    [InlineData(PropertyType.Critical, true, 100, CombatEventType.Crit)]
    [InlineData(PropertyType.Resiliense, false, 100, CombatEventType.Hit)]
    public void The_hit_and_critical_tests_read_the_effective_properties(PropertyType property, bool onAttacker, float bonus,
        CombatEventType expected)
    {
        var hero = Attacker("Hero", attackTime: 1);
        hero.Creature.Properties[PropertyType.Critical].AddPoints(100);
        var monster = QuietFighter("Monster");
        var bearer = onAttacker ? hero : monster;
        ApplyTo(bearer, PropertyEffect("modifier", property, bonus), hero);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(1));

        combat.RunTurn(1);

        Assert.Equal(expected, combat.RecentEvents.First(entry => entry.Source == hero && entry.Type is CombatEventType.Hit or CombatEventType.Miss or CombatEventType.Crit).Type);
    }

    [Fact]
    public void Threat_from_an_effect_changes_who_gets_attacked()
    {
        var hero = Attacker("Hero", attackTime: 1);
        var calm = QuietFighter("Calm");
        var other = QuietFighter("Other");
        ApplyTo(other, PropertyEffect("provoked", PropertyType.Threat, 100), hero);
        var combat = CombatInstance.Restore([hero], [calm, other], TestObjectMother.CreateGameConfig().Combat, new FixedRandomSource(1));

        combat.RunTurn(1);

        Assert.Equal(other, Of(combat, CombatEventType.Hit).Single().Target);
    }

    [Fact]
    public void Casting_speed_from_an_effect_shortens_the_cast()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        hero.Creature.SetCombatStrategy([new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.Always)]);
        ApplyTo(hero, PropertyEffect("quickening", PropertyType.CastingSpeed, 100), monster);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(5));

        combat.RunTurn(3);

        Assert.Single(Of(combat, CombatEventType.Healed));
    }
}
