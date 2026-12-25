using System.Text.Json;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

/// <summary>Passive powers: a battle stance is learned, turned on outside combat, and its effect lasts the whole combat.</summary>
public sealed class PassivePowerTests
{
    private static readonly EffectDefinition BulwarkEffect = new("bulwark-effect", "Bulwark", EffectDefinition.UnusedMinimumDuration,
        [new PropertyModifierPart(PropertyType.Protection, 10), new PropertyModifierPart(PropertyType.Threat, 20)]);

    private static readonly EffectDefinition AssaultEffect = new("assault-effect", "Assault", EffectDefinition.UnusedMinimumDuration,
        [new PropertyModifierPart(PropertyType.Hit, 10), new PropertyModifierPart(PropertyType.Threat, -20)]);

    private static readonly PowerDefinition Bulwark = Stance("bulwark", BulwarkEffect);
    private static readonly PowerDefinition Assault = Stance("assault", AssaultEffect);
    private static readonly PowerCatalog Powers = new([Bulwark, Assault]);
    private static readonly EffectCatalog Effects = new([BulwarkEffect, AssaultEffect]);

    private static PowerDefinition Stance(string id, EffectDefinition effect) =>
        new(id, id, CombatPower.Passive, 0, 0, 0, []) { PassiveCategory = PassiveCategory.BattleStance, Effects = [new(effect.Id)] };

    private static Creature Hero(params string[] learned)
    {
        var hero = TestObjectMother.CreateCreature("Hero", new LifeConfig(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow weapon", 100);
        foreach (var id in learned)
        {
            hero.Knowledge.LearnPower(id);
        }

        return hero;
    }

    private static Combatant Fight(Creature hero, Creature? monster = null)
    {
        var combat = new CombatInstance([hero], [monster ?? Hero()], TestObjectMother.CreateGameConfig().Combat, powers: Powers, effects: Effects);
        return combat.Heroes[0];
    }

    [Fact]
    public void An_active_stance_gives_its_property_bonuses_for_the_whole_combat()
    {
        var hero = Hero("bulwark");
        var without = Fight(Hero());
        Assert.True(hero.ActivatePassive("bulwark", Powers));

        var combatant = Fight(hero);
        combatant.ClearEffects();

        Assert.Equal(without.GetProperty(PropertyType.Protection) + 10, combatant.GetProperty(PropertyType.Protection));
        Assert.Equal(without.GetProperty(PropertyType.Threat) + 20, combatant.GetProperty(PropertyType.Threat));
        Assert.True(Assert.Single(combatant.ActiveEffects).IsInnate);
    }

    [Fact]
    public void A_known_stance_that_is_not_active_has_no_effect()
    {
        var combatant = Fight(Hero("bulwark"));

        Assert.Empty(combatant.ActiveEffects);
    }

    [Fact]
    public void Turning_on_a_stance_turns_off_the_one_of_the_same_category()
    {
        var hero = Hero("bulwark", "assault");
        hero.ActivatePassive("bulwark", Powers);

        hero.ActivatePassive("assault", Powers);

        Assert.Equal(["assault"], hero.Knowledge.ActivePassiveIds);
        Assert.Equal(["Assault"], Fight(hero).ActiveEffects.Select(effect => effect.Name));
    }

    [Fact]
    public void A_hero_can_have_no_stance_active()
    {
        var hero = Hero("bulwark");
        hero.ActivatePassive("bulwark", Powers);

        Assert.True(hero.DeactivatePassive("bulwark"));

        Assert.Empty(hero.Knowledge.ActivePassiveIds);
        Assert.Empty(Fight(hero).ActiveEffects);
    }

    [Fact]
    public void Only_a_known_passive_power_can_be_turned_on()
    {
        var hero = Hero("bulwark", "Heal");

        Assert.False(hero.ActivatePassive("assault", Powers));
        Assert.False(hero.ActivatePassive("Heal", PowerCatalog.Default));
        Assert.False(hero.ActivatePassive("missing", Powers));
        Assert.Empty(hero.Knowledge.ActivePassiveIds);
    }

    [Fact]
    public void Unlearning_a_stance_turns_it_off()
    {
        var hero = Hero("bulwark");
        hero.ActivatePassive("bulwark", Powers);

        hero.UnlearnPower("bulwark", Powers);

        Assert.Empty(hero.Knowledge.ActivePassiveIds);
        Assert.Empty(Fight(hero).ActiveEffects);
    }

    [Fact]
    public void A_passive_power_a_creature_is_born_with_or_learns_comes_active_for_heroes_and_monsters_alike()
    {
        var hero = Hero();
        var monster = Hero();
        hero.Knowledge.LearnPower("bulwark", Powers);
        monster.Knowledge.LearnPower("bulwark", Powers);

        var combat = new CombatInstance([hero], [monster], TestObjectMother.CreateGameConfig().Combat, powers: Powers, effects: Effects);

        Assert.Equal(["Bulwark"], combat.Heroes[0].ActiveEffects.Select(effect => effect.Name));
        Assert.Equal(["Bulwark"], combat.Monsters[0].ActiveEffects.Select(effect => effect.Name));
    }

    [Fact]
    public void A_learned_passive_power_does_not_take_the_place_of_the_active_one_of_its_category()
    {
        var hero = Hero();
        hero.Knowledge.LearnPower("bulwark", Powers);

        hero.Knowledge.LearnPower("assault", Powers);

        Assert.Equal(["bulwark"], hero.Knowledge.ActivePassiveIds);
    }

    [Fact]
    public void A_creature_keeps_a_passive_power_off_once_it_is_turned_off()
    {
        var monster = Hero();
        monster.Knowledge.LearnPower("bulwark", Powers);

        monster.DeactivatePassive("bulwark");
        var combat = new CombatInstance([Hero()], [monster], TestObjectMother.CreateGameConfig().Combat, powers: Powers, effects: Effects);

        Assert.Empty(combat.Monsters[0].ActiveEffects);
    }

    [Fact]
    public void The_active_stances_are_kept_in_the_saved_knowledge()
    {
        var hero = Hero("bulwark", "assault");
        hero.ActivatePassive("assault", Powers);

        var json = JsonSerializer.Serialize(hero.Knowledge.ToData());
        var loaded = JsonSerializer.Deserialize<CombatKnowledgeData>(json)!;

        Assert.Equal(["assault"], loaded.ActivePassiveIds);
    }

    [Fact]
    public void A_passive_power_needs_a_category_and_exactly_one_effect()
    {
        Assert.Throws<ArgumentException>(() => PowerCatalog.Validate(Bulwark with { PassiveCategory = null }));
        Assert.Throws<ArgumentException>(() => PowerCatalog.Validate(Bulwark with { Effects = [] }));
        Assert.Throws<ArgumentException>(() => PowerCatalog.Validate(Bulwark with { Effects = [new(BulwarkEffect.Id), new(AssaultEffect.Id)] }));
        PowerCatalog.Validate(Bulwark);
    }

    [Fact]
    public void A_power_that_is_not_passive_cannot_have_a_passive_category()
    {
        Assert.Throws<ArgumentException>(() => PowerCatalog.Validate(PowerCatalog.Default.Get(CombatPower.Heal) with { PassiveCategory = PassiveCategory.BattleStance }));
    }

    [Fact]
    public void A_strategy_rule_cannot_use_a_passive_power()
    {
        var rule = new CombatStrategyRule(CombatPower.Passive, CombatRuleTarget.Self, CombatRuleCondition.Always, PowerId: "bulwark");

        Assert.False(rule.IsValid());
    }

    [Fact]
    public void The_powers_file_reads_a_passive_power_with_its_category_and_effect()
    {
        var json = """
            {"id":"bulwark","name":"Bulwark","category":"Technique","behavior":"Passive","passiveCategory":"BattleStance",
             "minimum":0,"maximum":0,"terms":[],"effects":[{"effectId":"bulwark-effect"}]}
            """;

        var power = JsonSerializer.Deserialize<PowerDefinition>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        Assert.True(power.IsPassive);
        Assert.Equal(PassiveCategory.BattleStance, power.PassiveCategory);
        Assert.Equal([new PowerEffect("bulwark-effect")], power.Effects);
        PowerCatalog.Validate(power);
    }
}
