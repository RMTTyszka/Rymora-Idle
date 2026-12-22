using System.Text.Json;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

/// <summary>How the bonuses of the effects add up: by type, and Innate bonuses always add up.</summary>
public sealed class EffectBonusTypeTests
{
    private static EffectDefinition Typed(string id, BonusType? type, PropertyType property, float value) =>
        PropertyEffect(id, property, value) with { BonusType = type };

    private static float Threat(Combatant bearer) => bearer.GetProperty(PropertyType.Threat);

    [Fact]
    public void Bonuses_of_different_types_add_up()
    {
        var bearer = QuietFighter("Bearer");
        var baseline = Threat(bearer);

        bearer.ApplyEffect(Active(Typed("spell", BonusType.Magic, PropertyType.Threat, 10), 10, bearer));
        bearer.ApplyEffect(Active(Typed("meal", BonusType.Food, PropertyType.Threat, 4), 10, bearer));

        Assert.Equal(baseline + 14, Threat(bearer));
    }

    [Fact]
    public void Within_one_type_only_the_highest_bonus_and_the_worst_penalty_count()
    {
        var bearer = QuietFighter("Bearer");
        var baseline = Threat(bearer);

        bearer.ApplyEffect(Active(Typed("small", BonusType.Magic, PropertyType.Threat, 4), 10, bearer));
        bearer.ApplyEffect(Active(Typed("big", BonusType.Magic, PropertyType.Threat, 10), 10, bearer));
        bearer.ApplyEffect(Active(Typed("curse", BonusType.Magic, PropertyType.Threat, -3), 10, bearer));
        bearer.ApplyEffect(Active(Typed("hex", BonusType.Magic, PropertyType.Threat, -8), 10, bearer));

        Assert.Equal(baseline + 10 - 8, Threat(bearer));
    }

    [Fact]
    public void Innate_effects_always_add_up_and_add_to_the_other_types()
    {
        var first = Typed("stance", BonusType.Magic, PropertyType.Threat, 20);
        var second = Typed("race", null, PropertyType.Threat, 5);
        var creature = QuietFighter("Bearer").Creature;
        var baseline = Threat(new Combatant(creature));
        var bearer = new Combatant(creature, [first, second]);

        bearer.ApplyEffect(Active(Typed("spell", BonusType.Magic, PropertyType.Threat, 10), 10, bearer));

        Assert.Equal(baseline + 20 + 5 + 10, Threat(bearer));
    }

    [Fact]
    public void An_innate_penalty_adds_to_the_other_innate_effects()
    {
        var creature = QuietFighter("Bearer").Creature;
        var baseline = Threat(new Combatant(creature));

        var bearer = new Combatant(creature, [Typed("a", null, PropertyType.Threat, 20), Typed("b", null, PropertyType.Threat, -5)]);

        Assert.Equal(baseline + 15, Threat(bearer));
    }

    [Fact]
    public void Effects_with_no_type_yet_keep_only_the_highest_bonus_and_the_worst_penalty()
    {
        var bearer = QuietFighter("Bearer");
        var baseline = Threat(bearer);

        bearer.ApplyEffect(Active(Typed("a", null, PropertyType.Threat, 4), 10, bearer));
        bearer.ApplyEffect(Active(Typed("b", null, PropertyType.Threat, 10), 10, bearer));

        Assert.Equal(baseline + 10, Threat(bearer));
    }

    [Fact]
    public void Attribute_modifiers_follow_the_same_rule()
    {
        var creature = QuietFighter("Bearer").Creature;
        var baseline = new Combatant(creature).GetAttributePoints(AttributeType.Strength);
        var bearer = new Combatant(creature, [AttributeEffect("innate-a", AttributeType.Strength, 3), AttributeEffect("innate-b", AttributeType.Strength, 2)]);

        bearer.ApplyEffect(Active(AttributeEffect("magic-a", AttributeType.Strength, 4) with { BonusType = BonusType.Magic }, 10, bearer));
        bearer.ApplyEffect(Active(AttributeEffect("magic-b", AttributeType.Strength, 6) with { BonusType = BonusType.Magic }, 10, bearer));
        bearer.ApplyEffect(Active(AttributeEffect("food", AttributeType.Strength, 1) with { BonusType = BonusType.Food }, 10, bearer));

        Assert.Equal(baseline + 3 + 2 + 6 + 1, bearer.GetAttributePoints(AttributeType.Strength));
    }

    [Fact]
    public void A_passive_effect_adds_to_a_timed_effect_on_the_same_property()
    {
        var bulwark = Typed("bulwark-effect", null, PropertyType.Threat, 20);
        var creature = QuietFighter("Bearer").Creature;
        var baseline = Threat(new Combatant(creature));
        var bearer = new Combatant(creature, [bulwark]);

        bearer.ApplyEffect(Active(Typed("sturdy", BonusType.Magic, PropertyType.Threat, 10), 10, bearer));

        Assert.Equal(baseline + 30, Threat(bearer));
    }

    [Fact]
    public void The_effects_file_reads_the_bonus_type_and_an_effect_without_one()
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var typed = JsonSerializer.Deserialize<EffectDefinition>(
            """{"id":"a","name":"A","minimumDuration":5,"bonusType":"Food","parts":[{"kind":"PropertyModifier","property":"Threat","value":4}]}""", options)!;
        var untyped = JsonSerializer.Deserialize<EffectDefinition>(
            """{"id":"b","name":"B","minimumDuration":5,"parts":[{"kind":"PropertyModifier","property":"Threat","value":4}]}""", options)!;

        Assert.Equal((BonusType.Food, (BonusType?)null), (typed.BonusType, untyped.BonusType));
        Assert.True(typed.IsValid());
        Assert.True(untyped.IsValid());
    }
}
