using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

/// <summary>
/// Every creature here has 5 points in each attribute and skill, with a divisor of 5. A creature built with a life
/// config of 100 and 10 has 100 + 1 x 10 = 110 life, and each point of Vitality is worth 10 / 5 = 2 life.
/// </summary>
public sealed class AttributeModifierTests
{
    private static readonly CombatConfig PowerRules = TestObjectMother.CreateGameConfig().Combat with { DefenseBase = 50 };

    private static Combatant Fighter(string name) => new(TestObjectMother.CreateCreature(name));

    private static void Grant(Combatant bearer, AttributeType attribute, float points, string id = "modifier") =>
        bearer.ApplyEffect(Active(AttributeEffect(id, attribute, points), 10, bearer));

    [Fact]
    public void An_effect_adds_points_to_the_attribute_combat_reads_and_leaves_the_creatures_own_untouched()
    {
        var bearer = Fighter("Bearer");

        Grant(bearer, AttributeType.Strength, 10);

        Assert.Equal(15, bearer.GetAttributePoints(AttributeType.Strength));
        Assert.Equal(3, bearer.GetAttribute(AttributeType.Strength));
        Assert.Equal(5, bearer.Creature.Attributes[AttributeType.Strength].Points);
        Assert.Equal(5, bearer.GetAttributePoints(AttributeType.Agility));
    }

    [Fact]
    public void A_penalty_takes_points_away()
    {
        var bearer = Fighter("Bearer");

        Grant(bearer, AttributeType.Wisdom, -3);

        Assert.Equal(2, bearer.GetAttributePoints(AttributeType.Wisdom));
    }

    [Fact]
    public void Of_several_bonuses_only_the_highest_counts_and_of_several_penalties_only_the_worst()
    {
        var bearer = Fighter("Bearer");

        Grant(bearer, AttributeType.Agility, 4, "small");
        Grant(bearer, AttributeType.Agility, 9, "big");
        Grant(bearer, AttributeType.Agility, -2, "light");
        Grant(bearer, AttributeType.Agility, -6, "heavy");

        Assert.Equal(5 + 9 - 6, bearer.GetAttributePoints(AttributeType.Agility));
    }

    [Fact]
    public void The_modifier_ends_with_the_effect()
    {
        var bearer = Fighter("Bearer");
        Grant(bearer, AttributeType.Charisma, 10);

        bearer.RemoveEffect(bearer.ActiveEffects.Single());

        Assert.Equal(5, bearer.GetAttributePoints(AttributeType.Charisma));
    }

    [Theory]
    [InlineData(AttributeType.Agility, false, 0, CombatEventType.Hit)]
    [InlineData(AttributeType.Agility, false, 10_000, CombatEventType.Miss)]
    [InlineData(AttributeType.Strength, true, -10_000, CombatEventType.Miss)]
    public void The_hit_test_reads_the_effective_attributes(AttributeType attribute, bool onAttacker, float points, CombatEventType expected)
    {
        var hero = QuietFighter("Hero");
        hero.Creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Quick weapon", 1);
        hero = new Combatant(hero.Creature);
        var monster = QuietFighter("Monster");
        Grant(onAttacker ? hero : monster, attribute, points);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(1), combat: PowerRules with { DefenseBase = 3 });

        combat.RunTurn(1);

        Assert.Equal(expected, combat.RecentEvents.First(entry => entry.Source == hero
            && entry.Type is CombatEventType.Hit or CombatEventType.Miss or CombatEventType.Crit).Type);
    }

    [Fact]
    public void The_casters_test_attribute_counts_with_the_effect()
    {
        var scenario = HeroCasting(new PowerDefinition("punch", "Punch", CombatPower.GoblinPunch, 2, 10, 10, []).WithTest(),
            CombatRuleTarget.Enemies, new SequenceRandomSource(49, 10), combat: PowerRules);
        Grant(scenario.InputHero, AttributeType.Strength, 1);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Single(scenario.InputCombat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit);
    }

    [Fact]
    public void The_targets_resistance_attribute_counts_with_the_effect()
    {
        var scenario = HeroCasting(new PowerDefinition("punch", "Punch", CombatPower.GoblinPunch, 2, 10, 10, []).WithTest(),
            CombatRuleTarget.Enemies, new SequenceRandomSource(50, 10), combat: PowerRules);
        Grant(scenario.InputMonster, AttributeType.Strength, 1);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Single(scenario.InputCombat.RecentEvents, entry => entry.Type == CombatEventType.PowerResisted);
    }

    [Fact]
    public void Vitality_raises_the_maximum_life_like_the_points_would_have_but_gives_no_life()
    {
        var bearer = Fighter("Bearer");

        Grant(bearer, AttributeType.Vitality, 10);

        Assert.Equal(130, bearer.Creature.MaxLife);
        Assert.Equal(110, bearer.Creature.Life);
        Assert.Equal(110, bearer.Creature.BaseMaxLife);
    }

    [Fact]
    public void The_maximum_life_goes_back_when_the_effect_ends()
    {
        var bearer = Fighter("Bearer");
        Grant(bearer, AttributeType.Vitality, 10);

        bearer.RemoveEffect(bearer.ActiveEffects.Single());

        Assert.Equal(110, bearer.Creature.MaxLife);
    }

    [Fact]
    public void A_vitality_penalty_lowers_the_maximum_life()
    {
        var bearer = Fighter("Bearer");

        Grant(bearer, AttributeType.Vitality, -4);

        Assert.Equal(102, bearer.Creature.MaxLife);
        Assert.Equal(102, bearer.Creature.Life);
    }

    [Fact]
    public void A_vitality_penalty_leaves_at_least_the_life_of_one_point()
    {
        var bearer = Fighter("Bearer");

        Grant(bearer, AttributeType.Vitality, -1000);

        Assert.Equal(102, bearer.Creature.MaxLife);
        Assert.Equal(102, bearer.Creature.Life);
    }

    [Fact]
    public void No_penalty_takes_an_attribute_below_one_point()
    {
        var bearer = Fighter("Bearer");

        foreach (var attribute in Enum.GetValues<AttributeType>())
        {
            Grant(bearer, attribute, -1000, id: attribute.ToString());

            Assert.Equal(1, bearer.GetAttributePoints(attribute));
        }
    }

    [Fact]
    public void Life_gained_above_the_normal_maximum_does_not_outlast_the_effect()
    {
        var bearer = Fighter("Bearer");
        Grant(bearer, AttributeType.Vitality, 10);
        bearer.Creature.Heal(1000);

        bearer.ClearEffects();

        Assert.Equal(110, bearer.Creature.Life);
    }

    [Fact]
    public void Other_attributes_do_not_change_the_maximum_life()
    {
        var bearer = Fighter("Bearer");

        Grant(bearer, AttributeType.Strength, 10);

        Assert.Equal(110, bearer.Creature.MaxLife);
    }
}
