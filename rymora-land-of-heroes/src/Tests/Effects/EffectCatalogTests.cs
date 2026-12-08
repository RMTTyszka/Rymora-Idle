using System.Text.Json;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Effects;

public sealed class EffectCatalogTests
{
    private static EffectDefinition Effect(params EffectTier[] tiers) => new("effect-id", "Effect", EffectNature.Harmful, tiers);

    private static EffectTier Tier(params EffectPart[] parts) => new(10, parts);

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
        Assert.Throws<ArgumentException>(() => new EffectCatalog([Effect(Tier()), Effect(Tier()) with { Id = "EFFECT-ID" }]));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void A_catalog_rejects_an_effect_without_id_or_name(string blank)
    {
        Assert.Throws<ArgumentException>(() => new EffectCatalog([Effect(Tier()) with { Id = blank }]));
        Assert.Throws<ArgumentException>(() => new EffectCatalog([Effect(Tier()) with { Name = blank }]));
    }

    [Fact]
    public void An_effect_has_between_one_and_four_tiers()
    {
        Assert.Throws<ArgumentException>(() => new EffectCatalog([Effect()]));
        Assert.Throws<ArgumentException>(() => new EffectCatalog([Effect(Tier(), Tier(), Tier(), Tier(), Tier())]));
        Assert.Equal(4, new EffectCatalog([Effect(Tier(), Tier(), Tier(), Tier())]).Get("effect-id").Tiers.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(float.NaN)]
    public void A_tier_needs_a_positive_minimum_duration(float duration)
    {
        Assert.Throws<ArgumentException>(() => new EffectCatalog([Effect(new EffectTier(duration, []))]));
    }

    [Theory]
    [InlineData(PropertyType.Life)]
    [InlineData(PropertyType.SpiritPoints)]
    [InlineData(PropertyType.ValiantPoints)]
    [InlineData(PropertyType.Reaction)]
    public void Properties_without_a_function_cannot_be_modified(PropertyType property)
    {
        Assert.Throws<ArgumentException>(() => new EffectCatalog([Effect(Tier(new PropertyModifierPart(property, 1)))]));
    }

    [Theory]
    [InlineData(PropertyType.PowerAttack)]
    [InlineData(PropertyType.PowerDefense)]
    [InlineData(PropertyType.AttackSpeed)]
    public void Properties_with_a_function_can_be_modified_by_a_bonus_or_a_penalty(PropertyType property)
    {
        var catalog = new EffectCatalog([Effect(Tier(new PropertyModifierPart(property, -2)), Tier(new PropertyModifierPart(property, 3)))]);

        Assert.Equal(2, catalog.Get("effect-id").Tiers.Count);
    }

    [Fact]
    public void A_property_modifier_must_be_finite()
    {
        Assert.False(new PropertyModifierPart(PropertyType.Hit, float.PositiveInfinity).IsValid());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Damage_on_attack_must_be_positive(float damage)
    {
        Assert.False(new DamageOnAttackPart(damage).IsValid());
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(101, 2)]
    [InlineData(10, 0)]
    [InlineData(10, float.NaN)]
    public void Damage_over_time_needs_a_percent_up_to_one_hundred_and_a_positive_interval(float percent, float interval)
    {
        Assert.False(new DamageOverTimePart(percent, interval).IsValid());
    }

    [Fact]
    public void Damage_over_time_takes_a_percent_of_maximum_life()
    {
        Assert.Equal(100, new DamageOverTimePart(10, 2).DamageFor(1000));
    }

    [Fact]
    public void Tiers_are_shown_as_roman_numerals()
    {
        Assert.Equal("Slow I", EffectObjectMother.Slow.Label(1));
        Assert.Equal("Slow II", EffectObjectMother.Slow.Label(2));
        Assert.Equal(["I", "II", "III", "IV"], Enumerable.Range(1, 4).Select(RomanNumeral.Of));
    }

    [Fact]
    public void An_effect_has_no_tier_beyond_the_ones_it_defines()
    {
        Assert.True(EffectObjectMother.Slow.HasTier(2));
        Assert.False(EffectObjectMother.Slow.HasTier(3));
        Assert.False(EffectObjectMother.Slow.HasTier(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => EffectObjectMother.Slow.GetTier(3));
    }

    [Fact]
    public void The_catalog_file_reads_every_kind_of_part_whatever_the_order_of_their_fields()
    {
        var json = """
            [{"id":"e1","name":"Mixed","nature":"Harmful","tiers":[{"minimumDuration":8,"parts":[
              {"kind":"PropertyModifier","property":"Hit","value":-4},
              {"value":5,"damage":2,"kind":"DamageOnAttack"},
              {"percentOfMaxLife":5,"intervalSeconds":3,"kind":"DamageOverTime"}]}]}]
            """;
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, AllowOutOfOrderMetadataProperties = true };

        var effect = new EffectCatalog(JsonSerializer.Deserialize<List<EffectDefinition>>(json, options)!).Get("e1");

        Assert.Equal(
            [new PropertyModifierPart(PropertyType.Hit, -4), new DamageOnAttackPart(2), new DamageOverTimePart(5, 3)],
            effect.Tiers[0].Parts);
        Assert.Equal(EffectNature.Harmful, effect.Nature);
    }
}
