using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Data;

public sealed class CombatStrategySaveTests
{
    [Theory]
    [InlineData(CombatPower.Heal, "self")]
    [InlineData(CombatPower.GoblinPunch, "hero")]
    public void Monster_active_cast_and_strategy_survive_save_and_rebind_targets(CombatPower power, string target)
    {
        var application = CreateApplication(weaponAttackTime: 30);
        var original = application.ActiveCombats["party-1"];
        var monster = original.Monsters[0];
        var rule = power == CombatPower.Heal
            ? new CombatStrategyRule(power, CombatRuleTarget.Self, CombatRuleCondition.Always)
            : new CombatStrategyRule(power, CombatRuleTarget.Enemies, CombatRuleCondition.Always);
        monster.Creature.SetCombatStrategy([rule]);
        TestObjectMother.MakePowersUnresistible(monster.Creature);
        application.Update(2);
        var originalCast = Assert.IsType<CombatPowerCast>(monster.ActiveCast);

        var restored = Restore(application, RoundTrip(application.CreateSaveData(DateTimeOffset.UnixEpoch)));
        var combat = restored.ActiveCombats["party-1"];
        var restoredMonster = combat.Monsters[0];
        var restoredCast = Assert.IsType<CombatPowerCast>(restoredMonster.ActiveCast);
        Assert.Equal(rule, Assert.Single(restoredMonster.Creature.CombatStrategy));
        Assert.Equal(originalCast.RemainingSeconds, restoredCast.RemainingSeconds);
        Assert.Same(target == "self" ? restoredMonster : combat.Heroes[0], restoredCast.Target);
        restored.Update(restoredCast.RemainingSeconds);
        Assert.Contains(combat.RecentEvents, entry => entry.Type == (power == CombatPower.Heal ? CombatEventType.Healed : CombatEventType.PowerHit));
    }

    [Theory]
    [InlineData(CombatPower.Heal, "hero")]
    [InlineData(CombatPower.GoblinPunch, "self")]
    [InlineData(CombatPower.Meditate, "hero")]
    public void Validation_rejects_a_monster_cast_target_on_the_wrong_side(CombatPower power, string target)
    {
        var application = CreateApplication();
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var originalCombat = application.ActiveCombats["party-1"];
        var targetId = target == "hero" ? originalCombat.Heroes[0].Creature.Id : originalCombat.Monsters[0].Creature.Id;
        var combat = Assert.Single(save.ActiveCombats);
        var monster = combat.Monsters[0] with { ActiveCast = new CombatPowerCastSaveData(power, targetId, 1) };

        Assert.Throws<InvalidOperationException>(() => SaveValidation.Validate(save with { ActiveCombats = [combat with { Monsters = [monster] }] }));
    }

    [Fact]
    public void Monster_heal_keeps_its_other_monster_target_after_restore()
    {
        var party = new GameParty("party-1", new TilePosition(0, 0));
        party.AddMember(TestObjectMother.CreateCreature("Hero"));
        party.Leader!.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow sword", 30);
        var application = new GameApplication(TestObjectMother.CreateWorld(new SequenceRandomSource()), [party],
            TestObjectMother.CreateGameConfig(), (template, level) =>
            {
                var creature = TestObjectMother.CreateCreature(template.CreatureName, new(100, 0), level);
                creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow claws", 30);
                return creature;
            });
        var rule = new CombatStrategyRule(CombatPower.Heal, CombatRuleTarget.Allies, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(50));
        var combat = application.StartCombat(party.Id, new EncounterTemplate("pair", "Pair",
            [new CreatureTemplate("Healer", [rule]), new CreatureTemplate("Wounded")]));
        combat.Monsters[1].Creature.TakeDamage(60);
        application.Update(2);
        Assert.Same(combat.Monsters[1], combat.Monsters[0].ActiveCast!.Target);

        var restored = Restore(application, RoundTrip(application.CreateSaveData(DateTimeOffset.UnixEpoch)));
        var restoredCombat = restored.ActiveCombats[party.Id];
        var cast = restoredCombat.Monsters[0].ActiveCast!;
        Assert.Same(restoredCombat.Monsters[1], cast.Target);
        var life = cast.Target.Creature.Life;
        restored.Update(cast.RemainingSeconds);
        Assert.True(restoredCombat.Monsters[1].Creature.Life > life);
    }

    [Fact]
    public void Heroes_keep_their_own_ordered_rules_through_a_json_round_trip()
    {
        var application = CreateApplication();
        var heroes = application.Parties.Get("party-1").Members;
        // A power belongs to one hero, so each hero keeps a different one.
        heroes[0].UnlearnPower("GoblinPunch", application.Powers);
        heroes[1].UnlearnPower("Heal", application.Powers);
        CombatStrategyRule[] rules =
        [
            new(CombatPower.Heal, CombatRuleTarget.Allies, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(40)),
            new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(20)),
            new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.LifeAtLeast, CombatRuleValue.Life(70))
        ];
        heroes[0].SetCombatStrategy(rules[..2]);
        heroes[1].SetCombatStrategy([rules[2]]);

        var restored = Restore(application, RoundTrip(application.CreateSaveData(DateTimeOffset.UnixEpoch)));
        var restoredHeroes = restored.Parties.Get("party-1").Members;

        Assert.Equal(rules[..2], restoredHeroes[0].CombatStrategy);
        Assert.Equal(rules[2], Assert.Single(restoredHeroes[1].CombatStrategy));
    }

    [Theory]
    [InlineData(CombatPower.Heal, "self")]
    [InlineData(CombatPower.Heal, "ally")]
    [InlineData(CombatPower.GoblinPunch, "enemy")]
    [InlineData(CombatPower.Meditate, "self")]
    public void Active_cast_rebinds_its_target_to_the_restored_combatant(CombatPower power, string target)
    {
        var application = CreateApplication();
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var originalCombat = application.ActiveCombats["party-1"];
        var targetId = FindTarget(originalCombat, target).Creature.Id;
        var cast = new CombatPowerCastSaveData(power, targetId, 0.75f);

        var restored = Restore(application, RoundTrip(WithCast(save, cast)));
        var restoredCombat = restored.ActiveCombats["party-1"];
        var restoredCast = Assert.IsType<CombatPowerCast>(restoredCombat.Heroes[0].ActiveCast);

        Assert.Equal(power, restoredCast.Power);
        Assert.Equal(0.75f, restoredCast.RemainingSeconds);
        Assert.Same(FindTarget(restoredCombat, target), restoredCast.Target);
        var resaved = restored.CreateSaveData(DateTimeOffset.UnixEpoch);
        Assert.Equal(cast, Assert.Single(resaved.ActiveCombats).Heroes[0].ActiveCast);
    }

    [Fact]
    public void A_partially_finished_heal_resumes_and_affects_the_restored_ally()
    {
        var application = CreateApplication(weaponAttackTime: 30);
        var heroes = application.Parties.Get("party-1").Members;
        heroes[0].SetCombatStrategy([new(CombatPower.Heal, CombatRuleTarget.Allies, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(70))]);
        heroes[1].TakeDamage(50);
        application.Update(2);
        var remaining = application.ActiveCombats["party-1"].Heroes[0].ActiveCast!.RemainingSeconds;
        var expectedSpiritPoints = heroes[0].MaxSpiritPoints - PowerDefinition.DefaultSpiritPointCost;
        Assert.Equal(expectedSpiritPoints, heroes[0].SpiritPoints);
        var save = RoundTrip(application.CreateSaveData(DateTimeOffset.UnixEpoch));

        var restored = Restore(application, save);
        var cast = restored.ActiveCombats["party-1"].Heroes[0].ActiveCast!;
        var ally = restored.Parties.Get("party-1").Members[1];
        Assert.Same(ally, cast.Target.Creature);
        Assert.Equal(remaining, cast.RemainingSeconds);

        restored.Update(remaining - 0.25f);
        Assert.Equal(heroes[1].Life, ally.Life);
        restored.Update(0.25f);

        Assert.True(ally.Life > heroes[1].Life);
        Assert.Null(restored.ActiveCombats["party-1"].Heroes[0].ActiveCast);
        Assert.Equal(expectedSpiritPoints, restored.Parties.Get("party-1").Members[0].SpiritPoints);
    }

    [Fact]
    public void An_older_save_forgets_the_granted_meditate_power_and_cancels_its_cast()
    {
        var application = CreateApplication(weaponAttackTime: 30);
        var hero = application.ActiveCombats["party-1"].Heroes[0];
        hero.Creature.SetCombatStrategy([new(CombatPower.Meditate, CombatRuleTarget.Self, CombatRuleCondition.Always)]);
        application.Update(0.25f);
        Assert.NotNull(hero.ActiveCast);
        var json = JsonSerializer.SerializeToNode(application.CreateSaveData(DateTimeOffset.UnixEpoch))!;
        json["Parties"]![0]!["Members"]![0]!["Skills"]!["Meditation"] = JsonSerializer.SerializeToNode(new StatSaveData(5));

        var restored = Restore(application, json.Deserialize<SaveData>()!);
        var restoredHero = restored.ActiveCombats["party-1"].Heroes[0];

        Assert.False(restoredHero.Creature.Knowledge.KnowsPower("Meditate"));
        Assert.True(restoredHero.Creature.Knowledge.KnowsPower("Heal"));
        Assert.Empty(restoredHero.Creature.CombatStrategy);
        Assert.Null(restoredHero.ActiveCast);
    }

    [Fact]
    public void Removing_the_power_named_by_a_cast_condition_drops_its_value_and_rule_on_load()
    {
        var watched = new PowerDefinition("watched", "Watched", CombatPower.Heal, 2, 1, 1, []);
        var powers = new PowerCatalog([.. PowerCatalog.Default.All, watched]);
        var application = CreateApplication(powers: powers);
        var hero = application.Parties.Get("party-1").Members[0];
        var specific = CombatRuleValue.Power(watched.Id);
        hero.Knowledge.LearnValue(specific);
        hero.Knowledge.LearnValue(CombatRuleValue.AnyPower);
        var anyRule = new CombatStrategyRule(CombatPower.GoblinPunch, CombatRuleTarget.Enemies,
            CombatRuleCondition.IsCasting, CombatRuleValue.AnyPower);
        application.SetCombatStrategy(hero, [anyRule with { Value = specific }, anyRule]);

        var save = RoundTrip(application.CreateSaveData(DateTimeOffset.UnixEpoch));
        var beforeRemoval = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster, powers: powers);
        Assert.Equal(specific, beforeRemoval.Parties.Get("party-1").Members[0].CombatStrategy[0].Value);
        var afterRemoval = Restore(application, save).Parties.Get("party-1").Members[0];
        Assert.Equal(anyRule, Assert.Single(afterRemoval.CombatStrategy));
        Assert.False(afterRemoval.Knowledge.KnowsValue(specific));
        Assert.True(afterRemoval.Knowledge.KnowsValue(CombatRuleValue.AnyPower));
    }

    [Fact]
    public void Existing_save_without_strategy_or_cast_fields_restores_empty_defaults()
    {
        var application = CreateApplication();
        var json = JsonSerializer.SerializeToNode(application.CreateSaveData(DateTimeOffset.UnixEpoch))!;
        foreach (var hero in json["Parties"]![0]!["Members"]!.AsArray())
        {
            hero!.AsObject().Remove(nameof(CreatureSaveData.CombatStrategy));
        }
        foreach (var combatant in json["ActiveCombats"]![0]!["Heroes"]!.AsArray())
        {
            combatant!.AsObject().Remove(nameof(HeroCombatantSaveData.ActiveCast));
        }

        var restored = Restore(application, json.Deserialize<SaveData>()!);

        Assert.All(restored.Parties.Get("party-1").Members, hero => Assert.Empty(hero.CombatStrategy));
        Assert.All(restored.ActiveCombats["party-1"].Heroes, hero => Assert.Null(hero.ActiveCast));
    }

    [Theory]
    [InlineData(CombatPower.Heal, "LowestLifeAlly", "Allies")]
    [InlineData(CombatPower.Heal, "HighestLifeAlly", "Allies")]
    [InlineData(CombatPower.GoblinPunch, "LowestLifeEnemy", "Enemies")]
    [InlineData(CombatPower.GoblinPunch, "HighestLifeEnemy", "Enemies")]
    public void A_saved_strategy_keeps_its_threshold_and_migrates_its_target_to_the_matching_side(
        CombatPower power, string oldTarget, string updatedTarget)
    {
        var application = CreateApplication();
        var json = JsonSerializer.SerializeToNode(application.CreateSaveData(DateTimeOffset.UnixEpoch))!;
        json["Parties"]![0]!["Members"]![0]![nameof(CreatureSaveData.CombatStrategy)] =
            JsonSerializer.SerializeToNode(new[] { new { Power = power, Target = oldTarget, Condition = CombatRuleCondition.LifeAtMost, LifePercent = 35 } });

        var restored = Restore(application, json.Deserialize<SaveData>()!);
        var rule = Assert.Single(restored.Parties.Get("party-1").Members[0].CombatStrategy);

        Assert.Equal(CombatRuleValue.Life(35), rule.Value);
        Assert.Equal(CombatRuleCondition.LifeAtMost, rule.Condition);
        Assert.Equal(power, rule.Power);
        Assert.Equal($"\"{updatedTarget}\"", JsonSerializer.Serialize(rule.Target));
    }

    [Fact]
    public void Validation_rejects_a_strategy_with_an_unsupported_target_for_the_power()
    {
        var save = CreateApplication().CreateSaveData(DateTimeOffset.UnixEpoch);
        var party = Assert.Single(save.Parties);
        var hero = party.Members[0] with
        {
            CombatStrategy = [new(CombatPower.Heal, CombatRuleTarget.Enemies, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(50))]
        };
        var invalid = save with { Parties = [party with { Members = [hero, party.Members[1]] }] };

        Assert.Throws<InvalidOperationException>(() => SaveValidation.Validate(invalid));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Validation_rejects_a_cast_without_positive_finite_remaining_time(float time)
    {
        var application = CreateApplication();
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var id = application.ActiveCombats["party-1"].Monsters[0].Creature.Id;

        Assert.Throws<InvalidOperationException>(() => SaveValidation.Validate(WithCast(save, new(CombatPower.GoblinPunch, id, time))));
    }

    [Theory]
    [InlineData(CombatPower.Heal, "enemy")]
    [InlineData(CombatPower.GoblinPunch, "ally")]
    [InlineData(CombatPower.Heal, "outside")]
    public void Validation_rejects_a_cast_target_outside_the_correct_combat_side(CombatPower power, string target)
    {
        var application = CreateApplication();
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var id = target == "outside" ? "other-battle" : FindTarget(application.ActiveCombats["party-1"], target).Creature.Id;

        Assert.Throws<InvalidOperationException>(() => SaveValidation.Validate(WithCast(save, new(power, id, 0.75f))));
    }

    [Theory]
    [InlineData(CombatRuleTarget.Self)]
    [InlineData(CombatRuleTarget.Allies)]
    [InlineData(CombatRuleTarget.Enemies)]
    public void A_power_that_only_applies_effects_can_be_saved_while_it_is_cast_on_anybody(CombatRuleTarget side)
    {
        var guard = EffectObjectMother.PropertyEffect("guard", PropertyType.Protection, 4);
        var shell = EffectObjectMother.Boon("shell", guard.Id) with { CastingTime = 6 };
        var powers = new PowerCatalog(PowerCatalog.Default.All.Append(shell));
        var effects = new EffectCatalog([guard]);
        var application = CreateApplication(weaponAttackTime: 30, powers, effects);
        application.ActiveCombats["party-1"].Heroes[1].Creature.SetCombatStrategy(
            [new(CombatPower.ApplyEffects, side, CombatRuleCondition.Always, PowerId: shell.Id)]);
        application.Update(2);
        var target = application.ActiveCombats["party-1"].Heroes[1].ActiveCast!.Target.Creature.Id;

        var restored = SaveRestorer.Restore(RoundTrip(application.CreateSaveData(DateTimeOffset.UnixEpoch)), application.World, application.Config,
            TestObjectMother.CreateMonster, powers: powers, effects: effects).ActiveCombats["party-1"];

        Assert.Equal(target, restored.Heroes[1].ActiveCast!.Target.Creature.Id);
    }

    [Fact]
    public void Default_power_with_guid_survives_an_active_cast_save()
    {
        var id = Guid.NewGuid().ToString();
        var definition = new PowerDefinition(id, "Heal", CombatPower.Heal, 6, 5, 5, [], IsDefault: true);
        var powers = new PowerCatalog([definition]);
        var application = CreateApplication(weaponAttackTime: 30, powers: powers);
        var caster = application.ActiveCombats["party-1"].Heroes[0];
        caster.Creature.SetCombatStrategy([new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.Always)]);
        application.Update(1);
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);

        SaveValidation.Validate(save, powers);
        Assert.Equal(id, save.ActiveCombats[0].Heroes[0].ActiveCast!.PowerId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_cast_in_progress_reads_its_power_from_the_current_catalog_after_a_save(bool monsterCaster)
    {
        var definition = new PowerDefinition("flame", "Flame", CombatPower.GoblinPunch, 6, 8, 8, [], LifeScaling: new(50, 1))
            .WithTest() with { Channeling = true };
        var powers = new PowerCatalog(PowerCatalog.Default.All.Append(definition));
        var application = CreateApplication(weaponAttackTime: 30, powers: powers);
        var combat = application.ActiveCombats["party-1"];
        var caster = monsterCaster ? combat.Monsters[0] : combat.Heroes[0];
        caster.Creature.SetCombatStrategy([new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: "flame")]);
        application.Update(2);
        Assert.NotNull(caster.ActiveCast);
        var save = RoundTrip(application.CreateSaveData(DateTimeOffset.UnixEpoch));
        var changed = new PowerCatalog(PowerCatalog.Default.All.Append(definition with
        {
            Minimum = 40,
            Maximum = 40,
            LifeScaling = new(70, -2),
            Channeling = false
        }));

        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            new SequenceRandomSource(50, 40, 50, 50), powers: changed);
        var restoredCombat = restored.ActiveCombats["party-1"];
        var restoredCaster = monsterCaster ? restoredCombat.Monsters[0] : restoredCombat.Heroes[0];
        Assert.Equal("flame", restoredCaster.ActiveCast!.PowerId);
        restored.Update(restoredCaster.ActiveCast.RemainingSeconds);
        var hit = Assert.Single(restoredCombat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit);
        Assert.Equal(40, hit.Damage);
        Assert.Equal("flame", hit.PowerId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_power_removed_from_the_content_is_forgotten_by_the_save(bool monsterCaster)
    {
        var flame = new PowerDefinition("flame", "Flame", CombatPower.GoblinPunch, 6, 8, 8, [], LifeScaling: new(50, 1)).WithTest();
        var powers = new PowerCatalog(PowerCatalog.Default.All.Append(flame));
        var application = CreateApplication(weaponAttackTime: 30, powers: powers);
        var combat = application.ActiveCombats["party-1"];
        var caster = monsterCaster ? combat.Monsters[0] : combat.Heroes[0];
        caster.Creature.SetCombatStrategy([
            new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: "flame"),
            new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.Always)]);
        application.Update(2);
        Assert.NotNull(caster.ActiveCast);
        var save = RoundTrip(application.CreateSaveData(DateTimeOffset.UnixEpoch));

        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster);

        var restoredCombat = restored.ActiveCombats["party-1"];
        var restoredCaster = monsterCaster ? restoredCombat.Monsters[0] : restoredCombat.Heroes[0];
        Assert.Null(restoredCaster.ActiveCast);
        Assert.DoesNotContain(restoredCaster.Creature.CombatStrategy, rule => rule.PowerId == "flame");
        Assert.DoesNotContain("flame", restoredCaster.Creature.Knowledge.PowerIds);
    }

    private static GameApplication CreateApplication(float weaponAttackTime = 1, PowerCatalog? powers = null, EffectCatalog? effects = null)
    {
        var party = new GameParty("party-1", new TilePosition(0, 0));
        party.AddMember(TestObjectMother.CreateCreature("Ayla"));
        party.AddMember(TestObjectMother.CreateCreature("Bram"));
        foreach (var hero in party.Members)
        {
            hero.Equipment.MainHand = hero.Equipment.MainHand!.WithAttackSpeed(weaponAttackTime);
            TestObjectMother.TeachAllCombatKnowledge(hero, powers);
        }

        var application = new GameApplication(TestObjectMother.CreateWorld(new SequenceRandomSource()), [party],
            TestObjectMother.CreateGameConfig(), (template, _) =>
            {
                var monster = TestObjectMother.CreateMonster(template);
                monster.Equipment.MainHand = monster.Equipment.MainHand!.WithAttackSpeed(weaponAttackTime);
                return monster;
            }, powers: powers, effects: effects);
        application.StartCombat(party.Id, new EncounterTemplate("goblin", "Goblin",
            [new CreatureTemplate("Goblin")]));
        return application;
    }

    private static Combatant FindTarget(CombatInstance combat, string target) => target switch
    {
        "self" => combat.Heroes[0],
        "ally" => combat.Heroes[1],
        "enemy" => combat.Monsters[0],
        _ => throw new ArgumentOutOfRangeException(nameof(target))
    };

    private static SaveData WithCast(SaveData save, CombatPowerCastSaveData cast)
    {
        var combat = Assert.Single(save.ActiveCombats);
        var caster = combat.Heroes[0] with { ActiveCast = cast };
        return save with { ActiveCombats = [combat with { Heroes = [caster, combat.Heroes[1]] }] };
    }

    private static SaveData RoundTrip(SaveData save) => JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(save))!;

    private static GameApplication Restore(GameApplication application, SaveData save) =>
        SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster);
}
