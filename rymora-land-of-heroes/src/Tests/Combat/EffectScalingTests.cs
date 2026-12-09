using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

/// <summary>
/// The caster has 5 points in each skill and attribute, so the test of Hex (Wrestling and Strength) is worth 10 points and
/// scales an effect by 1.1. Adding 90 points to Wrestling makes it 100 points and a scaling of 2. A roll of 100 beats the
/// target's fixed 60 and the difficulty of a beneficial effect.
/// </summary>
public sealed class EffectScalingTests
{
    private static CastingScenario Cast(PowerDefinition power, CombatRuleTarget target, int wrestlingPoints = 0)
    {
        var scenario = HeroCasting(power, target, new SequenceRandomSource(100));
        scenario.InputHero.Creature.Skills[SkillType.Wrestling].AddPoints(wrestlingPoints);
        scenario.InputCombat.RunTurn(scenario.InputCastingTime);
        return scenario;
    }

    private static ActiveEffect Applied(Combatant bearer) => Assert.Single(bearer.ActiveEffects);

    [Theory]
    [InlineData(0, 1.1f)]
    [InlineData(90, 2f)]
    [InlineData(190, 3f)]
    public void The_caster_points_in_the_test_skill_and_attribute_set_how_much_the_effect_scales(int extraPoints, float scaling)
    {
        var scenario = Cast(Hex("hex", PoisonId), CombatRuleTarget.Enemies, extraPoints);

        Assert.Equal(scaling, Applied(scenario.InputMonster).Scaling, 3);
    }

    [Fact]
    public void Damage_on_attack_is_multiplied_by_the_scaling()
    {
        var scenario = Cast(Hex("hex", PoisonId), CombatRuleTarget.Enemies, wrestlingPoints: 90);

        Assert.Equal(6, Assert.Single(Applied(scenario.InputMonster).Parts<DamageOnAttackPart>()).Damage, 3);
    }

    [Fact]
    public void A_percent_of_maximum_life_over_time_amount_is_multiplied_by_the_scaling()
    {
        var scenario = Cast(Hex("hex", BurnId), CombatRuleTarget.Enemies, wrestlingPoints: 90);

        var burn = Assert.Single(Applied(scenario.InputMonster).Parts<DamageOverTimePart>());
        Assert.Equal((OverTimeMode.PercentOfMaxLife, 20f), (burn.Mode, burn.Amount));
    }

    [Fact]
    public void A_fixed_over_time_amount_is_multiplied_by_the_scaling()
    {
        var scenario = Cast(Hex("hex", BleedId), CombatRuleTarget.Enemies, wrestlingPoints: 90);

        var bleed = Assert.Single(Applied(scenario.InputMonster).Parts<DamageOverTimePart>());
        Assert.Equal((OverTimeMode.Fixed, 60f), (bleed.Mode, bleed.Amount));
    }

    [Fact]
    public void A_beneficial_heal_over_time_scales_too()
    {
        var mending = Boon("mending", MendingId) with { TestSkill = SkillType.Wrestling, TestAttribute = AttributeType.Strength };

        var scenario = Cast(mending, CombatRuleTarget.Self, wrestlingPoints: 90);

        Assert.Equal(60, Assert.Single(Applied(scenario.InputHero).Parts<HealOverTimePart>()).Amount, 3);
    }

    [Fact]
    public void A_property_modifier_does_not_scale()
    {
        var scenario = Cast(Hex("hex", SlowId), CombatRuleTarget.Enemies, wrestlingPoints: 90);

        Assert.Equal(-0.5f, Assert.Single(Applied(scenario.InputMonster).Parts<PropertyModifierPart>()).Value);
    }

    [Fact]
    public void The_scaling_is_fixed_when_the_effect_is_applied_and_does_not_follow_later_gains_of_the_caster()
    {
        var scenario = Cast(Hex("hex", PoisonId), CombatRuleTarget.Enemies);
        var effect = Applied(scenario.InputMonster);

        scenario.InputHero.Creature.Skills[SkillType.Wrestling].AddPoints(500);

        Assert.Equal(1.1f, effect.Scaling, 3);
        Assert.Equal(3.3f, Assert.Single(effect.Parts<DamageOnAttackPart>()).Damage, 3);
    }

    [Fact]
    public void Applying_a_weaker_version_of_an_effect_the_target_has_replaces_it()
    {
        var scenario = HeroCasting(Hex("hex", PoisonId), CombatRuleTarget.Enemies, new SequenceRandomSource(100));
        scenario.InputMonster.ApplyEffect(Active(Poison, 50, scenario.InputHero, scaling: 3));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(1.1f, Applied(scenario.InputMonster).Scaling, 3);
    }
}
