using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class CombatStrategyTests
{
    [Fact]
    public void Basic_attacks_use_aggro_and_the_same_hero_casts_on_the_rule_target()
    {
        var hero = TestObjectMother.CreateCreature("Hero");
        var threatening = TestObjectMother.CreateCreature("Guard", new(100, 0));
        threatening.Properties[PropertyType.Threat].AddPoints(200);
        var wounded = TestObjectMother.CreateCreature("Scout", new(100, 0));
        wounded.TakeDamage(70);
        hero.SetCombatStrategy([new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.LifeAtMost, 30)]);
        var combat = new CombatInstance([hero], [threatening, wounded], TestObjectMother.CreateGameConfig().Combat);

        combat.RunTurn(1);

        var attack = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.Hit && entry.Source.Creature == hero);
        Assert.Same(threatening, attack.Target.Creature);
        var cast = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerCastStarted);
        Assert.Same(wounded, cast.Target.Creature);
        Assert.DoesNotContain(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit);

        combat.RunTurn(5);

        var powerHit = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit);
        Assert.Same(wounded, powerHit.Target.Creature);
        Assert.True(wounded.Life < 30);
    }

    [Fact]
    public void First_matching_rule_heals_a_living_ally_and_cast_keeps_its_target()
    {
        var hero = TestObjectMother.CreateCreature("Healer");
        var ally = TestObjectMother.CreateCreature("Ally");
        var fallen = TestObjectMother.CreateCreature("Fallen");
        var monster = TestObjectMother.CreateCreature("Goblin");
        ally.TakeDamage(60);
        fallen.TakeDamage(fallen.MaxLife);
        hero.SetCombatStrategy([
            new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.LifeAtMost, 20),
            new(CombatPower.Heal, CombatRuleTarget.Allies, CombatRuleCondition.LifeAtMost, 50),
            new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always, 50)
        ]);
        var combat = new CombatInstance([hero, ally, fallen], [monster], TestObjectMother.CreateGameConfig().Combat);

        combat.RunTurn(1);
        var cast = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerCastStarted);
        Assert.Equal(CombatPower.Heal, cast.Power);
        Assert.Same(ally, cast.Target.Creature);

        hero.TakeDamage(95);
        combat.RunTurn(5);

        var heal = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.Healed);
        Assert.Same(ally, heal.Target.Creature);
        Assert.False(fallen.IsAlive);
        Assert.DoesNotContain(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit);
    }

    [Fact]
    public void Power_cast_does_not_hit_a_dead_target_and_rechecks_rules_for_survivors()
    {
        var hero = TestObjectMother.CreateCreature("Hero");
        var originalTarget = TestObjectMother.CreateCreature("First");
        var survivor = TestObjectMother.CreateCreature("Second");
        originalTarget.TakeDamage(20);
        hero.SetCombatStrategy([new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always, 50)]);
        var combat = new CombatInstance([hero], [originalTarget, survivor], TestObjectMother.CreateGameConfig().Combat);

        combat.RunTurn(5);
        originalTarget.TakeDamage(originalTarget.Life);
        combat.RunTurn(1);

        Assert.DoesNotContain(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit);
        Assert.Same(survivor, combat.Heroes[0].ActiveCast?.Target.Creature);
        combat.RunTurn(5);

        var powerHit = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit);
        Assert.Same(survivor, powerHit.Target.Creature);
    }

    [Fact]
    public void A_rule_checks_each_living_target_for_its_configured_percentage_before_trying_the_next_rule()
    {
        var hero = TestObjectMother.CreateCreature("Hero");
        var healthier = TestObjectMother.CreateCreature("Guard");
        var eligible = TestObjectMother.CreateCreature("Scout", new(100, 0));
        var wounded = TestObjectMother.CreateCreature("Wounded", new(100, 0));
        var fallen = TestObjectMother.CreateCreature("Fallen", new(100, 0));
        eligible.TakeDamage(70);
        wounded.TakeDamage(90);
        wounded.Properties[PropertyType.Threat].AddPoints(200);
        fallen.TakeDamage(fallen.MaxLife);
        hero.SetCombatStrategy([
            new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.LifeAtMost, 30),
            new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.LifeAtLeast, 100)
        ]);
        var combat = new CombatInstance([hero], [healthier, fallen, eligible, wounded], TestObjectMother.CreateGameConfig().Combat);

        combat.RunTurn(0.5f);

        var cast = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerCastStarted);
        Assert.Equal(CombatPower.GoblinPunch, cast.Power);
        Assert.Same(eligible, cast.Target.Creature);
    }
}
