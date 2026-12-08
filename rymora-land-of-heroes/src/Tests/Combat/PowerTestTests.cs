using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

/// <summary>
/// Every hero and monster here has 5 points in each skill and attribute, so a test skill with its attribute is worth 10
/// points on each side and the dice decide: the caster rolls first, then the target.
/// </summary>
public sealed class PowerTestTests
{
    private static IEnumerable<CombatEvent> Of(CombatInstance combat, CombatEventType type) =>
        combat.RecentEvents.Where(entry => entry.Type == type);

    private static PowerDefinition Punch(int damage = 10) =>
        new PowerDefinition("punch", "Punch", CombatPower.GoblinPunch, 2, damage, damage, []).WithTest();

    private static CastingScenario HeroPunching(int casterRoll, int targetRoll, PowerDefinition? power = null) =>
        HeroCasting(power ?? Punch(), CombatRuleTarget.Enemies, new SequenceRandomSource(casterRoll, targetRoll, 10));

    [Fact]
    public void A_harmful_power_lands_when_the_caster_total_equals_the_targets()
    {
        var scenario = HeroPunching(casterRoll: 50, targetRoll: 50);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(990, scenario.InputMonster.Creature.Life);
    }

    [Fact]
    public void A_harmful_power_is_resisted_when_the_target_total_is_higher_and_nothing_lands()
    {
        var scenario = HeroPunching(casterRoll: 49, targetRoll: 50);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(1000, scenario.InputMonster.Creature.Life);
        Assert.Single(Of(scenario.InputCombat, CombatEventType.PowerResisted));
        Assert.Empty(Of(scenario.InputCombat, CombatEventType.PowerHit));
    }

    [Fact]
    public void The_test_uses_the_skill_and_attribute_the_power_chooses()
    {
        var archery = Punch() with { TestSkill = SkillType.Archery, TestAttribute = AttributeType.Agility };
        var scenario = HeroPunching(casterRoll: 1, targetRoll: 30, archery);
        scenario.InputHero.Creature.Skills[SkillType.Archery].AddPoints(25);
        scenario.InputHero.Creature.Attributes[AttributeType.Agility].AddPoints(5);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Single(Of(scenario.InputCombat, CombatEventType.PowerHit));
    }

    [Theory]
    [InlineData(29, 0, true)]
    [InlineData(28, 0, false)]
    [InlineData(39, 10, true)]
    [InlineData(38, 10, false)]
    public void Power_attack_and_power_defense_count_in_the_test(float powerAttack, float powerDefense, bool lands)
    {
        var scenario = HeroPunching(casterRoll: 1, targetRoll: 30);
        scenario.InputHero.Creature.Properties[PropertyType.PowerAttack].AddPoints(powerAttack);
        scenario.InputMonster.Creature.Properties[PropertyType.PowerDefense].AddPoints(powerDefense);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(lands, Of(scenario.InputCombat, CombatEventType.PowerHit).Any());
    }

    [Fact]
    public void An_effect_on_the_target_that_raises_power_defense_makes_it_resist()
    {
        var scenario = HeroPunching(casterRoll: 1, targetRoll: 30);
        scenario.InputHero.Creature.Properties[PropertyType.PowerAttack].AddPoints(30);
        scenario.InputMonster.TryApplyEffect(Active(PropertyEffect("ward", PropertyType.PowerDefense, 5), 1, 10, scenario.InputMonster));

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
        var scenario = HeroPunching(casterRoll: 50, targetRoll: 1, Punch() with { Resistance = resistance });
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
        var scenario = HeroPunching(casterRoll: 50, targetRoll: 1, Punch() with { Resistance = other });
        scenario.InputMonster.Creature.Skills[resistance].AddPoints(100);
        scenario.InputMonster.Creature.Attributes[attribute].AddPoints(100);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Single(Of(scenario.InputCombat, CombatEventType.PowerHit));
    }

    [Fact]
    public void A_spell_is_always_resisted_with_resist_spells_and_wisdom()
    {
        var spell = Punch() with { Category = PowerCategory.Spell, Resistance = null };
        var resisted = HeroPunching(casterRoll: 50, targetRoll: 1, spell);
        resisted.InputMonster.Creature.Skills[SkillType.ResistSpells].AddPoints(100);
        resisted.InputMonster.Creature.Attributes[AttributeType.Wisdom].AddPoints(100);
        var notResisted = HeroPunching(casterRoll: 50, targetRoll: 1, spell);
        notResisted.InputMonster.Creature.Skills[SkillType.Military].AddPoints(1000);
        notResisted.InputMonster.Creature.Attributes[AttributeType.Strength].AddPoints(1000);

        resisted.InputCombat.RunTurn(resisted.InputCastingTime);
        notResisted.InputCombat.RunTurn(notResisted.InputCastingTime);

        Assert.Single(Of(resisted.InputCombat, CombatEventType.PowerResisted));
        Assert.Single(Of(notResisted.InputCombat, CombatEventType.PowerHit));
    }

    [Fact]
    public void A_resisted_power_applies_none_of_its_harmful_effects()
    {
        var scenario = HeroPunching(casterRoll: 1, targetRoll: 100, Strike("strike", 10, SlowId));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(1000, scenario.InputMonster.Creature.Life);
        Assert.Empty(scenario.InputMonster.ActiveEffects);
        Assert.Equal("Slow I", Assert.Single(Of(scenario.InputCombat, CombatEventType.EffectResisted)).EffectLabel);
    }

    [Fact]
    public void A_landed_power_deals_its_damage_and_applies_its_effect_to_its_target()
    {
        var scenario = HeroPunching(casterRoll: 60, targetRoll: 10, Strike("strike", 10, SlowId));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(990, scenario.InputMonster.Creature.Life);
        Assert.Equal(SlowId, Assert.Single(scenario.InputMonster.ActiveEffects).Definition.Id);
        Assert.Empty(scenario.InputHero.ActiveEffects);
    }

    [Fact]
    public void A_power_that_only_applies_effects_does_no_damage()
    {
        var scenario = HeroCasting(Hex("hex", SlowId), CombatRuleTarget.Enemies, new SequenceRandomSource(60, 10));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(1000, scenario.InputMonster.Creature.Life);
        var applied = Assert.Single(Of(scenario.InputCombat, CombatEventType.EffectApplied));
        Assert.Equal(("Slow I", scenario.InputHero, scenario.InputMonster), (applied.EffectLabel, applied.Source, applied.Target));
    }

    [Theory]
    [InlineData(60, 10, 10)]
    [InlineData(35, 10, 5)]
    [InlineData(90, 10, 16)]
    [InlineData(100, 1, 19.8f)]
    public void A_harmful_effect_lasts_its_reference_duration_times_the_margin_over_fifty(int casterRoll, int targetRoll, float seconds)
    {
        var scenario = HeroCasting(Hex("hex", SlowId), CombatRuleTarget.Enemies, new SequenceRandomSource(casterRoll, targetRoll));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(seconds, Assert.Single(scenario.InputMonster.ActiveEffects).RemainingSeconds, 3);
    }

    [Fact]
    public void The_duration_has_no_maximum_and_follows_the_tier()
    {
        var scenario = HeroCasting(Hex("hex", SlowId, tier: 2), CombatRuleTarget.Enemies, new SequenceRandomSource(100, 1));
        scenario.InputHero.Creature.Properties[PropertyType.PowerAttack].AddPoints(1000);

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Equal(20 * (1000 + 99) / 50f, Assert.Single(scenario.InputMonster.ActiveEffects).RemainingSeconds, 3);
    }

    [Fact]
    public void A_tie_gives_no_duration_so_the_effect_is_not_applied()
    {
        var scenario = HeroCasting(Hex("hex", SlowId), CombatRuleTarget.Enemies, new SequenceRandomSource(50, 50));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        Assert.Empty(scenario.InputMonster.ActiveEffects);
        Assert.Single(Of(scenario.InputCombat, CombatEventType.EffectResisted));
    }

    [Theory]
    [InlineData(51, true, 0.2f)]
    [InlineData(50, false, 0f)]
    [InlineData(100, true, 10f)]
    public void A_beneficial_effect_needs_a_test_above_fifty_plus_ten_per_enemy_level(int roll, bool applied, float seconds)
    {
        var haste = Hex("haste", HasteId) with { TestSkill = SkillType.Healing, TestAttribute = AttributeType.Wisdom };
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
        var haste = Hex("haste", HasteId) with { TestSkill = SkillType.Healing, TestAttribute = AttributeType.Wisdom };
        hero.Creature.SetCombatStrategy([new(CombatPower.ApplyEffects, CombatRuleTarget.Self, CombatRuleCondition.Always, PowerId: "haste")]);
        var combat = CombatInstance.Restore([hero], [first, second], TestObjectMother.CreateGameConfig().Combat,
            new SequenceRandomSource(80), NoProgress, new PowerCatalog([haste]), effects: Catalog);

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
        var haste = Hex("haste", HasteId) with { TestSkill = SkillType.Healing, TestAttribute = AttributeType.Wisdom };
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
        var scenario = HeroCasting(Punch(), CombatRuleTarget.Enemies, new SequenceRandomSource(60, 10, 10), new FixedRandomSource(1));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        var hero = scenario.InputHero.Creature;
        Assert.Equal((6, 6), (hero.Skills[SkillType.Wrestling].Points, hero.Attributes[AttributeType.Strength].Points));
    }

    [Fact]
    public void The_caster_does_not_improve_when_the_target_resists()
    {
        var scenario = HeroCasting(Punch(), CombatRuleTarget.Enemies, new SequenceRandomSource(10, 60), new SequenceRandomSource());

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        var hero = scenario.InputHero.Creature;
        Assert.Equal((5, 5), (hero.Skills[SkillType.Wrestling].Points, hero.Attributes[AttributeType.Strength].Points));
    }

    [Fact]
    public void A_hero_that_resists_improves_its_resistance_skill_and_attribute()
    {
        var scenario = MonsterCasting(Punch(), new SequenceRandomSource(10, 60), new FixedRandomSource(1));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        var hero = scenario.InputHero.Creature;
        Assert.Equal((6, 6), (hero.Skills[SkillType.Military].Points, hero.Attributes[AttributeType.Strength].Points));
    }

    [Fact]
    public void A_hero_that_fails_to_resist_does_not_improve()
    {
        var scenario = MonsterCasting(Punch(), new SequenceRandomSource(60, 10, 10), new SequenceRandomSource());

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        var hero = scenario.InputHero.Creature;
        Assert.Equal((5, 5), (hero.Skills[SkillType.Military].Points, hero.Attributes[AttributeType.Strength].Points));
    }

    [Fact]
    public void A_hero_that_passes_the_beneficial_test_improves_its_test_skill_and_attribute()
    {
        var haste = Hex("haste", HasteId) with { TestSkill = SkillType.Healing, TestAttribute = AttributeType.Wisdom };
        var scenario = HeroCasting(haste, CombatRuleTarget.Self, new SequenceRandomSource(100), new FixedRandomSource(1));

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        var hero = scenario.InputHero.Creature;
        Assert.Equal((6, 6), (hero.Skills[SkillType.Healing].Points, hero.Attributes[AttributeType.Wisdom].Points));
    }

    [Fact]
    public void A_hero_that_fails_the_beneficial_test_does_not_improve()
    {
        var haste = Hex("haste", HasteId) with { TestSkill = SkillType.Healing, TestAttribute = AttributeType.Wisdom };
        var scenario = HeroCasting(haste, CombatRuleTarget.Self, new SequenceRandomSource(1), new SequenceRandomSource());

        scenario.InputCombat.RunTurn(scenario.InputCastingTime);

        var hero = scenario.InputHero.Creature;
        Assert.Equal((5, 5), (hero.Skills[SkillType.Healing].Points, hero.Attributes[AttributeType.Wisdom].Points));
    }
}
