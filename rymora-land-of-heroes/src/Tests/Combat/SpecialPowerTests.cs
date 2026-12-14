using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

/// <summary>
/// SpecialPower counts only once a power has landed: in what it rolls, in the points that scale its effects and in the margin
/// that sets how long they last. The caster has 5 points in each skill and attribute, so a Wrestling and Strength test is
/// worth 10 and meets the target's fixed 60 with a roll of 50.
/// </summary>
public sealed class SpecialPowerTests
{
    private static readonly CombatConfig PowerRules = TestObjectMother.CreateGameConfig().Combat with { DefenseBase = 50 };
    private const int TieRoll = 50;

    private static CastingScenario Cast(PowerDefinition power, CombatRuleTarget target, int roll, float specialPower)
    {
        var scenario = HeroCasting(power, target, new FixedRandomSource(roll), combat: PowerRules);
        scenario.InputHero.Creature.Properties[PropertyType.SpecialPower].AddPoints(specialPower);
        scenario.InputCombat.RunTurn(scenario.InputCastingTime);
        return scenario;
    }

    [Fact]
    public void Power_damage_never_helps_the_test_to_land()
    {
        var punch = new PowerDefinition("punch", "Punch", CombatPower.GoblinPunch, 2, 49, 49, []).WithTest();

        var scenario = Cast(punch, CombatRuleTarget.Enemies, roll: 49, specialPower: 1000);

        Assert.Equal(1000, scenario.InputMonster.Creature.Life);
        Assert.Contains(scenario.InputCombat.RecentEvents, entry => entry.Type == CombatEventType.PowerResisted);
    }

    [Fact]
    public void A_landed_power_deals_its_roll_plus_power_damage()
    {
        var punch = new PowerDefinition("punch", "Punch", CombatPower.GoblinPunch, 2, 50, 50, []).WithTest();

        var scenario = Cast(punch, CombatRuleTarget.Enemies, roll: TieRoll, specialPower: 7);

        Assert.Equal(1000 - 57, scenario.InputMonster.Creature.Life);
    }

    [Fact]
    public void A_heal_that_makes_no_test_heals_power_damage_more()
    {
        var heal = new PowerDefinition("heal", "Heal", CombatPower.Heal, 2, 10, 10, []);
        var scenario = HeroCasting(heal, CombatRuleTarget.Self, new FixedRandomSource(10), combat: PowerRules);
        scenario.InputHero.Creature.TakeDamage(500);
        scenario.InputHero.Creature.Properties[PropertyType.SpecialPower].AddPoints(5);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(500 + 10 + 5, scenario.InputHero.Creature.Life);
    }

    [Fact]
    public void Power_damage_adds_points_to_the_scaling_of_the_effects()
    {
        var scenario = Cast(Hex("hex", PoisonId), CombatRuleTarget.Enemies, roll: 100, specialPower: 90);

        Assert.Equal(2f, Assert.Single(scenario.InputMonster.ActiveEffects).Scaling, 3);
    }

    [Fact]
    public void Power_damage_adds_to_the_margin_that_sets_the_duration()
    {
        var scenario = Cast(Hex("hex", SlowId), CombatRuleTarget.Enemies, roll: TieRoll, specialPower: 10);

        Assert.Equal(10 + 10 * 0.2f, Assert.Single(scenario.InputMonster.ActiveEffects).RemainingSeconds, 3);
    }
}
