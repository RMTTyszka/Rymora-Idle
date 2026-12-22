using System.Text.Json;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

/// <summary>How the bonuses of the effects add up: by type, and Innate bonuses always add up.</summary>
public sealed class EffectBonusTypeTests
{
    /// <summary>A timed effect that the source gave this bonus type; the effect itself has none.</summary>
    private static ActiveEffect Typed(string id, BonusType? type, PropertyType property, float value, Combatant source) =>
        new(PropertyEffect(id, property, value), 1, 10, source, bonusType: type);

    private static EffectDefinition Innate(string id, PropertyType property, float value) => PropertyEffect(id, property, value);

    private static float Threat(Combatant bearer) => bearer.GetProperty(PropertyType.Threat);

    [Fact]
    public void Bonuses_of_different_types_add_up()
    {
        var bearer = QuietFighter("Bearer");
        var baseline = Threat(bearer);

        bearer.ApplyEffect(Typed("spell", BonusType.Magic, PropertyType.Threat, 10, bearer));
        bearer.ApplyEffect(Typed("meal", BonusType.Food, PropertyType.Threat, 4, bearer));

        Assert.Equal(baseline + 14, Threat(bearer));
    }

    [Fact]
    public void Within_one_type_only_the_highest_bonus_and_the_worst_penalty_count()
    {
        var bearer = QuietFighter("Bearer");
        var baseline = Threat(bearer);

        bearer.ApplyEffect(Typed("small", BonusType.Magic, PropertyType.Threat, 4, bearer));
        bearer.ApplyEffect(Typed("big", BonusType.Magic, PropertyType.Threat, 10, bearer));
        bearer.ApplyEffect(Typed("curse", BonusType.Magic, PropertyType.Threat, -3, bearer));
        bearer.ApplyEffect(Typed("hex", BonusType.Magic, PropertyType.Threat, -8, bearer));

        Assert.Equal(baseline + 10 - 8, Threat(bearer));
    }

    [Fact]
    public void Innate_effects_always_add_up_and_add_to_the_other_types()
    {
        var first = Innate("stance", PropertyType.Threat, 20);
        var second = Innate("race", PropertyType.Threat, 5);
        var creature = QuietFighter("Bearer").Creature;
        var baseline = Threat(new Combatant(creature));
        var bearer = new Combatant(creature, [first, second]);

        bearer.ApplyEffect(Typed("spell", BonusType.Magic, PropertyType.Threat, 10, bearer));

        Assert.Equal(baseline + 20 + 5 + 10, Threat(bearer));
    }

    [Fact]
    public void An_innate_penalty_adds_to_the_other_innate_effects()
    {
        var creature = QuietFighter("Bearer").Creature;
        var baseline = Threat(new Combatant(creature));

        var bearer = new Combatant(creature, [Innate("a", PropertyType.Threat, 20), Innate("b", PropertyType.Threat, -5)]);

        Assert.Equal(baseline + 15, Threat(bearer));
    }

    [Fact]
    public void Effects_with_no_type_yet_keep_only_the_highest_bonus_and_the_worst_penalty()
    {
        var bearer = QuietFighter("Bearer");
        var baseline = Threat(bearer);

        bearer.ApplyEffect(Typed("a", null, PropertyType.Threat, 4, bearer));
        bearer.ApplyEffect(Typed("b", null, PropertyType.Threat, 10, bearer));

        Assert.Equal(baseline + 10, Threat(bearer));
    }

    [Fact]
    public void Attribute_modifiers_follow_the_same_rule()
    {
        var creature = QuietFighter("Bearer").Creature;
        var baseline = new Combatant(creature).GetAttributePoints(AttributeType.Strength);
        var bearer = new Combatant(creature, [AttributeEffect("innate-a", AttributeType.Strength, 3), AttributeEffect("innate-b", AttributeType.Strength, 2)]);

        bearer.ApplyEffect(new ActiveEffect(AttributeEffect("magic-a", AttributeType.Strength, 4), 1, 10, bearer, bonusType: BonusType.Magic));
        bearer.ApplyEffect(new ActiveEffect(AttributeEffect("magic-b", AttributeType.Strength, 6), 1, 10, bearer, bonusType: BonusType.Magic));
        bearer.ApplyEffect(new ActiveEffect(AttributeEffect("food", AttributeType.Strength, 1), 1, 10, bearer, bonusType: BonusType.Food));

        Assert.Equal(baseline + 3 + 2 + 6 + 1, bearer.GetAttributePoints(AttributeType.Strength));
    }

    [Fact]
    public void A_passive_effect_adds_to_a_timed_effect_on_the_same_property()
    {
        var bulwark = Innate("bulwark-effect", PropertyType.Threat, 20);
        var creature = QuietFighter("Bearer").Creature;
        var baseline = Threat(new Combatant(creature));
        var bearer = new Combatant(creature, [bulwark]);

        bearer.ApplyEffect(Typed("sturdy", BonusType.Magic, PropertyType.Threat, 10, bearer));

        Assert.Equal(baseline + 30, Threat(bearer));
    }

    [Fact]
    public void An_effect_takes_the_bonus_type_of_the_power_that_applies_it()
    {
        var power = Hex("hex", SlowId) with { BonusType = BonusType.Food };
        var scenario = HeroCasting(power, CombatRuleTarget.Enemies, new FixedRandomSource(100));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(BonusType.Food, Assert.Single(scenario.InputMonster.ActiveEffects).BonusType);
    }

    [Fact]
    public void An_effect_from_a_power_with_no_bonus_type_has_none()
    {
        var scenario = HeroCasting(Hex("hex", SlowId), CombatRuleTarget.Enemies, new FixedRandomSource(100));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Null(Assert.Single(scenario.InputMonster.ActiveEffects).BonusType);
    }

    [Fact]
    public void The_same_effect_from_another_source_replaces_the_one_the_bearer_has_with_its_own_type()
    {
        var bearer = QuietFighter("Bearer");
        var baseline = Threat(bearer);
        bearer.ApplyEffect(Typed("regen", BonusType.Food, PropertyType.Threat, 4, bearer));

        bearer.ApplyEffect(Typed("regen", BonusType.Magic, PropertyType.Threat, 6, bearer));

        Assert.Equal(BonusType.Magic, Assert.Single(bearer.ActiveEffects).BonusType);
        Assert.Equal(baseline + 6, Threat(bearer));
    }

    [Fact]
    public void A_passive_power_cannot_have_a_bonus_type()
    {
        var stance = new PowerDefinition("stance", "Stance", CombatPower.Passive, 0, 0, 0, [])
            { PassiveCategory = PassiveCategory.BattleStance, Effects = [new("e")], BonusType = BonusType.Magic };

        Assert.Throws<ArgumentException>(() => PowerCatalog.Validate(stance));
        PowerCatalog.Validate(stance with { BonusType = null });
    }

    [Fact]
    public void The_powers_file_reads_the_bonus_type()
    {
        var power = JsonSerializer.Deserialize<PowerDefinition>(
            """{"id":"hex","name":"Hex","behavior":"ApplyEffects","testSkill":"Wrestling","testAttribute":"Strength","castingTime":4,"minimum":0,"maximum":0,"terms":[],"bonusType":"Magic","effects":[{"effectId":"slow-id"}]}""",
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        Assert.Equal(BonusType.Magic, power.BonusType);
        PowerCatalog.Validate(power);
    }
}
