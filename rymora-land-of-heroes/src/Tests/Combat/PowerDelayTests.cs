using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

/// <summary>The wait before powers can be used at the start of a combat, set by the initiative test (Ramiro, 2026-12-26).</summary>
public sealed class PowerDelayTests
{
    private static readonly CombatConfig DelayedCombat = TestObjectMother.CreateGameConfig().Combat with { PowerDelay = PowerDelayConfig.Default };

    private static PowerDefinition Mend() =>
        new("mend", "Mend", CombatPower.Heal, 0, 5, 5, [], Category: PowerCategory.Spell) { SpiritPointCost = 0 };

    private static Combatant Trained(string name, float points)
    {
        var fighter = QuietFighter(name);
        fighter.Creature.Skills[SkillType.Tactics].AddPoints(points);
        fighter.Creature.Attributes[AttributeType.Agility].AddPoints(points);
        return fighter;
    }

    private static CombatInstance Start(Combatant hero, Combatant monster, int heroDie, int monsterDie = 1)
    {
        var power = Mend();
        hero.Creature.SetCombatStrategy([new(power.Behavior, CombatRuleTarget.Self, CombatRuleCondition.Always, PowerId: power.Id)]);
        monster.Creature.SetCombatStrategy([new(power.Behavior, CombatRuleTarget.Self, CombatRuleCondition.Always, PowerId: power.Id)]);
        return new CombatInstance([hero.Creature], [monster.Creature], DelayedCombat, new FixedRandomSource(50), powers: new PowerCatalog([power]),
            initiativeRandomSource: new SequenceRandomSource(heroDie, monsterDie));
    }

    private static int Heals(CombatInstance combat, string name) =>
        combat.RecentEvents.Count(entry => entry.Type == CombatEventType.Healed && entry.Source.Creature.Name == name);

    private static void Run(CombatInstance combat, float seconds)
    {
        for (var elapsed = 0f; elapsed < seconds - 0.001f; elapsed += 0.1f)
        {
            combat.RunTurn(0.1f);
        }
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(50, 10)]
    [InlineData(100, 8)]
    [InlineData(150, 6)]
    [InlineData(200, 4)]
    [InlineData(250, 2)]
    [InlineData(300, 2)]
    public void The_test_total_sets_the_delay_between_the_base_and_the_minimum(float total, float seconds)
    {
        Assert.Equal(seconds, PowerDelayConfig.Default.SecondsOf(total), precision: 3);
    }

    [Fact]
    public void A_hero_with_100_Agility_and_100_Tactics_waits_2_seconds_on_an_average_die()
    {
        var combat = Start(Trained("Hero", 100), Trained("Monster", 0), heroDie: 50);

        Assert.Equal(2f, combat.Heroes[0].PowerDelayRemaining, precision: 3);
        Assert.Equal(PowerDelayConfig.Default.BaseSeconds, combat.Monsters[0].PowerDelayRemaining, precision: 2);
    }

    [Fact]
    public void A_creature_uses_no_power_before_its_delay_ends_and_uses_it_after()
    {
        var combat = Start(Trained("Hero", 100), Trained("Monster", 0), heroDie: 50, monsterDie: 1);

        Run(combat, 1.9f);
        Assert.Equal(0, Heals(combat, "Hero"));

        Run(combat, 0.3f);
        Assert.True(Heals(combat, "Hero") > 0);
        Assert.Equal(0, Heals(combat, "Monster"));
    }

    [Fact]
    public void Heroes_and_monsters_wait_the_same_way()
    {
        var combat = Start(Trained("Hero", 0), Trained("Monster", 100), heroDie: 1, monsterDie: 50);

        Run(combat, 2.3f);

        Assert.True(Heals(combat, "Monster") > 0);
        Assert.Equal(0, Heals(combat, "Hero"));
    }

    [Fact]
    public void Each_test_is_recorded_with_its_points_and_the_seconds_it_gave()
    {
        var combat = Start(Trained("Hero", 100), Trained("Monster", 0), heroDie: 50);
        var hero = combat.Heroes[0].Creature;

        var roll = Assert.Single(combat.InitiativeRolls, entry => entry.Actor == "Hero");

        Assert.Equal(RollKind.Initiative, roll.Kind);
        Assert.Equal(50, roll.Value);
        Assert.Equal(50 + hero.Skills[SkillType.Tactics].Points + hero.Attributes[AttributeType.Agility].Points, roll.Total);
    }

    [Fact]
    public void A_restored_combat_keeps_the_delay_it_had_left()
    {
        var hero = Trained("Hero", 0);

        var restored = Combatant.Restore(hero.Creature, hero.MainHandCooldown, null, powerDelayRemaining: 4);

        Assert.True(restored.IsPowerDelayed);
        Assert.Equal(4f, restored.PowerDelayRemaining);
    }
}
