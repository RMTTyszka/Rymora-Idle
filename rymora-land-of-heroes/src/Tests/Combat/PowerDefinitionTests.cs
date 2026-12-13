using System.Text.Json;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class PowerDefinitionTests
{
    private static PowerDefinition Damage() => new("punch", "Punch", CombatPower.GoblinPunch, 2, 5, 5, []);

    [Fact]
    public void A_heal_needs_no_test_and_no_resistance()
    {
        var catalog = new PowerCatalog([new PowerDefinition("mend", "Mend", CombatPower.Heal, 2, 5, 5, [], Category: PowerCategory.Spell)]);

        Assert.True(catalog.Get(CombatPower.Heal, "mend").IsComplete);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(SkillType.Wrestling, null)]
    [InlineData(null, AttributeType.Strength)]
    public void A_damage_power_needs_its_test_skill_and_attribute(SkillType? skill, AttributeType? attribute)
    {
        var power = Damage() with { TestSkill = skill, TestAttribute = attribute, Resistance = SkillType.Military };

        Assert.Throws<ArgumentException>(() => new PowerCatalog([power]));
        Assert.False(power.IsComplete);
    }

    [Fact]
    public void A_power_with_effects_needs_its_test_even_when_it_does_not_damage()
    {
        var hex = new PowerDefinition("hex", "Hex", CombatPower.ApplyEffects, 2, 0, 0, []) { Effects = [new(SlowId)] };

        Assert.Throws<ArgumentException>(() => new PowerCatalog([hex]));
        Assert.True(new PowerCatalog([hex.WithTest()]).Contains("hex"));
    }

    [Fact]
    public void A_power_that_only_applies_effects_needs_an_effect()
    {
        var hex = new PowerDefinition("hex", "Hex", CombatPower.ApplyEffects, 2, 0, 0, []).WithTest();

        Assert.Throws<ArgumentException>(() => new PowerCatalog([hex]));
    }

    [Theory]
    [InlineData(PowerCategory.Technique)]
    [InlineData(PowerCategory.Spell)]
    public void A_damaging_power_needs_a_resistance(PowerCategory category)
    {
        var power = Damage().WithTest() with { Resistance = null, Category = category };

        Assert.Throws<ArgumentException>(() => new PowerCatalog([power]));
    }

    [Theory]
    [InlineData(SkillType.ResistSpells)]
    [InlineData(SkillType.Reflex)]
    [InlineData(SkillType.Military)]
    [InlineData(SkillType.Vigor)]
    [InlineData(SkillType.Awareness)]
    public void A_power_can_be_resisted_with_any_of_the_five_resistances(SkillType resistance)
    {
        foreach (var category in Enum.GetValues<PowerCategory>())
        {
            var power = Damage().WithTest(resistance: resistance) with { Category = category };

            Assert.Equal(resistance, new PowerCatalog([power]).Get(CombatPower.GoblinPunch, "punch").Resistance);
        }
    }

    [Fact]
    public void A_power_cannot_be_resisted_with_another_skill()
    {
        Assert.Throws<ArgumentException>(() => new PowerCatalog([Damage().WithTest(resistance: SkillType.Mining)]));
    }

    [Fact]
    public void A_power_that_only_applies_effects_needs_no_resistance()
    {
        var boon = Boon("boon", HasteId);

        Assert.Null(new PowerCatalog([boon]).Get(CombatPower.ApplyEffects, "boon").Resistance);
    }

    [Fact]
    public void The_game_checks_that_the_effects_of_a_power_exist()
    {
        var unknown = new PowerCatalog([Hex("hex", "missing")]);
        var fine = new PowerCatalog([Hex("hex", SlowId)]);

        Assert.Throws<InvalidOperationException>(() => unknown.ValidateEffects(Catalog));
        fine.ValidateEffects(Catalog);
    }

    [Fact]
    public void A_power_aimed_at_the_caster_only_can_be_used_on_self_alone()
    {
        var free = Boon("boon", HasteId);
        var caster = free with { Target = PowerTarget.Caster };

        Assert.Equal([CombatRuleTarget.Self, CombatRuleTarget.Allies, CombatRuleTarget.Enemies], free.AllowedTargets);
        Assert.Equal([CombatRuleTarget.Self], caster.AllowedTargets);
    }

    [Fact]
    public void A_power_that_damages_cannot_be_aimed_at_the_caster_only()
    {
        var power = Damage().WithTest() with { Target = PowerTarget.Caster };

        Assert.Throws<ArgumentException>(() => new PowerCatalog([power]));
    }

    [Fact]
    public void A_heal_aimed_at_the_caster_only_cannot_go_to_allies()
    {
        var heal = new PowerDefinition("mend", "Mend", CombatPower.Heal, 2, 5, 5, [], Category: PowerCategory.Spell, Target: PowerTarget.Caster);

        Assert.Equal([CombatRuleTarget.Self], heal.AllowedTargets);
    }

    [Fact]
    public void A_hero_cannot_use_a_rule_that_aims_a_caster_only_power_elsewhere()
    {
        var catalog = new PowerCatalog([Boon("boon", HasteId) with { Target = PowerTarget.Caster }]);
        var knowledge = new CombatKnowledge();
        knowledge.LearnPower("boon");
        knowledge.LearnCondition(CombatRuleCondition.Always);

        Assert.True(knowledge.Allows(new(CombatPower.ApplyEffects, CombatRuleTarget.Self, CombatRuleCondition.Always, PowerId: "boon"), catalog));
        Assert.False(knowledge.Allows(new(CombatPower.ApplyEffects, CombatRuleTarget.Allies, CombatRuleCondition.Always, PowerId: "boon"), catalog));
        Assert.False(knowledge.Allows(new(CombatPower.ApplyEffects, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: "boon"), catalog));
    }

    [Fact]
    public void The_powers_file_reads_the_category_test_resistance_effects_and_cost()
    {
        var json = """
            {"id":"hex","name":"Hex","category":"Technique","behavior":"ApplyEffects","testSkill":"Wrestling","testAttribute":"Strength",
             "resistance":"Vigor","target":"Caster","castingTime":4,"minimum":0,"maximum":0,"terms":[],"effects":[{"effectId":"slow-id"}],
             "spiritPointCost":0,"materialCost":{"kind":"Herb","quantity":2}}
            """;

        var power = JsonSerializer.Deserialize<PowerDefinition>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        Assert.Equal((PowerCategory.Technique, CombatPower.ApplyEffects, SkillType.Wrestling, AttributeType.Strength, SkillType.Vigor, PowerTarget.Caster),
            (power.Category, power.Behavior, power.TestSkill, power.TestAttribute, power.Resistance, power.Target));
        Assert.Equal([new PowerEffect(SlowId)], power.Effects);
        Assert.Equal(0, power.SpiritPointCost);
        Assert.Equal(new PowerMaterialCost(MaterialKind.Herb, 2), power.MaterialCost);
        PowerCatalog.Validate(power);
    }

    [Fact]
    public void Resistance_skills_are_paired_with_their_attribute_in_the_configuration()
    {
        var tests = TestObjectMother.CreateGameConfig().Combat.PowerTests;

        Assert.Equal(
            [AttributeType.Wisdom, AttributeType.Agility, AttributeType.Strength, AttributeType.Vitality, AttributeType.Intuition],
            new[] { SkillType.ResistSpells, SkillType.Reflex, SkillType.Military, SkillType.Vigor, SkillType.Awareness }
                .Select(tests.GetResistanceAttribute));
    }

    [Fact]
    public void Power_test_settings_must_pair_every_resistance_and_have_positive_seconds_per_margin_point()
    {
        Assert.False(new PowerTestConfig(new Dictionary<SkillType, AttributeType>(), 50, 100).IsValid());
        Assert.False((PowerTestConfig.Default with { SecondsPerMarginPoint = 0 }).IsValid());
        Assert.False((PowerTestConfig.Default with { EffectScalingPoints = 0 }).IsValid());
        Assert.True(PowerTestConfig.Default.IsValid());
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(100, 2)]
    [InlineData(150, 2.5f)]
    public void Effect_scaling_is_one_plus_the_caster_points_over_the_scaling_points(float points, float expected)
    {
        Assert.Equal(expected, PowerTestConfig.Default.GetEffectScaling(points));
    }

    [Fact]
    public void An_effect_lasts_its_minimum_duration_plus_the_seconds_per_point_of_margin()
    {
        Assert.Equal(25, PowerTestConfig.Default.GetDuration(10, 75), 3);
        Assert.Equal(10, PowerTestConfig.Default.GetDuration(10, 0));
    }
}
