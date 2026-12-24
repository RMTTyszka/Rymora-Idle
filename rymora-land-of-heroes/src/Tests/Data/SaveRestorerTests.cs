using System.Text.Json;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Data;

public sealed class SaveRestorerTests
{
    [Theory]
    [InlineData(null, 70)]
    [InlineData(0, 0)]
    [InlineData(34, 34)]
    public void Restore_preserves_saved_spirit_points_and_fills_the_pool_for_older_saves(int? savedPoints, int expectedPoints)
    {
        var scenario = ApplicationObjectMother.ApplicationWithMineActionQueued();
        var application = scenario.InputApplication;
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var payload = JsonSerializer.SerializeToNode(save)!;
        var hero = payload["Parties"]!.AsArray().Single(party => party!["PartyId"]!.GetValue<string>() == "party-1")!["Members"]![0]!;
        hero["Attributes"]!["Intuition"] = JsonSerializer.SerializeToNode(new StatSaveData(14));
        if (savedPoints is { } points)
        {
            hero["SpiritPoints"] = points;
        }
        else
        {
            hero.AsObject().Remove("SpiritPoints");
        }

        var restored = SaveRestorer.Restore(payload.Deserialize<SaveData>()!, application.World, application.Config,
            TestObjectMother.CreateMonster, new SequenceRandomSource(1));

        var restoredSave = restored.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restoredHero = restoredSave.Parties.Single(party => party.PartyId == "party-1").Members[0];
        Assert.Equal(expectedPoints, restoredHero.SpiritPoints);
    }

    [Theory]
    [InlineData("Armorcrafting")]
    [InlineData("Bowcrafting")]
    [InlineData("Jewelcrafting")]
    [InlineData("Meditation")]
    public void Skill_removed_from_the_game_is_dropped_from_an_older_save(string removedSkill)
    {
        var scenario = ApplicationObjectMother.ApplicationWithMineActionQueued();
        var save = scenario.InputApplication.CreateSaveData(DateTimeOffset.UnixEpoch);
        var party = save.Parties.Single(entry => entry.PartyId == "party-1");
        var hero = party.Members[0];
        var skills = hero.Skills.ToDictionary();
        skills[removedSkill] = new StatSaveData(12);
        var olderSave = save with { Parties = save.Parties.Select(entry => entry == party ? entry with { Members = [hero with { Skills = skills }] } : entry).ToArray() };

        var restored = SaveRestorer.Restore(olderSave, scenario.InputApplication.World, scenario.InputApplication.Config,
            TestObjectMother.CreateMonster, new SequenceRandomSource(1));

        Assert.Equal(Enum.GetValues<SkillType>().Length, restored.Parties.Get("party-1").Members[0].Skills.All.Count);
    }

    [Theory]
    [InlineData(SkillType.Blacksmithing)]
    [InlineData(SkillType.Vigor)]
    public void Skill_missing_from_an_older_save_starts_with_the_initial_skill_points(SkillType missing)
    {
        var scenario = ApplicationObjectMother.ApplicationWithMineActionQueued();
        var save = scenario.InputApplication.CreateSaveData(DateTimeOffset.UnixEpoch);
        var party = save.Parties.Single(entry => entry.PartyId == "party-1");
        var hero = party.Members[0];
        var olderHero = hero with { Skills = hero.Skills.Where(skill => skill.Key != missing.ToString()).ToDictionary() };
        var olderSave = save with { Parties = save.Parties.Select(entry => entry == party ? entry with { Members = [olderHero] } : entry).ToArray() };

        var restored = SaveRestorer.Restore(olderSave, scenario.InputApplication.World, scenario.InputApplication.Config,
            TestObjectMother.CreateMonster, new SequenceRandomSource(1));

        var restoredSkill = restored.Parties.Get("party-1").Members[0].Skills[missing];
        Assert.Equal(scenario.InputApplication.Config.Progression.InitialSkillPoints, restoredSkill.Points);
    }

    [Fact]
    public void Restore_round_trips_party_inventory_queue_and_selected_party()
    {
        var scenario = ApplicationObjectMother.ApplicationWithMineActionQueued();
        scenario.InputApplication.SelectParty("party-1");
        scenario.InputApplication.Update(0.5f);
        var save = scenario.InputApplication.CreateSaveData(DateTimeOffset.UnixEpoch);

        var restored = SaveRestorer.Restore(
            save,
            scenario.InputApplication.World,
            scenario.InputApplication.Config,
            TestObjectMother.CreateMonster,
            new SequenceRandomSource(1));

        var party = restored.Parties.Get("party-1");
        Assert.Equal("party-1", restored.UI.SelectedPartyId);
        Assert.Equal(0.5f, party.ActionQueue.Current!.CurrentTime);
    }

    [Fact]
    public void Restore_round_trips_automation_runner_error()
    {
        var scenario = ApplicationObjectMother.ApplicationWithInvalidMiningProgram();
        scenario.InputApplication.PlayProgram("party-1");
        scenario.InputApplication.Update(1);
        var save = scenario.InputApplication.CreateSaveData(DateTimeOffset.UnixEpoch);

        var restored = SaveRestorer.Restore(
            save,
            scenario.InputApplication.World,
            scenario.InputApplication.Config,
            TestObjectMother.CreateMonster,
            new SequenceRandomSource(1));

        var runner = restored.Parties.Get("party-1").Automation.Runner;
        Assert.Equal(ProgramRunnerState.Error, runner.State);
        Assert.Contains("cannot mine", runner.ErrorMessage);
    }

    [Fact]
    public void Restore_round_trips_active_combat()
    {
        var scenario = ApplicationObjectMother.ApplicationWithTravelActionQueued(encounterProbability: 100);
        scenario.InputApplication.Update(1);
        var save = scenario.InputApplication.CreateSaveData(DateTimeOffset.UnixEpoch);

        var restored = SaveRestorer.Restore(
            save,
            scenario.InputApplication.World,
            scenario.InputApplication.Config,
            TestObjectMother.CreateMonster,
            new SequenceRandomSource(1));

        Assert.True(restored.Parties.Get("party-1").IsInCombat);
        Assert.True(restored.ActiveCombats.ContainsKey("party-1"));
    }

    [Fact]
    public void Restore_updates_equipped_weapon_size_and_preserves_combat_cooldown_progress()
    {
        var scenario = ApplicationObjectMother.ApplicationWithTravelActionQueued(encounterProbability: 100);
        var application = scenario.InputApplication;
        application.Update(1);
        application.Update(0.25f);
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var original = scenario.AssertParty.Leader!.Equipment.MainHand!;
        var balance = new WeaponTemplate(original.Name, WeaponSize.Heavy, original.DamageCategory);
        var heavySpeed = WeaponStats.For(WeaponSize.Heavy).AttackSpeed;
        var previousCooldown = application.ActiveCombats["party-1"].Heroes[0].MainHandCooldown;

        var restored = SaveRestorer.Restore(
            save, application.World, application.Config, TestObjectMother.CreateMonster, currentWeapons: [balance]);

        var equipped = restored.Parties.Get("party-1").Leader!.Equipment.MainHand!;
        var cooldown = restored.ActiveCombats["party-1"].Heroes[0].MainHandCooldown;
        Assert.Equal(new EquipmentFactory().Create(balance, original.Level), equipped);
        Assert.Equal(heavySpeed, equipped.Stats.AttackSpeed);
        Assert.Equal(equipped, cooldown.Weapon);
        Assert.Equal(previousCooldown.TotalCooldown * heavySpeed / original.Stats.AttackSpeed, cooldown.TotalCooldown);
        Assert.Equal(previousCooldown.CurrentCooldown * heavySpeed / original.Stats.AttackSpeed, cooldown.CurrentCooldown);
        Assert.Equal(previousCooldown.Progress, cooldown.Progress);
    }

    [Fact]
    public void Restore_keeps_the_material_of_a_weapon_and_weighs_it_by_its_current_size()
    {
        var scenario = ApplicationObjectMother.ApplicationWithMineActionQueued();
        var application = scenario.InputApplication;
        var hero = application.Parties.Get("party-1").Leader!;
        hero.Equipment.MainHand = new WeaponInstance("Longsword", 3, WeaponSize.Medium, WeaponDamageCategory.Cutting,
            Id: "long-sword", Weight: 7.5f, Material: "Iron");
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);

        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            currentWeapons: [new WeaponTemplate("Longsword", WeaponSize.Heavy, WeaponDamageCategory.Cutting, Id: "long-sword")]);

        var weapon = restored.Parties.Get("party-1").Leader!.Equipment.MainHand!;
        Assert.Equal((WeaponSize.Heavy, 3, "Iron", 11.25f), (weapon.Size, weapon.Level, weapon.Material, weapon.Weight));
    }

    [Fact]
    public void Restore_updates_weapon_traits_from_the_current_catalog_during_combat()
    {
        var scenario = ApplicationObjectMother.ApplicationWithTravelActionQueued(encounterProbability: 100);
        var application = scenario.InputApplication;
        application.Update(1);
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var original = scenario.AssertParty.Leader!.Equipment.MainHand!;
        var current = original with { Traits = WeaponTrait.Ranged | WeaponTrait.Exotic };

        var restored = SaveRestorer.Restore(save, application.World, application.Config,
            TestObjectMother.CreateMonster, currentWeapons: [current]);

        Assert.Equal(current.Traits, restored.Parties.Get("party-1").Leader!.Equipment.MainHand!.Traits);
        Assert.Equal(current.Traits, restored.ActiveCombats["party-1"].Heroes[0].MainHandCooldown.Weapon.Traits);
    }

    [Fact]
    public void Restore_identifies_a_renamed_weapon_by_its_guid()
    {
        var scenario = ApplicationObjectMother.ApplicationWithTravelActionQueued(encounterProbability: 100);
        var application = scenario.InputApplication;
        var id = Guid.NewGuid().ToString();
        var hero = scenario.AssertParty.Leader!;
        hero.Equipment.MainHand = hero.Equipment.MainHand! with { Id = id };
        application.Update(1);
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var renamed = hero.Equipment.MainHand! with { Name = "Renamed weapon" };

        var restored = SaveRestorer.Restore(save, application.World, application.Config,
            TestObjectMother.CreateMonster, currentWeapons: [renamed]);

        Assert.Equal(id, restored.Parties.Get("party-1").Leader!.Equipment.MainHand!.Id);
        Assert.Equal("Renamed weapon", restored.Parties.Get("party-1").Leader!.Equipment.MainHand!.Name);
        Assert.Equal("Renamed weapon", restored.ActiveCombats["party-1"].Heroes[0].MainHandCooldown.Weapon.Name);
    }

    [Fact]
    public void Restore_renames_crafted_equipment_in_inventory_by_guid()
    {
        var scenario = ApplicationObjectMother.ApplicationWithMineActionQueued();
        var application = scenario.InputApplication;
        var weaponId = Guid.NewGuid().ToString();
        var armorId = Guid.NewGuid().ToString();
        var inventory = application.Parties.Get("party-1").Leader!.Inventory;
        inventory.AddItem(new Item("Old dagger", 1, 1, 1, weaponId, Material: "Iron"));
        inventory.AddItem(new Item("Old armor", 1, 4, 1, armorId, Material: "Iron"));
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);

        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            currentWeapons: [new WeaponTemplate("Dagger", WeaponSize.Light, WeaponDamageCategory.Piercing, Id: weaponId)],
            currentEquipment: [new ArmorTemplate("Chain Mail", ArmorCategory.Medium, armorId)]);

        var restoredInventory = restored.Parties.Get("party-1").Leader!.Inventory;
        Assert.Equal("Dagger", restoredInventory.GetItem(weaponId, 1)!.Name);
        Assert.Equal("Chain Mail", restoredInventory.GetItem(armorId, 1)!.Name);
        Assert.Equal("Iron", restoredInventory.GetItem(armorId, 1)!.Material);
    }

    [Fact]
    public void Restore_keeps_item_uses_and_follows_catalog_renames()
    {
        var application = ApplicationObjectMother.ApplicationWithMineActionQueued().InputApplication;
        var item = new ItemTemplate("fang-id", "Old Fang", 2, 0.5f, ItemUses.Ingredient | ItemUses.Sellable);
        application.Parties.Get("party-1").Leader!.Inventory.AddItem(Item.FromTemplate(item, 4));
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);

        var kept = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster);
        var renamed = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            currentItems: new ItemCatalog([new ItemTemplate("fang-id", "Fang", 2, 0.5f, ItemUses.Consumable)]));

        var saved = kept.Parties.Get("party-1").Leader!.Inventory.GetItem("fang-id", 2)!;
        Assert.Equal(ItemUses.Ingredient | ItemUses.Sellable, saved.Uses);
        Assert.Equal(4, saved.Quantity);
        var current = renamed.Parties.Get("party-1").Leader!.Inventory.GetItem("fang-id", 2)!;
        Assert.Equal("Fang", current.Name);
        Assert.Equal(ItemUses.Consumable, current.Uses);
    }

    [Fact]
    public void Restore_resolves_renamed_materials_and_equipment_by_guid()
    {
        var scenario = ApplicationObjectMother.ApplicationWithMineActionQueued();
        var application = scenario.InputApplication;
        var party = application.Parties.Get("party-1");
        var materialId = Guid.NewGuid().ToString();
        var armorId = Guid.NewGuid().ToString();
        party.Leader!.Inventory.AddItem(new Item("Old ore", 1, 2, 3, materialId));
        party.Leader!.Equipment.Chest = new ArmorInstance("Old armor", 1, ArmorCategory.Light, armorId);
        application.StartRecordingMacro("party-1");
        application.RecordLocalGatherAction("party-1", MacroActionKind.CutWood,
            new MaterialItem("Old ore", 1, 2, materialId), RepeatPolicy.Once);
        application.RecordSellAction("party-1", new MaterialItem("Old ore", 1, 2, materialId));
        application.SaveRecordingMacro("party-1", "Sell ore");
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);

        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            currentMaterials: [new MaterialItem("New ore", 1, 2, materialId, MaterialKind.Ore)],
            currentEquipment: [new ArmorTemplate("New armor", ArmorCategory.Medium, armorId)]);

        var result = restored.Parties.Get("party-1");
        Assert.Equal("New ore", result.Leader!.Inventory.GetItem(materialId, 1)!.Name);
        Assert.Equal(MaterialKind.Ore, result.Leader!.Inventory.GetItem(materialId, 1)!.Kind);
        Assert.Equal("New armor", result.Leader!.Equipment.Chest!.Name);
        Assert.Equal(ArmorCategory.Medium, result.Leader!.Equipment.Chest!.Category);
        var actions = Assert.Single(result.Automation.Macros).Actions;
        var gather = Assert.IsType<GatherMacroAction>(actions[0]);
        Assert.Equal(materialId, gather.ItemId);
        Assert.Equal("New ore", gather.ItemName);
        var macro = Assert.IsType<SellMacroAction>(actions[1]);
        Assert.Equal(materialId, macro.ItemId);
        Assert.Equal("New ore", macro.ItemName);
    }

    [Fact]
    public void Restore_preserves_play_time()
    {
        var scenario = ApplicationObjectMother.ApplicationWithMineActionQueued();
        scenario.InputApplication.Update(1.5f);
        var save = scenario.InputApplication.CreateSaveData(DateTimeOffset.UnixEpoch);

        var restored = SaveRestorer.Restore(
            save,
            scenario.InputApplication.World,
            scenario.InputApplication.Config,
            TestObjectMother.CreateMonster,
            new SequenceRandomSource(1));

        Assert.Equal(1.5f, restored.PlayTimeSeconds);
    }

    [Fact]
    public void Restore_round_trips_party_encounter_travel_seconds()
    {
        var scenario = ApplicationObjectMother.ApplicationWithTravelActionQueued();
        scenario.AssertParty.EncounterState.AddTravelTime(1.75f);
        var save = scenario.InputApplication.CreateSaveData(DateTimeOffset.UnixEpoch);

        var restored = SaveRestorer.Restore(
            save,
            scenario.InputApplication.World,
            scenario.InputApplication.Config,
            TestObjectMother.CreateMonster,
            new SequenceRandomSource(1));

        Assert.Equal(1.75f, restored.Parties.Get("party-1").EncounterState.TravelSecondsSinceReset);
    }

    [Fact]
    public void GameConfig_exposes_save_auto_save_interval()
    {
        var config = TestObjectMother.CreateGameConfig();

        Assert.Equal(30, config.Save.AutoSaveIntervalSeconds);
    }

    [Fact]
    public void Restore_applies_saved_current_screen()
    {
        var save = new SaveData(
            SaveData.CurrentVersion,
            DateTimeOffset.UnixEpoch,
            PlayTimeSeconds: 0,
            SelectedPartyId: null,
            CurrentScreen: nameof(Screen.Combat),
            Parties: Array.Empty<PartySaveData>(),
            ActiveCombats: Array.Empty<CombatSaveData>());

        var restored = SaveRestorer.Restore(
            save,
            TestObjectMother.CreateWorld(new SequenceRandomSource(1)),
            TestObjectMother.CreateGameConfig(),
            TestObjectMother.CreateMonster,
            new SequenceRandomSource(1));

        Assert.Equal(Screen.Combat, restored.UI.CurrentScreen);
    }
}
