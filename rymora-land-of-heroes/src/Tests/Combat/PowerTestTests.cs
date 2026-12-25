using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

/// <summary>
/// Every hero and monster here has 5 points in each skill and attribute, so a test skill with its attribute is worth 10
/// points on each side. Only the caster rolls, so the die decides against the target's fixed 60 (50 + 10 points).
/// </summary>
public sealed class PowerTestTests
{
    private static readonly CombatConfig PowerRules = TestObjectMother.CreateGameConfig().Combat with { DefenseBase = 50 };

    private static IEnumerable<CombatEvent> Of(CombatInstance combat, CombatEventType type) =>
        combat.RecentEvents.Where(entry => entry.Type == type);

    private static PowerDefinition Punch(int damage = 10) =>
        new PowerDefinition("punch", "Punch", CombatPower.GoblinPunch, 2, damage, damage, []).WithTest();

    private static CastingScenario HeroPunching(int casterRoll, PowerDefinition? power = null) =>
        HeroCasting(power ?? Punch(), CombatRuleTarget.Enemies, new SequenceRandomSource(casterRoll, 10), combat: PowerRules);

    [Fact]
    public void A_harmful_power_lands_when_the_caster_total_equals_the_targets()
    {
        var scenario = HeroPunching(casterRoll: 50);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(990, scenario.InputMonster.Creature.Life);
    }

    [Fact]
    public void A_harmful_power_is_resisted_when_the_target_total_is_higher_and_nothing_lands()
    {
        var scenario = HeroPunching(casterRoll: 49);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(1000, scenario.InputMonster.Creature.Life);
        Assert.Single(Of(scenario.InputCombat, CombatEventType.PowerResisted));
        Assert.Empty(Of(scenario.InputCombat, CombatEventType.PowerHit));
    }

    [Fact]
    public void The_test_uses_the_skill_and_attribute_the_power_chooses()
    {
        var archery = Punch() with { TestSkill = SkillType.Archery, TestAttribute = AttributeType.Agility };
        var scenario = HeroPunching(casterRoll: 20, archery);
        scenario.InputHero.Creature.Skills[SkillType.Archery].AddPoints(25);
        scenario.InputHero.Creature.Attributes[AttributeType.Agility].AddPoints(10);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Single(Of(scenario.InputCombat, CombatEventType.PowerHit));
    }

    [Theory]
    [InlineData(49, 0, true)]
    [InlineData(48, 0, false)]
    [InlineData(59, 10, true)]
    [InlineData(58, 10, false)]
    public void Special_hit_and_power_defense_count_in_the_test(float specialHit, float powerDefense, bool lands)
    {
        var scenario = HeroPunching(casterRoll: 1);
        scenario.InputHero.Creature.Properties[PropertyType.SpecialHit].AddPoints(specialHit);
        scenario.InputMonster.Creature.Properties[PropertyType.PowerDefense].AddPoints(powerDefense);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(lands, Of(scenario.InputCombat, CombatEventType.PowerHit).Any());
    }

    [Theory]
    [InlineData(1, 0, false)]
    [InlineData(0, 1, false)]
    [InlineData(1, 1, true)]
    public void A_hand_bonus_and_a_catalyst_both_add_to_the_caster_total_of_the_test(int handLevelsAbove, int catalystLevelsAbove, bool lands)
    {
        var scenario = HeroPunching(casterRoll: 1);
        scenario.InputHero.Creature.Properties[PropertyType.SpecialHit].AddPoints(47);
        scenario.InputHero.Creature.Equipment.Equip(EquipmentSlot.Hand,
            new SlottedEquipmentInstance("Gloves", 1 + handLevelsAbove, EquipmentSlot.Hand, EquipmentKind.Other));
        scenario.InputHero.Creature.Equipment.Equip(EquipmentSlot.Offhand,
            new SlottedEquipmentInstance("Catalyst", 1 + catalystLevelsAbove, EquipmentSlot.Offhand, EquipmentKind.Catalyst));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(lands, Of(scenario.InputCombat, CombatEventType.PowerHit).Any());
    }

    [Fact]
    public void An_effect_on_the_target_that_raises_power_defense_makes_it_resist()
    {
        var scenario = HeroPunching(casterRoll: 1);
        scenario.InputHero.Creature.Properties[PropertyType.SpecialHit].AddPoints(49);
        scenario.InputMonster.ApplyEffect(Active(PropertyEffect("ward", PropertyType.PowerDefense, 5), 10, scenario.InputMonster));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Single(Of(scenario.InputCombat, CombatEventType.PowerResisted));
    }

    [Theory]
    [InlineData(SkillType.Reflex, AttributeType.Agility)]
    [InlineData(SkillType.Military, AttributeType.Strength)]
    [InlineData(SkillType.Vigor, AttributeType.Vitality)]
    [InlineData(SkillType.Awareness, AttributeType.Intuition)]
    public void A_technique_is_resisted_with_the_skill_it_chooses_and_the_attribute_paired_with_it(SkillType resistance, AttributeType attribute)
    {
        var scenario = HeroPunching(casterRoll: 50, Punch() with { Resistance = resistance });
        scenario.InputMonster.Creature.Skills[resistance].AddPoints(100);
        scenario.InputMonster.Creature.Attributes[attribute].AddPoints(100);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Single(Of(scenario.InputCombat, CombatEventType.PowerResisted));
    }

    [Theory]
    [InlineData(SkillType.Reflex, AttributeType.Agility)]
    [InlineData(SkillType.Military, AttributeType.Strength)]
    [InlineData(SkillType.Vigor, AttributeType.Vitality)]
    [InlineData(SkillType.Awareness, AttributeType.Intuition)]
    public void A_technique_is_not_resisted_with_another_skill(SkillType resistance, AttributeType attribute)
    {
        var other = SkillType.Reflex == resistance ? SkillType.Vigor : SkillType.Reflex;
        var scenario = HeroPunching(casterRoll: 50, Punch() with { Resistance = other });
        scenario.InputMonster.Creature.Skills[resistance].AddPoints(100);
        scenario.InputMonster.Creature.Attributes[attribute].AddPoints(100);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Single(Of(scenario.InputCombat, CombatEventType.PowerHit));
    }

    [Fact]
    public void A_spell_is_resisted_with_resist_spells_and_wisdom_when_it_chooses_them()
    {
        var spell = Punch() with { Category = PowerCategory.Spell, Resistance = SkillType.ResistSpells };
        var resisted = HeroPunching(casterRoll: 50, spell);
        resisted.InputMonster.Creature.Skills[SkillType.ResistSpells].AddPoints(100);
        resisted.InputMonster.Creature.Attributes[AttributeType.Wisdom].AddPoints(100);
        var notResisted = HeroPunching(casterRoll: 50, spell);
        notResisted.InputMonster.Creature.Skills[SkillType.Military].AddPoints(1000);
        notResisted.InputMonster.Creature.Attributes[AttributeType.Strength].AddPoints(1000);

        resisted.InputCombat.RunTurn(resisted.InputCastingTime);
        notResisted.InputCombat.RunTurn(notResisted.InputCastingTime);

        Assert.Single(Of(resisted.InputCombat, CombatEventType.PowerResisted));
        Assert.Single(Of(notResisted.InputCombat, CombatEventType.PowerHit));
    }

    [Fact]
    public void A_power_without_resistance_tests_against_the_difficulty_whoever_its_target_is()
    {
        var hex = Hex("hex", SlowId) with { TestSkill = SkillType.Healing, TestAttribute = AttributeType.Wisdom, Resistance = null };
        var resisting = HeroCasting(hex, CombatRuleTarget.Enemies, new SequenceRandomSource(40), combat: PowerRules);
        var passing = HeroCasting(hex, CombatRuleTarget.Enemies, new SequenceRandomSource(41), combat: PowerRules);
        // Military the power does not read; little enough to keep the monster at level 1, whose difficulty the test uses.
        resisting.InputMonster.Creature.Skills[SkillType.Military].AddPoints(20);
        passing.InputMonster.Creature.Skills[SkillType.Military].AddPoints(20);

        resisting.InputCombat.RunTurn(resisting.InputCastingTime);
        passing.InputCombat.RunTurn(passing.InputCastingTime);

        Assert.Single(Of(resisting.InputCombat, CombatEventType.EffectFailed));
        Assert.True(passing.InputMonster.HasEffect(SlowId));
    }

    [Fact]
    public void A_power_aimed_at_the_caster_with_a_resistance_is_resisted_by_the_caster()
    {
        var curse = Hex("curse", SlowId) with { Target = PowerTarget.Caster };
        var landing = HeroCasting(curse, CombatRuleTarget.Self, new SequenceRandomSource(50), combat: PowerRules);
        var resisted = HeroCasting(curse, CombatRuleTarget.Self, new SequenceRandomSource(49), combat: PowerRules);

        landing.InputCombat.RunTurn(landing.InputCastingTime);
        resisted.InputCombat.RunTurn(resisted.InputCastingTime);

        Assert.True(landing.InputHero.HasEffect(SlowId));
        Assert.False(resisted.InputHero.HasEffect(SlowId));
        Assert.Single(Of(resisted.InputCombat, CombatEventType.EffectResisted));
    }

    [Fact]
    public void A_power_aimed_at_the_caster_without_resistance_tests_against_the_difficulty_and_lasts_by_its_margin()
    {
        var scenario = HeroCasting(Boon("boon", HasteId) with { Target = PowerTarget.Caster }, CombatRuleTarget.Self, new SequenceRandomSource(100));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(22f, Assert.Single(scenario.InputHero.ActiveEffects).RemainingSeconds, 3);
    }

    [Fact]
    public void A_power_with_a_beneficial_and_a_harmful_effect_applies_both_on_one_test()
    {
        var both = Boon("both", HasteId) with { Effects = [new(HasteId), new(SlowId)], Target = PowerTarget.Caster };
        var scenario = HeroCasting(both, CombatRuleTarget.Self, new SequenceRandomSource(100));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.True(scenario.InputHero.HasEffect(HasteId) && scenario.InputHero.HasEffect(SlowId));
        Assert.Equal(2, Of(scenario.InputCombat, CombatEventType.EffectApplied).Count());
    }

    [Fact]
    public void A_resisted_power_applies_none_of_its_harmful_effects()
    {
        var scenario = HeroPunching(casterRoll: 1, Strike("strike", 10, SlowId));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(1000, scenario.InputMonster.Creature.Life);
        Assert.Empty(scenario.InputMonster.ActiveEffects);
        Assert.Equal("Slow", Assert.Single(Of(scenario.InputCombat, CombatEventType.EffectResisted)).EffectName);
    }

    [Fact]
    public void A_landed_power_deals_its_damage_and_applies_its_effect_to_its_target()
    {
        var scenario = HeroPunching(casterRoll: 60, Strike("strike", 10, SlowId));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(990, scenario.InputMonster.Creature.Life);
        Assert.Equal(SlowId, Assert.Single(scenario.InputMonster.ActiveEffects).Definition.Id);
        Assert.Empty(scenario.InputHero.ActiveEffects);
    }

    [Fact]
    public void A_power_that_only_applies_effects_does_no_damage()
    {
        var scenario = HeroCasting(Hex("hex", SlowId), CombatRuleTarget.Enemies, new SequenceRandomSource(60), combat: PowerRules);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(1000, scenario.InputMonster.Creature.Life);
        var applied = Assert.Single(Of(scenario.InputCombat, CombatEventType.EffectApplied));
        Assert.Equal(("Slow", scenario.InputHero, scenario.InputMonster), (applied.EffectName, applied.Source, applied.Target));
    }

    [Theory]
    [InlineData(50, 10)]
    [InlineData(60, 12)]
    [InlineData(90, 18)]
    [InlineData(100, 20)]
    public void A_harmful_effect_lasts_its_minimum_duration_plus_a_fifth_of_a_second_per_point_of_margin(int casterRoll, float seconds)
    {
        var scenario = HeroCasting(Hex("hex", SlowId), CombatRuleTarget.Enemies, new SequenceRandomSource(casterRoll), combat: PowerRules);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(seconds, Assert.Single(scenario.InputMonster.ActiveEffects).RemainingSeconds, 3);
    }

    [Fact]
    public void The_duration_has_no_maximum()
    {
        var scenario = HeroCasting(Hex("hex", SlowId), CombatRuleTarget.Enemies, new SequenceRandomSource(100), combat: PowerRules);
        scenario.InputHero.Creature.Properties[PropertyType.SpecialHit].AddPoints(1000);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(10 + (1000 + 50) * 0.2f, Assert.Single(scenario.InputMonster.ActiveEffects).RemainingSeconds, 3);
    }

    [Fact]
    public void A_tie_won_by_the_caster_gives_exactly_the_minimum_duration()
    {
        var scenario = HeroCasting(Hex("hex", SlowId), CombatRuleTarget.Enemies, new SequenceRandomSource(50), combat: PowerRules);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(10, Assert.Single(scenario.InputMonster.ActiveEffects).RemainingSeconds, 3);
    }

    [Theory]
    [InlineData(41, true, 10.2f)]
    [InlineData(40, false, 0f)]
    [InlineData(100, true, 22f)]
    public void A_beneficial_effect_needs_a_test_above_fifty_plus_ten_per_enemy_level_above_the_first(int roll, bool applied, float seconds)
    {
        var haste = Boon("haste", HasteId);
        var scenario = HeroCasting(haste, CombatRuleTarget.Self, new SequenceRandomSource(roll));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(applied, scenario.InputHero.HasEffect(HasteId));
        if (applied)
        {
            Assert.Equal(seconds, scenario.InputHero.ActiveEffects.Single().RemainingSeconds, 3);
        }
        else
        {
            Assert.Single(Of(scenario.InputCombat, CombatEventType.EffectFailed));
        }
    }

    [Fact]
    public void The_difficulty_of_a_beneficial_effect_follows_the_average_level_of_the_enemies()
    {
        var hero = QuietFighter("Hero");
        var first = QuietFighter("First", level: 3);
        var second = QuietFighter("Second", level: 5);
        var haste = Boon("haste", HasteId);
        hero.Creature.SetCombatStrategy([new(CombatPower.ApplyEffects, CombatRuleTarget.Self, CombatRuleCondition.Always, PowerId: "haste")]);
        var combat = CombatInstance.Restore([hero], [first, second], TestObjectMother.CreateGameConfig().Combat,
            new SequenceRandomSource(70), NoProgress, new PowerCatalog([haste]), effects: Catalog);

        combat.RunTurn(2);

        Assert.False(hero.HasEffect(HasteId));
        Assert.Single(Of(combat, CombatEventType.EffectFailed));
    }

    [Fact]
    public void A_beneficial_power_can_apply_its_effect_to_an_ally()
    {
        var hero = QuietFighter("Hero");
        var ally = QuietFighter("Ally");
        var enemy = QuietFighter("Enemy");
        var haste = Boon("haste", HasteId);
        hero.Creature.SetCombatStrategy([new(CombatPower.ApplyEffects, CombatRuleTarget.Allies, CombatRuleCondition.LacksEffect,
            CombatRuleValue.Effect(HasteId), "haste")]);
        var combat = CombatInstance.Restore([hero, ally], [enemy], TestObjectMother.CreateGameConfig().Combat,
            new SequenceRandomSource(100), NoProgress, new PowerCatalog([haste]), effects: Catalog);

        combat.RunTurn(2);

        Assert.True(hero.HasEffect(HasteId));
        Assert.False(ally.HasEffect(HasteId));
    }

    [Fact]
    public void A_heal_with_no_effects_makes_no_test()
    {
        var scenario = HeroCasting(PowerCatalog.Default.Get(CombatPower.Heal), CombatRuleTarget.Self, new SequenceRandomSource(10));
        scenario.InputHero.Creature.TakeDamage(500);

        scenario.InputCombat.RunTurn(6);

        Assert.Single(Of(scenario.InputCombat, CombatEventType.Healed));
    }

    [Fact]
    public void The_caster_improves_its_test_skill_and_attribute_when_the_power_lands()
    {
        var scenario = HeroCasting(Punch(), CombatRuleTarget.Enemies, new SequenceRandomSource(60, 10), new FixedRandomSource(1), combat: PowerRules);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        var hero = scenario.InputHero.Creature;
        Assert.Equal((6, 6), (hero.Skills[SkillType.Wrestling].Points, hero.Attributes[AttributeType.Strength].Points));
    }

    [Fact]
    public void The_caster_does_not_improve_when_the_target_resists()
    {
        var scenario = HeroCasting(Punch(), CombatRuleTarget.Enemies, new SequenceRandomSource(10), new SequenceRandomSource(), combat: PowerRules);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        var hero = scenario.InputHero.Creature;
        Assert.Equal((5, 5), (hero.Skills[SkillType.Wrestling].Points, hero.Attributes[AttributeType.Strength].Points));
    }

    [Fact]
    public void A_hero_that_resists_improves_its_resistance_skill_and_attribute()
    {
        var scenario = MonsterCasting(Punch(), new SequenceRandomSource(10), new FixedRandomSource(1), combat: PowerRules);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        var hero = scenario.InputHero.Creature;
        Assert.Equal((6, 6), (hero.Skills[SkillType.Military].Points, hero.Attributes[AttributeType.Strength].Points));
    }

    [Fact]
    public void A_hero_that_fails_to_resist_does_not_improve()
    {
        var scenario = MonsterCasting(Punch(), new SequenceRandomSource(60, 10), new SequenceRandomSource(), combat: PowerRules);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        var hero = scenario.InputHero.Creature;
        Assert.Equal((5, 5), (hero.Skills[SkillType.Military].Points, hero.Attributes[AttributeType.Strength].Points));
    }

    [Fact]
    public void A_hero_that_passes_the_beneficial_test_improves_its_test_skill_and_attribute()
    {
        var haste = Boon("haste", HasteId);
        var scenario = HeroCasting(haste, CombatRuleTarget.Self, new SequenceRandomSource(100), new FixedRandomSource(1));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        var hero = scenario.InputHero.Creature;
        Assert.Equal((6, 6), (hero.Skills[SkillType.Healing].Points, hero.Attributes[AttributeType.Wisdom].Points));
    }

    [Fact]
    public void A_hero_that_fails_the_beneficial_test_does_not_improve()
    {
        var haste = Boon("haste", HasteId);
        var scenario = HeroCasting(haste, CombatRuleTarget.Self, new SequenceRandomSource(1), new SequenceRandomSource());

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        var hero = scenario.InputHero.Creature;
        Assert.Equal((5, 5), (hero.Skills[SkillType.Healing].Points, hero.Attributes[AttributeType.Wisdom].Points));
    }
}
