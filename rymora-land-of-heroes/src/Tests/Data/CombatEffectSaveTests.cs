using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Data;

public sealed class CombatEffectSaveTests
{
    private static SaveData RoundTrip(SaveData save) => JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(save))!;

    private static GameApplication Restore(GameApplication application, SaveData save, EffectCatalog? effects = null) =>
        SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            effects: effects ?? Catalog, combatValues: CombatValues);

    private static SaveData Save(GameApplication application) => RoundTrip(application.CreateSaveData(DateTimeOffset.UnixEpoch));

    private static (Combatant Hero, Combatant Monster) Combatants(GameApplication application)
    {
        var combat = application.ActiveCombats["party-1"];
        return (combat.Heroes[0], combat.Monsters[0]);
    }

    [Fact]
    public void Active_effects_with_their_scaling_time_left_and_source_survive_a_save()
    {
        var application = ApplicationInCombat();
        var (hero, monster) = Combatants(application);
        monster.ApplyEffect(new ActiveEffect(Poison, 2.5f, remainingSeconds: 7, hero, elapsedSeconds: 3));

        var restored = Restore(application, Save(application));

        var (restoredHero, restoredMonster) = Combatants(restored);
        var effect = Assert.Single(restoredMonster.ActiveEffects);
        Assert.Equal((PoisonId, 2.5f, 7f, 3f), (effect.Definition.Id, effect.Scaling, effect.RemainingSeconds, effect.ElapsedSeconds));
        Assert.Equal(7.5f, Assert.Single(effect.Parts<DamageOnAttackPart>()).Damage);
        Assert.Same(restoredHero, effect.Source);
    }

    [Fact]
    public void Effects_on_heroes_survive_a_save_too()
    {
        var application = ApplicationInCombat();
        var (hero, monster) = Combatants(application);
        hero.ApplyEffect(new ActiveEffect(Focus, 1, 5, monster));

        var (restoredHero, _) = Combatants(Restore(application, Save(application)));

        Assert.Equal(10, restoredHero.GetProperty(PropertyType.Hit));
    }

    [Fact]
    public void A_vitality_bonus_survives_a_save_with_the_life_that_was_gained_under_it()
    {
        var application = ApplicationInCombat();
        var (hero, monster) = Combatants(application);
        var baseMaxLife = hero.Creature.MaxLife;
        var vigor = AttributeEffect("vigor", AttributeType.Vitality, 10);
        hero.ApplyEffect(new ActiveEffect(vigor, 1, 5, monster));
        hero.Creature.Heal(1000);

        var (restoredHero, _) = Combatants(Restore(application, Save(application), new EffectCatalog([.. Catalog.All, vigor])));

        Assert.Equal(baseMaxLife + 20, restoredHero.Creature.MaxLife);
        Assert.Equal(baseMaxLife + 20, restoredHero.Creature.Life);
        Assert.Equal(baseMaxLife, restoredHero.Creature.BaseMaxLife);
    }

    [Fact]
    public void A_vitality_bonus_whose_effect_left_the_catalog_does_not_outlast_the_save()
    {
        var application = ApplicationInCombat();
        var (hero, monster) = Combatants(application);
        var baseMaxLife = hero.Creature.MaxLife;
        hero.ApplyEffect(new ActiveEffect(AttributeEffect("vigor", AttributeType.Vitality, 10), 1, 5, monster));
        hero.Creature.Heal(1000);

        var (restoredHero, _) = Combatants(Restore(application, Save(application)));

        Assert.Equal(baseMaxLife, restoredHero.Creature.MaxLife);
        Assert.Equal(baseMaxLife, restoredHero.Creature.Life);
    }

    [Fact]
    public void A_restored_slow_keeps_the_cooldown_it_was_saved_with_and_still_ends()
    {
        var application = ApplicationInCombat();
        var (hero, monster) = Combatants(application);
        var unslowedTotal = monster.MainHandCooldown.TotalCooldown;
        monster.ApplyEffect(new ActiveEffect(Slow, 1, 10, hero));
        var savedTotal = monster.MainHandCooldown.TotalCooldown;

        var (_, restoredMonster) = Combatants(Restore(application, Save(application)));

        Assert.Equal(savedTotal, restoredMonster.MainHandCooldown.TotalCooldown);
        restoredMonster.RemoveEffect(restoredMonster.ActiveEffects.Single());
        Assert.Equal(unslowedTotal, restoredMonster.MainHandCooldown.TotalCooldown, 3);
    }

    [Fact]
    public void A_restored_burn_keeps_ticking_where_it_was()
    {
        var application = ApplicationInCombat();
        var (hero, monster) = Combatants(application);
        hero.ApplyEffect(new ActiveEffect(Burn, 1, remainingSeconds: 9, monster, elapsedSeconds: 1));
        var restored = Restore(application, Save(application));
        var restoredCombat = restored.ActiveCombats["party-1"];

        restoredCombat.RunTurn(1);

        var life = restoredCombat.Heroes[0].Creature;
        Assert.Equal(life.MaxLife * 0.9f, life.Life, 3);
    }

    [Fact]
    public void An_effect_that_left_the_catalog_is_dropped_on_load()
    {
        var application = ApplicationInCombat();
        var (hero, monster) = Combatants(application);
        monster.ApplyEffect(new ActiveEffect(Slow, 1, 10, hero));
        monster.ApplyEffect(new ActiveEffect(Burn, 1, 10, hero));

        var restored = Restore(application, Save(application), new EffectCatalog([Burn]));

        Assert.Equal([BurnId], Combatants(restored).Monster.ActiveEffects.Select(effect => effect.Definition.Id));
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(float.NaN)]
    public void An_active_effect_with_a_scaling_below_one_is_rejected(float scaling)
    {
        var save = Save(ApplicationInCombat());
        var combat = Assert.Single(save.ActiveCombats);
        var invalid = new ActiveEffectSaveData(SlowId, scaling, RemainingSeconds: 5, ElapsedSeconds: 0);
        var broken = save with { ActiveCombats = [combat with { Monsters = [combat.Monsters[0] with { ActiveEffects = [invalid] }] }] };

        Assert.Throws<InvalidOperationException>(() => SaveValidation.Validate(broken));
    }

    [Fact]
    public void A_save_from_before_effects_loads_with_no_active_effects()
    {
        var application = ApplicationInCombat();
        var save = Save(application);
        var combat = Assert.Single(save.ActiveCombats);
        var older = save with
        {
            ActiveCombats =
            [
                combat with
                {
                    Heroes = combat.Heroes.Select(hero => hero with { ActiveEffects = null }).ToArray(),
                    Monsters = combat.Monsters.Select(monster => monster with { ActiveEffects = null }).ToArray()
                }
            ]
        };

        var restored = Restore(application, older);

        Assert.All(restored.ActiveCombats["party-1"].Heroes.Concat(restored.ActiveCombats["party-1"].Monsters),
            combatant => Assert.Empty(combatant.ActiveEffects));
    }

    [Fact]
    public void An_active_effect_with_no_time_left_is_rejected()
    {
        var save = Save(ApplicationInCombat());
        var combat = Assert.Single(save.ActiveCombats);
        var invalid = new ActiveEffectSaveData(SlowId, Scaling: 1, RemainingSeconds: 0, ElapsedSeconds: 0);
        var broken = save with { ActiveCombats = [combat with { Monsters = [combat.Monsters[0] with { ActiveEffects = [invalid] }] }] };

        Assert.Throws<InvalidOperationException>(() => SaveValidation.Validate(broken));
    }

    [Fact]
    public void Learned_status_effects_that_were_removed_and_the_rules_using_them_are_dropped_on_load()
    {
        var application = ApplicationInCombat();
        var save = Save(application);
        var party = save.Parties.Single();
        var removed = new CombatRuleValue(CombatValueKind.Effect, "Stunned");
        var knowledge = new CombatKnowledgeData(["Heal"],
            [CombatRuleCondition.Always, CombatRuleCondition.HasEffect, CombatRuleCondition.LacksEffect],
            [removed, CombatRuleValue.Effect(SlowId), CombatRuleValue.Life(50)]);
        var hero = party.Members[0] with
        {
            Knowledge = knowledge,
            CombatStrategy =
            [
                new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.HasEffect, removed),
                new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.LacksEffect, CombatRuleValue.Effect(SlowId)),
                new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.Always)
            ]
        };
        var older = save with { Parties = [party with { Members = [hero] }] };

        var restored = Restore(application, older);

        var loaded = restored.Parties.Get("party-1").Members[0];
        Assert.DoesNotContain(removed, loaded.Knowledge.Values);
        Assert.Contains(CombatRuleValue.Effect(SlowId), loaded.Knowledge.Values);
        Assert.Equal([CombatRuleCondition.LacksEffect, CombatRuleCondition.Always], loaded.CombatStrategy.Select(rule => rule.Condition));
    }

    [Fact]
    public void A_cast_saved_before_powers_had_a_test_resolves_its_power_from_the_catalog()
    {
        var application = ApplicationInCombat();
        var (hero, _) = Combatants(application);
        hero.Creature.SetCombatStrategy([new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always)]);
        application.Update(2);
        var save = Save(application);
        var oldDefinition = PowerCatalog.Default.Get(CombatPower.GoblinPunch) with { TestSkill = null, TestAttribute = null, Resistance = null };
        var cast = save.ActiveCombats[0].Heroes[0].ActiveCast! with { Definition = oldDefinition };
        var older = save with { ActiveCombats = [save.ActiveCombats[0] with { Heroes = [save.ActiveCombats[0].Heroes[0] with { ActiveCast = cast }] }] };

        var restored = Restore(application, older);

        Assert.Null(restored.ActiveCombats["party-1"].Heroes[0].ActiveCast!.Definition);
    }
}
