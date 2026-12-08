using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class CombatRuleConditionTests
{
    private static readonly LifeConfig Life = new(1000, 0);

    private static Creature Monster(string name, string? archetypeId = null) =>
        TestObjectMother.CreateCreature(name, Life, archetypeId: archetypeId);

    private static Creature? CastTarget(Creature hero, CombatStrategyRule rule, params Creature[] monsters)
    {
        hero.SetCombatStrategy([rule]);
        var combat = new CombatInstance([hero], monsters, TestObjectMother.CreateGameConfig().Combat);
        combat.RunTurn(1);
        return combat.RecentEvents.SingleOrDefault(entry => entry.Type == CombatEventType.PowerCastStarted)?.Target.Creature;
    }

    private static CombatStrategyRule Punch(CombatRuleCondition condition, CombatRuleValue? value = null) =>
        new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, condition, value);

    [Fact]
    public void Armor_condition_matches_the_chest_armor_category_and_never_a_creature_without_chest_armor()
    {
        var bare = Monster("Bare");
        var heavy = Monster("Heavy");
        heavy.Equipment.Chest = new ArmorInstance("Plate", 1, ArmorCategory.Heavy);
        var light = Monster("Light");
        light.Equipment.Chest = new ArmorInstance("Tunic", 1, ArmorCategory.Light);
        var hero = TestObjectMother.CreateCreature("Hero");

        Assert.Same(heavy, CastTarget(hero, Punch(CombatRuleCondition.ArmorIs, CombatRuleValue.Armor(ArmorCategory.Heavy)), bare, light, heavy));
        Assert.Null(CastTarget(hero, Punch(CombatRuleCondition.ArmorIs, CombatRuleValue.Armor(ArmorCategory.Medium)), bare, light, heavy));
    }

    [Fact]
    public void Weapon_size_and_weapon_type_use_the_main_hand_weapon()
    {
        var spear = Monster("Spearman");
        spear.Equipment.MainHand = new WeaponInstance("Spear", 1, WeaponSize.Medium, WeaponDamageCategory.Piercing);
        var hammer = Monster("Hammerer");
        hammer.Equipment.MainHand = new WeaponInstance("Hammer", 1, WeaponSize.Heavy, WeaponDamageCategory.Smashing);
        hammer.Equipment.Offhand = new WeaponInstance("Dagger", 1, WeaponSize.Light, WeaponDamageCategory.Cutting, EquipmentSlot.Offhand);
        var hero = TestObjectMother.CreateCreature("Hero");

        Assert.Same(hammer, CastTarget(hero, Punch(CombatRuleCondition.WeaponSizeIs, CombatRuleValue.WeaponSize(WeaponSize.Heavy)), spear, hammer));
        Assert.Same(spear, CastTarget(hero, Punch(CombatRuleCondition.WeaponTypeIs, CombatRuleValue.WeaponType(WeaponDamageCategory.Piercing)), hammer, spear));
        Assert.Null(CastTarget(hero, Punch(CombatRuleCondition.WeaponSizeIs, CombatRuleValue.WeaponSize(WeaponSize.Light)), spear, hammer));
        Assert.Null(CastTarget(hero, Punch(CombatRuleCondition.WeaponTypeIs, CombatRuleValue.WeaponType(WeaponDamageCategory.Cutting)), spear, hammer));
    }

    [Theory]
    [InlineData(StatusEffect.Stunned)]
    [InlineData(StatusEffect.Poisoned)]
    [InlineData(StatusEffect.Frozen)]
    [InlineData(StatusEffect.Scared)]
    public void Without_an_effect_system_nobody_has_an_effect_and_everybody_lacks_it(StatusEffect effect)
    {
        var monster = Monster("Monster");
        var hero = TestObjectMother.CreateCreature("Hero");

        Assert.Null(CastTarget(hero, Punch(CombatRuleCondition.HasEffect, CombatRuleValue.Effect(effect)), monster));
        Assert.Same(monster, CastTarget(hero, Punch(CombatRuleCondition.LacksEffect, CombatRuleValue.Effect(effect)), monster));
    }

    [Fact]
    public void Effect_conditions_on_self_use_the_caster()
    {
        var hero = TestObjectMother.CreateCreature("Hero");
        var heal = (CombatRuleCondition condition) =>
            new CombatStrategyRule(CombatPower.Heal, CombatRuleTarget.Self, condition, CombatRuleValue.Effect(StatusEffect.Stunned));

        Assert.Null(CastTarget(hero, heal(CombatRuleCondition.HasEffect), Monster("Monster")));
        Assert.Same(hero, CastTarget(hero, heal(CombatRuleCondition.LacksEffect), Monster("Monster")));
    }

    [Fact]
    public void Highest_and_lowest_aggro_pick_among_living_candidates_with_ties_broken_by_name()
    {
        var calm = Monster("Calm");
        var guard = Monster("Guard");
        guard.Properties[PropertyType.Threat].AddPoints(50);
        var sentinel = Monster("Alert");
        sentinel.Properties[PropertyType.Threat].AddPoints(50);
        var dead = Monster("Dead");
        dead.Properties[PropertyType.Threat].AddPoints(500);
        dead.TakeDamage(1000);
        var hero = TestObjectMother.CreateCreature("Hero");

        Assert.Same(sentinel, CastTarget(hero, Punch(CombatRuleCondition.HighestAggro), calm, guard, sentinel, dead));
        Assert.Same(calm, CastTarget(hero, Punch(CombatRuleCondition.LowestAggro), guard, sentinel, calm, dead));
    }

    [Fact]
    public void Aggro_conditions_work_on_allies_too()
    {
        var healer = TestObjectMother.CreateCreature("Healer", Life);
        var tank = TestObjectMother.CreateCreature("Tank", Life);
        tank.Properties[PropertyType.Threat].AddPoints(100);
        var rule = new CombatStrategyRule(CombatPower.Heal, CombatRuleTarget.Allies, CombatRuleCondition.HighestAggro);
        healer.SetCombatStrategy([rule]);
        var combat = new CombatInstance([healer, tank], [Monster("Monster")], TestObjectMother.CreateGameConfig().Combat);

        combat.RunTurn(1);

        var cast = combat.RecentEvents.Single(entry => entry.Type == CombatEventType.PowerCastStarted && entry.Source.Creature == healer);
        Assert.Same(tank, cast.Target.Creature);
    }

    [Fact]
    public void Archetype_condition_matches_monsters_of_that_archetype()
    {
        var fighter = Monster("Fighter", "fighter-id");
        var caster = Monster("Caster", "caster-id");
        var plain = Monster("Plain");
        var hero = TestObjectMother.CreateCreature("Hero");

        Assert.Same(caster, CastTarget(hero, Punch(CombatRuleCondition.ArchetypeIs, CombatRuleValue.Archetype("caster-id")), plain, fighter, caster));
        Assert.Null(CastTarget(hero, Punch(CombatRuleCondition.ArchetypeIs, CombatRuleValue.Archetype("agile-id")), plain, fighter, caster));
    }

    [Theory]
    [MemberData(nameof(InvalidRules))]
    public void Rules_with_a_missing_wrong_or_unneeded_value_or_a_forbidden_target_are_invalid(CombatStrategyRule rule)
    {
        Assert.False(rule.IsValid());
    }

    [Theory]
    [MemberData(nameof(ValidRules))]
    public void Rules_with_the_value_their_condition_needs_are_valid(CombatStrategyRule rule)
    {
        Assert.True(rule.IsValid());
    }

    public static TheoryData<CombatStrategyRule> InvalidRules() => new()
    {
        new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.LifeAtMost),
        new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.LifeAtMost, CombatRuleValue.Armor(ArmorCategory.Light)),
        new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(101)),
        new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.ArmorIs, new(CombatValueKind.Armor, "Plate")),
        new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always, CombatRuleValue.Life(50)),
        new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.HighestAggro, CombatRuleValue.Life(50)),
        new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.ArchetypeIs, CombatRuleValue.Archetype(" ")),
        new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.ArchetypeIs, CombatRuleValue.Archetype("fighter-id")),
        new(CombatPower.Heal, CombatRuleTarget.Allies, CombatRuleCondition.ArchetypeIs, CombatRuleValue.Archetype("fighter-id")),
        new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.HighestAggro),
        new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.LowestAggro)
    };

    public static TheoryData<CombatStrategyRule> ValidRules() => new()
    {
        new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always),
        new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.LifeAtLeast, CombatRuleValue.Life(30)),
        new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.ArmorIs, CombatRuleValue.Armor(ArmorCategory.Heavy)),
        new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.WeaponSizeIs, CombatRuleValue.WeaponSize(WeaponSize.Light)),
        new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.WeaponTypeIs, CombatRuleValue.WeaponType(WeaponDamageCategory.Cutting)),
        new(CombatPower.Heal, CombatRuleTarget.Allies, CombatRuleCondition.HasEffect, CombatRuleValue.Effect(StatusEffect.Poisoned)),
        new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.LacksEffect, CombatRuleValue.Effect(StatusEffect.Scared)),
        new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.HighestAggro),
        new(CombatPower.Heal, CombatRuleTarget.Allies, CombatRuleCondition.LowestAggro),
        new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.ArchetypeIs, CombatRuleValue.Archetype("fighter-id"))
    };
}
