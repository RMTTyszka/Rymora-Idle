using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class StunTests
{
    private static Combatant Attacker(string name, float attackTime)
    {
        var creature = QuietFighter(name).Creature;
        creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Quick weapon", attackTime);
        return new Combatant(creature);
    }

    private static void Stun(Combatant bearer, Combatant source, float seconds = 10) =>
        bearer.ApplyEffect(Active(EffectObjectMother.Stun, seconds, source));

    private static IEnumerable<CombatEvent> Of(CombatInstance combat, CombatEventType type) =>
        combat.RecentEvents.Where(entry => entry.Type == type);

    [Fact]
    public void A_stunned_combatant_does_not_attack()
    {
        var hero = Attacker("Hero", attackTime: 1);
        var monster = QuietFighter("Monster");
        Stun(hero, monster);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(1));

        combat.RunTurn(3);

        Assert.DoesNotContain(combat.RecentEvents, entry => entry.Source == hero
            && entry.Type is CombatEventType.Hit or CombatEventType.Miss or CombatEventType.Crit);
    }

    [Fact]
    public void The_attack_timer_stands_still_while_stunned()
    {
        var hero = Attacker("Hero", attackTime: 10);
        var monster = QuietFighter("Monster");
        var combat = CombatBetween(hero, monster);
        combat.RunTurn(4);
        var before = hero.MainHandCooldown.CurrentCooldown;
        Stun(hero, monster, seconds: 5);

        combat.RunTurn(3);

        Assert.Equal(before, hero.MainHandCooldown.CurrentCooldown);
    }

    [Fact]
    public void The_attack_timer_goes_on_from_where_it_stopped_when_the_stun_ends()
    {
        var hero = Attacker("Hero", attackTime: 10);
        var monster = QuietFighter("Monster");
        var combat = CombatBetween(hero, monster);
        combat.RunTurn(4);
        Stun(hero, monster, seconds: 5);
        combat.RunTurn(5);
        combat.RunTurn(1);

        Assert.Empty(hero.ActiveEffects);
        Assert.Equal(5, hero.MainHandCooldown.CurrentCooldown, precision: 3);
    }

    [Fact]
    public void The_stun_wears_off_while_the_bearer_cannot_act()
    {
        var hero = Attacker("Hero", attackTime: 100);
        var monster = QuietFighter("Monster");
        Stun(hero, monster, seconds: 2);
        var combat = CombatBetween(hero, monster);

        combat.RunTurn(3);

        Assert.Single(Of(combat, CombatEventType.EffectExpired));
        Assert.Empty(hero.ActiveEffects);
    }

    [Fact]
    public void A_stunned_combatant_does_not_start_a_power()
    {
        var scenario = HeroCasting(Hex("hex", PoisonId), CombatRuleTarget.Enemies, new FixedRandomSource(100));
        Stun(scenario.InputHero, scenario.InputMonster);

        scenario.InputCombat.RunTurn(5);

        Assert.Empty(Of(scenario.InputCombat, CombatEventType.PowerCastStarted));
        Assert.Null(scenario.InputHero.ActiveCast);
    }

    [Fact]
    public void A_stun_that_lands_cancels_the_power_its_target_is_casting()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        var stunning = Hex("stun-power", StunId);
        hero.Creature.SetCombatStrategy([new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.Always)]);
        monster.Creature.SetCombatStrategy([new(stunning.Behavior, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: stunning.Id)]);
        TestObjectMother.MakePowersUnresistible(monster.Creature);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(50), powers: new PowerCatalog([.. PowerCatalog.Default.All, stunning]));

        combat.RunTurn(stunning.CastingTime + 0.1f);

        Assert.True(hero.CannotAttack);
        Assert.Single(Of(combat, CombatEventType.PowerCastCancelled), entry => entry.Source == hero);
        Assert.Null(hero.ActiveCast);
        Assert.Equal(hero.Creature.MaxSpiritPoints - PowerDefinition.DefaultSpiritPointCost, hero.Creature.SpiritPoints);
        combat.RunTurn(10);
        Assert.Empty(Of(combat, CombatEventType.Healed));
    }

    [Fact]
    public void A_stunned_combatant_does_not_counterattack()
    {
        var hero = QuietFighter("Hero");
        var monster = Attacker("Monster", attackTime: 1);
        hero.Creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Counter weapon", 100);
        hero.Creature.Properties[PropertyType.Counter].AddPoints(100);
        hero.Creature.Properties[PropertyType.Evasion].AddPoints(1000);
        Stun(hero, monster);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(1));

        combat.RunTurn(1);

        Assert.Empty(Of(combat, CombatEventType.Counter));
    }

    [Fact]
    public void A_stunned_combatant_cannot_use_powers_of_either_category_nor_attack()
    {
        var bearer = QuietFighter("Bearer");

        bearer.ApplyEffect(Active(EffectObjectMother.Stun, 10, bearer));

        Assert.True(bearer.CannotAttack);
        Assert.True(bearer.CannotUse(PowerCategory.Spell));
        Assert.True(bearer.CannotUse(PowerCategory.Technique));
    }
}
