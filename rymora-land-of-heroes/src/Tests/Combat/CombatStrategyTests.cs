using System.Text.Json;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class CombatStrategyTests
{
    [Fact]
    public void Default_power_can_use_a_guid_independent_of_its_behavior()
    {
        var id = Guid.NewGuid().ToString();
        var power = new PowerDefinition(id, "Healing", CombatPower.Heal, 2, 1, 5, [], IsDefault: true);
        var catalog = new PowerCatalog([power]);
        Assert.Equal(id, catalog.Get(CombatPower.Heal).Id);
        Assert.Throws<ArgumentException>(() => new PowerCatalog([power, power with { Id = Guid.NewGuid().ToString() }]));
    }

    [Fact]
    public void Configured_power_uses_its_own_cast_time_and_formula()
    {
        var hero = TestObjectMother.CreateCreature("Hero", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        var monster = TestObjectMother.CreateCreature("Monster", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow sword", 100);
        monster.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow claws", 100);
        var power = new PowerDefinition("fire", "Flame", CombatPower.GoblinPunch, 2, 8, 8,
            [new PowerStatTerm(PowerStatKind.Attribute, "Wisdom", 3)]).WithTest();
        hero.SetCombatStrategy([new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: "fire")]);
        var combat = new CombatInstance([hero], [monster], TestObjectMother.CreateGameConfig().Combat,
            new SequenceRandomSource(50, 8), progressionRandomSource: new SequenceRandomSource(1, 1, 1),
            initiativeRandomSource: new SequenceRandomSource(100, 1), powers: new PowerCatalog([power]));

        combat.RunTurn(1);
        Assert.Equal(1000, monster.Life);
        combat.RunTurn(1);

        Assert.Equal(989, monster.Life);
        Assert.Equal("fire", Assert.Single(combat.RecentEvents, e => e.Type == CombatEventType.PowerHit).PowerId);
    }

    [Theory]
    [InlineData(100, 1, 20)]
    [InlineData(75, 1, 25)]
    [InlineData(50, 1, 30)]
    [InlineData(25, 1, 35)]
    [InlineData(10, 1, 38)]
    [InlineData(100, 5, 10)]
    [InlineData(100, -1, 40)]
    [InlineData(10, -1, 22)]
    public void Target_life_scaling_adjusts_only_stat_contributions(int targetLife, int coefficient, float damage)
    {
        var hero = TestObjectMother.CreateCreature("Hero", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        var monster = TestObjectMother.CreateCreature("Monster", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow sword", 100);
        monster.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow claws", 100);
        monster.TakeDamage(1000 - targetLife * 10);
        var power = new PowerDefinition("test", "Test", CombatPower.GoblinPunch, 2, 10, 10,
            [new PowerStatTerm(PowerStatKind.Attribute, "Wisdom", 20)]).WithTest();
        var json = JsonSerializer.SerializeToNode(power)!;
        json["LifeScaling"] = JsonSerializer.SerializeToNode(new { NeutralPercent = 50, Coefficient = coefficient });
        power = JsonSerializer.Deserialize<PowerDefinition>(json.ToJsonString())!;
        hero.SetCombatStrategy([new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: "test")]);
        var combat = new CombatInstance([hero], [monster], TestObjectMother.CreateGameConfig().Combat,
            new SequenceRandomSource(50, 10), initiativeRandomSource: new SequenceRandomSource(100, 1), powers: new PowerCatalog([power]));

        combat.RunTurn(2);

        Assert.Equal(damage, Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit).Damage, 4);
    }

    [Fact]
    public void Legacy_divide_flag_uses_the_new_linear_scaling()
    {
        var hero = TestObjectMother.CreateCreature("Hero", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        var monster = TestObjectMother.CreateCreature("Monster", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow sword", 100);
        monster.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow claws", 100);
        monster.TakeDamage(750);
        var power = new PowerDefinition("legacy", "Old", CombatPower.GoblinPunch, 2, 10, 10,
            [new PowerStatTerm(PowerStatKind.Attribute, "Wisdom", 20)], DivideByTargetLife: true).WithTest();
        hero.SetCombatStrategy([new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: "legacy")]);
        var combat = new CombatInstance([hero], [monster], TestObjectMother.CreateGameConfig().Combat,
            new SequenceRandomSource(50, 10), initiativeRandomSource: new SequenceRandomSource(100, 1), powers: new PowerCatalog([power]));

        combat.RunTurn(2);

        Assert.Equal(35, Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit).Damage, 4);
    }

    [Fact]
    public void Catalog_rejects_invalid_life_scaling()
    {
        var power = new PowerDefinition("test", "Test", CombatPower.Heal, 2, 1, 5, []);
        Assert.Throws<ArgumentException>(() => new PowerCatalog([power with { LifeScaling = new(-1, 1) }]));
        Assert.Throws<ArgumentException>(() => new PowerCatalog([power with { LifeScaling = new(101, 1) }]));
        Assert.Throws<ArgumentException>(() => new PowerCatalog([power with { LifeScaling = new(50, float.NaN) }]));
    }

    [Fact]
    public void Configured_heal_uses_its_own_values_and_can_target_an_ally()
    {
        var healer = TestObjectMother.CreateCreature("Healer", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        var ally = TestObjectMother.CreateCreature("Ally", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        var monster = TestObjectMother.CreateCreature("Monster", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        foreach (var creature in new[] { healer, ally, monster })
            creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow weapon", 100);
        ally.TakeDamage(100);
        var power = new PowerDefinition("mend", "Mend", CombatPower.Heal, 2, 12, 12, []);
        healer.SetCombatStrategy([new(CombatPower.Heal, CombatRuleTarget.Allies, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(90), "mend")]);
        var combat = new CombatInstance([healer, ally], [monster], TestObjectMother.CreateGameConfig().Combat,
            new SequenceRandomSource(12), initiativeRandomSource: new SequenceRandomSource(100, 50, 1), powers: new PowerCatalog([power]));

        combat.RunTurn(2);

        Assert.Equal(912, ally.Life);
        Assert.Equal("mend", Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.Healed).PowerId);
    }

    [Fact]
    public void Catalog_rejects_unknown_stats_duplicate_ids_and_incompatible_effects()
    {
        var power = new PowerDefinition("test", "Test", CombatPower.Heal, 2, 1, 5, []);
        Assert.Throws<ArgumentException>(() => new PowerCatalog([power, power with { Id = "TEST" }]));
        Assert.Throws<ArgumentException>(() => new PowerCatalog([power with { Terms = [new(PowerStatKind.Skill, "Missing", 1)] }]));
        var catalog = new PowerCatalog([power]);
        Assert.Throws<InvalidOperationException>(() => catalog.Get(CombatPower.GoblinPunch, "test"));
    }

    [Fact]
    public void Each_monster_uses_its_own_rules_against_the_correct_side()
    {
        var hero = TestObjectMother.CreateCreature("Hero", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        var healer = TestObjectMother.CreateCreature("Healer", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        var attacker = TestObjectMother.CreateCreature("Attacker", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        foreach (var creature in new[] { hero, healer, attacker })
        {
            creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow weapon", 30);
        }
        attacker.TakeDamage(600);
        healer.SetCombatStrategy([new(CombatPower.Heal, CombatRuleTarget.Allies, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(50))]);
        attacker.SetCombatStrategy([new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always)]);
        var combat = new CombatInstance([hero], [healer, attacker], TestObjectMother.CreateGameConfig().Combat,
            new SequenceRandomSource(5, 50, 7), initiativeRandomSource: new SequenceRandomSource(100, 50, 1));

        combat.RunTurn(1);

        Assert.Same(attacker, combat.Monsters[0].ActiveCast!.Target.Creature);
        Assert.Same(hero, combat.Monsters[1].ActiveCast!.Target.Creature);
        combat.RunTurn(5);
        Assert.Contains(combat.RecentEvents, entry => entry.Type == CombatEventType.Healed && entry.Target.Creature == attacker);
        Assert.Contains(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit && entry.Target.Creature == hero);
    }

    [Fact]
    public void Basic_attacks_use_aggro_and_the_same_hero_casts_on_the_rule_target()
    {
        var hero = TestObjectMother.CreateCreature("Hero", agilitySpeedsWeapons: false).WithoutAgility();
        var threatening = TestObjectMother.CreateCreature("Guard", new(100, 0), agilitySpeedsWeapons: false).WithoutAgility();
        threatening.Properties[PropertyType.Threat].AddPoints(200);
        var wounded = TestObjectMother.CreateCreature("Scout", new(100, 0), agilitySpeedsWeapons: false).WithoutAgility();
        wounded.TakeDamage(70);
        hero.SetCombatStrategy([new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(30))]);
        TestObjectMother.MakePowersUnresistible(hero);
        var combat = new CombatInstance([hero], [threatening, wounded], TestObjectMother.CreateGameConfig().Combat);

        combat.RunTurn(1);

        var attack = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.Hit && entry.Source.Creature == hero);
        Assert.Same(threatening, attack.Target.Creature);
        var cast = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerCastStarted);
        Assert.Same(wounded, cast.Target.Creature);
        Assert.DoesNotContain(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit);

        combat.RunTurn(5);

        var powerHit = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit);
        Assert.Same(wounded, powerHit.Target.Creature);
        Assert.True(wounded.Life < 30);
    }

    [Theory]
    [InlineData(CombatPower.Heal, CombatRuleTarget.Allies)]
    [InlineData(CombatPower.GoblinPunch, CombatRuleTarget.Enemies)]
    public void Starting_a_power_spends_spirit_points_and_prevents_casting_when_they_run_out(
        CombatPower power, CombatRuleTarget target)
    {
        var hero = TestObjectMother.CreateCreature("Hero", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        var enemy = TestObjectMother.CreateCreature("Enemy", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        hero.SetCombatStrategy([new(power, target, CombatRuleCondition.Always)]);
        var combat = new CombatInstance([hero], [enemy], TestObjectMother.CreateGameConfig().Combat);

        combat.RunTurn(1);
        Assert.Equal(40, hero.SpiritPoints);
        combat.RunTurn(5);
        Assert.Equal(40, hero.SpiritPoints);
        combat.RunTurn(6);
        combat.RunTurn(6);
        combat.RunTurn(6);

        Assert.Equal(0, hero.SpiritPoints);
        Assert.Null(combat.Heroes[0].ActiveCast);
        Assert.Equal(3, combat.RecentEvents.Count(entry => entry.Type == CombatEventType.PowerCastStarted));
    }

    [Fact]
    public void A_material_cost_blocks_casting_until_all_units_are_available_and_spends_them_at_cast_start()
    {
        var hero = TestObjectMother.CreateCreature("Hero", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        var enemy = TestObjectMother.CreateCreature("Enemy", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow sword", 100);
        enemy.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow claws", 100);
        hero.TakeDamage(20);
        hero.Inventory.AddItem(new("Bandages", 1, 1, 1, Kind: MaterialKind.Bandages));
        var power = new PowerDefinition("material-heal", "Material Heal", CombatPower.Heal, 2, 5, 5, [])
        {
            SpiritPointCost = 0,
            MaterialCost = new(MaterialKind.Bandages, 2)
        };
        hero.SetCombatStrategy([new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.Always, PowerId: power.Id)]);
        var combat = new CombatInstance([hero], [enemy], TestObjectMother.CreateGameConfig().Combat, powers: new PowerCatalog([power]));
        var initialSpirit = hero.SpiritPoints;
        var injuredLife = hero.Life;

        combat.RunTurn(1);
        Assert.Null(combat.Heroes[0].ActiveCast);
        Assert.Equal(1, hero.Inventory.GetQuantity("Bandages", 1));

        hero.Inventory.AddItem(new("Bandages", 2, 1, 1, Kind: MaterialKind.Bandages));
        combat.RunTurn(1);
        Assert.Equal(power.Id, combat.Heroes[0].ActiveCast?.PowerId);
        Assert.Empty(hero.Inventory.Items);
        Assert.Equal(injuredLife, hero.Life);

        combat.RunTurn(1);
        Assert.Equal(injuredLife + 5, hero.Life);
        Assert.Equal(initialSpirit, hero.SpiritPoints);
        Assert.Equal(power.Id, Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.Healed).PowerId);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(10, 3)]
    public void Meditate_channels_for_one_second_and_recovers_spirit_points_using_spirit_speaking(int extraSkillPoints, int recovery)
    {
        var hero = TestObjectMother.CreateCreature("Hero", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        var enemy = TestObjectMother.CreateCreature("Enemy", new(1000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        hero.SetCombatStrategy([new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.Always)]);
        var combat = new CombatInstance([hero], [enemy], TestObjectMother.CreateGameConfig().Combat);
        combat.RunTurn(6);
        Assert.Equal(40, hero.SpiritPoints);

        hero.Skills[SkillType.SpiritSpeaking].AddPoints(extraSkillPoints);
        hero.SetCombatStrategy([new(CombatPower.Meditate, CombatRuleTarget.Self, CombatRuleCondition.Always)]);
        Assert.True(PowerCatalog.Default.Get(CombatPower.Meditate).Channeling);
        combat.RunTurn(0.5f);
        Assert.Equal(40, hero.SpiritPoints);
        combat.RunTurn(0.5f);
        Assert.Equal(40 + recovery, hero.SpiritPoints);
    }

    [Fact]
    public void First_matching_rule_heals_a_living_ally_and_cast_keeps_its_target()
    {
        var hero = TestObjectMother.CreateCreature("Healer", agilitySpeedsWeapons: false).WithoutAgility();
        var ally = TestObjectMother.CreateCreature("Ally", agilitySpeedsWeapons: false).WithoutAgility();
        var fallen = TestObjectMother.CreateCreature("Fallen", agilitySpeedsWeapons: false).WithoutAgility();
        var monster = TestObjectMother.CreateCreature("Goblin", agilitySpeedsWeapons: false).WithoutAgility();
        ally.TakeDamage(60);
        fallen.TakeDamage(fallen.MaxLife);
        hero.SetCombatStrategy([
            new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(20)),
            new(CombatPower.Heal, CombatRuleTarget.Allies, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(50)),
            new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always)
        ]);
        var combat = new CombatInstance([hero, ally, fallen], [monster], TestObjectMother.CreateGameConfig().Combat);

        combat.RunTurn(1);
        var cast = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerCastStarted);
        Assert.Equal(CombatPower.Heal, cast.Power);
        Assert.Same(ally, cast.Target.Creature);

        hero.TakeDamage(95);
        combat.RunTurn(5);

        var heal = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.Healed);
        Assert.Same(ally, heal.Target.Creature);
        Assert.False(fallen.IsAlive);
        Assert.DoesNotContain(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit);
    }

    [Fact]
    public void Power_cast_does_not_hit_a_dead_target_and_rechecks_rules_for_survivors()
    {
        var hero = TestObjectMother.CreateCreature("Hero", agilitySpeedsWeapons: false).WithoutAgility();
        var originalTarget = TestObjectMother.CreateCreature("First", agilitySpeedsWeapons: false).WithoutAgility();
        var survivor = TestObjectMother.CreateCreature("Second", agilitySpeedsWeapons: false).WithoutAgility();
        originalTarget.TakeDamage(20);
        hero.SetCombatStrategy([new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always)]);
        TestObjectMother.MakePowersUnresistible(hero);
        var combat = new CombatInstance([hero], [originalTarget, survivor], TestObjectMother.CreateGameConfig().Combat);

        combat.RunTurn(5);
        originalTarget.TakeDamage(originalTarget.Life);
        combat.RunTurn(1);

        Assert.DoesNotContain(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit);
        Assert.Same(survivor, combat.Heroes[0].ActiveCast?.Target.Creature);
        combat.RunTurn(5);

        var powerHit = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit);
        Assert.Same(survivor, powerHit.Target.Creature);
    }

    [Fact]
    public void A_rule_checks_each_living_target_for_its_configured_percentage_before_trying_the_next_rule()
    {
        var hero = TestObjectMother.CreateCreature("Hero", agilitySpeedsWeapons: false).WithoutAgility();
        var healthier = TestObjectMother.CreateCreature("Guard", agilitySpeedsWeapons: false).WithoutAgility();
        var eligible = TestObjectMother.CreateCreature("Scout", new(100, 0), agilitySpeedsWeapons: false).WithoutAgility();
        var wounded = TestObjectMother.CreateCreature("Wounded", new(100, 0), agilitySpeedsWeapons: false).WithoutAgility();
        var fallen = TestObjectMother.CreateCreature("Fallen", new(100, 0), agilitySpeedsWeapons: false).WithoutAgility();
        eligible.TakeDamage(70);
        wounded.TakeDamage(90);
        wounded.Properties[PropertyType.Threat].AddPoints(200);
        fallen.TakeDamage(fallen.MaxLife);
        hero.SetCombatStrategy([
            new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(30)),
            new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.LifeAtLeast, CombatRuleValue.Life(100))
        ]);
        var combat = new CombatInstance([hero], [healthier, fallen, eligible, wounded], TestObjectMother.CreateGameConfig().Combat);

        combat.RunTurn(0.5f);

        var cast = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerCastStarted);
        Assert.Equal(CombatPower.GoblinPunch, cast.Power);
        Assert.Same(eligible, cast.Target.Creature);
    }
}
