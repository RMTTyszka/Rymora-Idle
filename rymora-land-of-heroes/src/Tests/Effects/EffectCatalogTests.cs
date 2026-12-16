using RymoraLandOfHeroes.Core.Combat;
using System.Text.Json;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Effects;

public sealed class EffectCatalogTests
{
    private static EffectDefinition Effect(params EffectPart[] parts) => new("effect-id", "Effect", 10, parts);

    [Fact]
    public void A_catalog_finds_effects_by_id_ignoring_case()
    {
        var catalog = EffectObjectMother.Catalog;

        Assert.Same(EffectObjectMother.Slow, catalog.Find("SLOW-ID"));
        Assert.True(catalog.Contains(EffectObjectMother.BurnId));
        Assert.Null(catalog.Find("missing"));
        Assert.Throws<InvalidOperationException>(() => catalog.Get("missing"));
    }

    [Fact]
    public void An_empty_catalog_is_valid()
    {
        Assert.Empty(new EffectCatalog([]).All);
    }

    [Fact]
    public void A_catalog_rejects_duplicate_ids()
    {
        Assert.Throws<ArgumentException>(() => new EffectCatalog([Effect(), Effect() with { Id = "EFFECT-ID" }]));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void A_catalog_rejects_an_effect_without_id_or_name(string blank)
    {
        Assert.Throws<ArgumentException>(() => new EffectCatalog([Effect() with { Id = blank }]));
        Assert.Throws<ArgumentException>(() => new EffectCatalog([Effect() with { Name = blank }]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(float.NaN)]
    public void An_effect_needs_a_positive_minimum_duration(float duration)
    {
        Assert.Throws<ArgumentException>(() => new EffectCatalog([Effect() with { MinimumDuration = duration }]));
    }

    [Theory]
    [InlineData(PropertyType.Life)]
    [InlineData(PropertyType.SpiritPoints)]
    [InlineData(PropertyType.ValiantPoints)]
    [InlineData(PropertyType.Reaction)]
    public void Properties_without_a_function_cannot_be_modified(PropertyType property)
    {
        Assert.Throws<ArgumentException>(() => new EffectCatalog([Effect(new PropertyModifierPart(property, 1))]));
    }

    [Theory]
    [InlineData(PropertyType.SpecialHit)]
    [InlineData(PropertyType.PowerDefense)]
    [InlineData(PropertyType.AttackSpeed)]
    public void Properties_with_a_function_can_be_modified_by_a_bonus_or_a_penalty(PropertyType property)
    {
        var catalog = new EffectCatalog([Effect(new PropertyModifierPart(property, -2), new PropertyModifierPart(property, 3))]);

        Assert.Equal(2, catalog.Get("effect-id").Parts.Count);
    }

    [Fact]
    public void A_property_modifier_must_be_finite()
    {
        Assert.False(new PropertyModifierPart(PropertyType.Hit, float.PositiveInfinity).IsValid());
    }

    [Theory]
    [InlineData(AttributeType.Strength)]
    [InlineData(AttributeType.Agility)]
    [InlineData(AttributeType.Vitality)]
    [InlineData(AttributeType.Wisdom)]
    [InlineData(AttributeType.Intuition)]
    [InlineData(AttributeType.Charisma)]
    public void Every_attribute_can_be_modified_by_a_bonus_or_a_penalty(AttributeType attribute)
    {
        var catalog = new EffectCatalog([Effect(new AttributeModifierPart(attribute, -2), new AttributeModifierPart(attribute, 3))]);

        Assert.Equal(2, catalog.Get("effect-id").Parts.Count);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void An_attribute_modifier_must_be_finite(float value)
    {
        Assert.False(new AttributeModifierPart(AttributeType.Strength, value).IsValid());
        Assert.False(new AttributeModifierPart((AttributeType)99, 1).IsValid());
    }

    [Fact]
    public void A_restriction_does_not_scale()
    {
        var restriction = new RestrictionPart(CannotUseTechniques: true);

        Assert.True(restriction.IsValid());
        Assert.Same(restriction, restriction.Scaled(3));
    }

    [Theory]
    [InlineData(PowerCategory.Spell, true)]
    [InlineData(PowerCategory.Technique, false)]
    public void A_restriction_blocks_each_power_category_on_its_own(PowerCategory category, bool blocked)
    {
        Assert.Equal(blocked, new RestrictionPart(CannotCastSpells: true).BlocksPowers(category));
    }

    [Fact]
    public void An_attribute_modifier_does_not_scale()
    {
        var modifier = new AttributeModifierPart(AttributeType.Wisdom, 4);

        Assert.Same(modifier, modifier.Scaled(3));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Damage_on_attack_must_be_positive(float damage)
    {
        Assert.False(new DamageOnAttackPart(damage, DamageType.Poison).IsValid());
    }

    [Theory]
    [InlineData(OverTimeMode.PercentOfMaxLife, 0, 2)]
    [InlineData(OverTimeMode.PercentOfMaxLife, 101, 2)]
    [InlineData(OverTimeMode.PercentOfMaxLife, 10, 0)]
    [InlineData(OverTimeMode.PercentOfMaxLife, 10, float.NaN)]
    [InlineData(OverTimeMode.Fixed, 0, 2)]
    [InlineData(OverTimeMode.Fixed, -5, 2)]
    [InlineData(OverTimeMode.Fixed, float.PositiveInfinity, 2)]
    [InlineData(OverTimeMode.Fixed, 5, 0)]
    [InlineData((OverTimeMode)9, 5, 2)]
    public void An_over_time_part_needs_a_positive_amount_and_interval_and_a_percent_up_to_one_hundred(OverTimeMode mode, float amount, float interval)
    {
        Assert.False(new DamageOverTimePart(mode, amount, interval, DamageType.Fire).IsValid());
        Assert.False(new HealOverTimePart(mode, amount, interval).IsValid());
    }

    [Theory]
    [InlineData(OverTimeMode.PercentOfMaxLife, 100)]
    [InlineData(OverTimeMode.Fixed, 500)]
    public void An_over_time_part_accepts_a_full_percent_or_any_positive_fixed_amount(OverTimeMode mode, float amount)
    {
        Assert.True(new DamageOverTimePart(mode, amount, 2, DamageType.Fire).IsValid());
        Assert.True(new HealOverTimePart(mode, amount, 2).IsValid());
    }

    [Fact]
    public void An_over_time_part_moves_a_percent_of_maximum_life_or_a_fixed_amount()
    {
        Assert.Equal(100, new DamageOverTimePart(OverTimeMode.PercentOfMaxLife, 10, 2, DamageType.Fire).AmountFor(1000));
        Assert.Equal(25, new HealOverTimePart(OverTimeMode.Fixed, 25, 2).AmountFor(1000));
    }

    [Fact]
    public void Damage_on_attack_and_over_time_parts_scale_with_the_multiplier_in_both_modes()
    {
        Assert.Equal(new DamageOnAttackPart(6, DamageType.Poison), new DamageOnAttackPart(3, DamageType.Poison).Scaled(2));
        Assert.Equal(new DamageOverTimePart(OverTimeMode.PercentOfMaxLife, 15, 2, DamageType.Fire), new DamageOverTimePart(OverTimeMode.PercentOfMaxLife, 10, 2, DamageType.Fire).Scaled(1.5f));
        Assert.Equal(new DamageOverTimePart(OverTimeMode.Fixed, 60, 2, DamageType.Fire), new DamageOverTimePart(OverTimeMode.Fixed, 30, 2, DamageType.Fire).Scaled(2));
        Assert.Equal(new HealOverTimePart(OverTimeMode.PercentOfMaxLife, 20, 2), new HealOverTimePart(OverTimeMode.PercentOfMaxLife, 10, 2).Scaled(2));
        Assert.Equal(new HealOverTimePart(OverTimeMode.Fixed, 45, 2), new HealOverTimePart(OverTimeMode.Fixed, 30, 2).Scaled(1.5f));
    }

    [Fact]
    public void A_property_modifier_does_not_scale()
    {
        var modifier = new PropertyModifierPart(PropertyType.Hit, -4);

        Assert.Same(modifier, modifier.Scaled(3));
    }

    [Fact]
    public void The_catalog_file_reads_every_kind_of_part_whatever_the_order_of_their_fields()
    {
        var json = """
            [{"id":"e1","name":"Mixed","nature":"Harmful","minimumDuration":8,"parts":[
              {"kind":"PropertyModifier","property":"Hit","value":-4},
              {"value":3,"attribute":"Strength","kind":"AttributeModifier"},
              {"value":5,"damage":2,"damageType":"Poison","kind":"DamageOnAttack"},
              {"mode":"PercentOfMaxLife","amount":5,"intervalSeconds":3,"damageType":"Fire","kind":"DamageOverTime"},
              {"intervalSeconds":4,"amount":7,"mode":"Fixed","kind":"HealOverTime"},
              {"cannotCastSpells":true,"kind":"Restriction"}]}]
            """;
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, AllowOutOfOrderMetadataProperties = true };

        var effect = new EffectCatalog(JsonSerializer.Deserialize<List<EffectDefinition>>(json, options)!).Get("e1");

        Assert.Equal(
            [new PropertyModifierPart(PropertyType.Hit, -4), new AttributeModifierPart(AttributeType.Strength, 3), new DamageOnAttackPart(2, DamageType.Poison), new DamageOverTimePart(OverTimeMode.PercentOfMaxLife, 5, 3, DamageType.Fire),
             new HealOverTimePart(OverTimeMode.Fixed, 7, 4), new RestrictionPart(CannotCastSpells: true)],
            effect.Parts);
        Assert.Equal(EffectTone.Neutral, effect.Tone);
    }
}
