using System.Text.Json;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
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
        var hex = new PowerDefinition("hex", "Hex", CombatPower.ApplyEffects, 2, 0, 0, []) { Effects = [new(SlowId, 1)] };

        Assert.Throws<ArgumentException>(() => new PowerCatalog([hex]));
        Assert.True(new PowerCatalog([hex.WithTest()]).Contains("hex"));
    }

    [Fact]
    public void A_power_that_only_applies_effects_needs_an_effect()
    {
        var hex = new PowerDefinition("hex", "Hex", CombatPower.ApplyEffects, 2, 0, 0, []).WithTest();

        Assert.Throws<ArgumentException>(() => new PowerCatalog([hex]));
    }

    [Fact]
    public void A_damaging_technique_needs_a_resistance_and_a_spell_does_not()
    {
        var technique = Damage().WithTest() with { Resistance = null };

        Assert.Throws<ArgumentException>(() => new PowerCatalog([technique]));
        Assert.True(new PowerCatalog([technique with { Category = PowerCategory.Spell }]).Contains("punch"));
    }

    [Theory]
    [InlineData(SkillType.Reflex)]
    [InlineData(SkillType.Military)]
    [InlineData(SkillType.Vigor)]
    [InlineData(SkillType.Awareness)]
    public void A_technique_can_be_resisted_with_four_skills(SkillType resistance)
    {
        var power = Damage().WithTest(resistance: resistance);

        Assert.Equal(resistance, new PowerCatalog([power]).Get(CombatPower.GoblinPunch, "punch").ResistanceSkill);
    }

    [Fact]
    public void A_technique_cannot_be_resisted_with_resist_spells_or_any_other_skill()
    {
        Assert.Throws<ArgumentException>(() => new PowerCatalog([Damage().WithTest(resistance: SkillType.ResistSpells)]));
        Assert.Throws<ArgumentException>(() => new PowerCatalog([Damage().WithTest(resistance: SkillType.Mining)]));
    }

    [Fact]
    public void A_spell_is_always_resisted_with_resist_spells()
    {
        var spell = Damage().WithTest() with { Category = PowerCategory.Spell };

        Assert.Equal(SkillType.ResistSpells, spell.ResistanceSkill);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void A_power_applies_only_tiers_an_effect_can_have(int tier)
    {
        var hex = Hex("hex", SlowId, tier);

        Assert.Throws<ArgumentException>(() => new PowerCatalog([hex]));
    }

    [Fact]
    public void The_game_checks_that_the_effects_of_a_power_exist_with_that_tier()
    {
        var unknown = new PowerCatalog([Hex("hex", "missing")]);
        var tooHigh = new PowerCatalog([Hex("hex", SlowId, tier: 3)]);
        var fine = new PowerCatalog([Hex("hex", SlowId, tier: 2)]);

        Assert.Throws<InvalidOperationException>(() => unknown.ValidateEffects(Catalog));
        Assert.Throws<InvalidOperationException>(() => tooHigh.ValidateEffects(Catalog));
        fine.ValidateEffects(Catalog);
    }

    [Fact]
    public void A_technique_with_a_harmful_effect_needs_a_resistance_but_one_with_a_beneficial_effect_does_not()
    {
        var harmful = Hex("hex", SlowId) with { Resistance = null };
        var beneficial = Hex("boon", HasteId) with { Resistance = null };

        Assert.Throws<InvalidOperationException>(() => new PowerCatalog([harmful]).ValidateEffects(Catalog));
        new PowerCatalog([beneficial]).ValidateEffects(Catalog);
    }

    [Fact]
    public void The_powers_file_reads_the_category_test_resistance_and_effects()
    {
        var json = """
            {"id":"hex","name":"Hex","category":"Technique","behavior":"ApplyEffects","testSkill":"Wrestling","testAttribute":"Strength",
             "resistance":"Vigor","castingTime":4,"minimum":0,"maximum":0,"terms":[],"effects":[{"effectId":"slow-id","tier":2}]}
            """;

        var power = JsonSerializer.Deserialize<PowerDefinition>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        Assert.Equal((PowerCategory.Technique, CombatPower.ApplyEffects, SkillType.Wrestling, AttributeType.Strength, SkillType.Vigor),
            (power.Category, power.Behavior, power.TestSkill, power.TestAttribute, power.Resistance));
        Assert.Equal([new PowerEffect(SlowId, 2)], power.Effects);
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
        Assert.False(new PowerTestConfig(new Dictionary<SkillType, AttributeType>(), 50).IsValid());
        Assert.False((PowerTestConfig.Default with { SecondsPerMarginPoint = 0 }).IsValid());
        Assert.True(PowerTestConfig.Default.IsValid());
    }

    [Fact]
    public void An_effect_lasts_its_minimum_duration_plus_the_seconds_per_point_of_margin()
    {
        Assert.Equal(25, PowerTestConfig.Default.GetDuration(10, 75), 3);
        Assert.Equal(10, PowerTestConfig.Default.GetDuration(10, 0));
    }
}
