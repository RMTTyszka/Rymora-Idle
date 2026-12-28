using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Data;

/// <summary>A save keeps what happened to a creature, never what a rule works out: a changed rule applies to saves that already exist.</summary>
public sealed class SaveDerivedValuesTests
{
    private static (GameApplication Application, Creature Hero) CreateApplication()
    {
        var hero = TestObjectMother.CreateCreature("Ayla");
        var party = new GameParty("party-1", new TilePosition(0, 0));
        party.AddMember(hero);
        var application = new GameApplication(TestObjectMother.CreateWorld(random: new SequenceRandomSource(1)), new[] { party },
            TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster, new SequenceRandomSource(1));
        return (application, hero);
    }

    private static Creature Reload(GameApplication application, GameConfig config)
    {
        var json = JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch));
        var save = JsonSerializer.Deserialize<SaveData>(json)!;
        return SaveRestorer.Restore(save, application.World, config, TestObjectMother.CreateMonster, new SequenceRandomSource(1))
            .Parties.Get("party-1").Members[0];
    }

    [Fact]
    public void The_save_has_no_maximum_life_nor_stat_divisor()
    {
        var (application, _) = CreateApplication();

        var json = JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch));

        Assert.DoesNotContain("MaxLife", json);
        Assert.DoesNotContain("ValueDivisor", json);
        Assert.DoesNotContain("VitalityLifeMultiplier", json);
    }

    [Fact]
    public void A_new_life_rule_changes_the_maximum_life_of_a_saved_hero_and_keeps_its_life_under_it()
    {
        var (application, hero) = CreateApplication();
        var before = hero.MaxLife;

        var raised = Reload(application, application.Config with { Life = application.Config.Life with { BaseLife = application.Config.Life.BaseLife + 100 } });
        var lowered = Reload(application, application.Config with { Life = application.Config.Life with { BaseLife = 10 } });

        Assert.Equal(before + 100, raised.MaxLife);
        Assert.Equal(before, raised.Life);
        Assert.Equal(lowered.MaxLife, lowered.Life);
        Assert.True(lowered.Life < before);
    }

    [Fact]
    public void A_new_stat_divisor_changes_the_value_of_the_points_of_a_saved_hero()
    {
        var (application, hero) = CreateApplication();
        var points = hero.Attributes[AttributeType.Strength].Points;

        var restored = Reload(application, application.Config with { Progression = application.Config.Progression with { AttributeValueDivisor = 10 } });

        Assert.Equal(points, restored.Attributes[AttributeType.Strength].Points);
        Assert.Equal(points / 10, restored.Attributes[AttributeType.Strength].GetValue());
    }

    [Fact]
    public void Training_vitality_raises_the_maximum_life_by_the_formula()
    {
        var (_, hero) = CreateApplication();
        var before = hero.MaxLife;

        hero.Attributes[AttributeType.Vitality].AddPoints(5);

        Assert.Equal(before + 5 / hero.Attributes[AttributeType.Vitality].ValueDivisor * TestObjectMother.CreateGameConfig().Life.VitalityLifeMultiplier, hero.MaxLife, 3);
    }

    [Fact]
    public void A_monster_of_a_saved_combat_follows_the_current_template_of_its_kind()
    {
        var (application, _) = CreateApplication();
        application.StartCombat("party-1", new EncounterTemplate("goblin", "Goblin", [new CreatureTemplate("Goblin")]));
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var edited = new MonsterTemplate("Goblin", new MonsterArchetype("fighter-id", "Fighter"), new LifeConfig(500, 0), default,
            new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
            {
                [EquipmentSlot.MainHand] = [TestObjectMother.CreateWeapon("Club", 1)]
            }), traits: new CreatureTraits { DamageReactions = [new DamageTakenReaction(DamageType.Fire, 50)] });

        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            new SequenceRandomSource(1), monsterOf: id => id == "Goblin" ? edited : null);

        var monster = restored.ActiveCombats["party-1"].Monsters[0].Creature;
        Assert.Equal(500, monster.MaxLife);
        Assert.Single(monster.Traits.DamageReactions);
    }

    [Fact]
    public void A_monster_of_a_saved_combat_reads_its_rank_from_the_current_template_of_its_kind()
    {
        var (application, _) = CreateApplication();
        application.StartCombat("party-1", new EncounterTemplate("goblin", "Goblin", [new CreatureTemplate("Goblin")]));
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var elite = new MonsterTemplate("Goblin", new MonsterArchetype("fighter-id", "Fighter"), new LifeConfig(500, 0), default,
            new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
            {
                [EquipmentSlot.MainHand] = [TestObjectMother.CreateWeapon("Club", 1)]
            }), rank: new MonsterRankProfile(MonsterRank.Elite, MonsterRankAbilities.Area));

        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            new SequenceRandomSource(1), monsterOf: id => id == "Goblin" ? elite : null);

        var monster = restored.ActiveCombats["party-1"].Monsters[0].Creature;
        Assert.Equal(elite.Rank, monster.Rank);
        Assert.Equal(1500, monster.MaxLife);
    }

    [Fact]
    public void The_extra_weapons_of_a_monster_and_their_cooldowns_survive_a_save()
    {
        var hero = TestObjectMother.CreateCreature("Ayla");
        var party = new GameParty("party-1", new TilePosition(0, 0));
        party.AddMember(hero);
        Creature MonsterWithClaws(CreatureTemplate reference, int level)
        {
            var monster = TestObjectMother.CreateMonster(reference, level);
            monster.Equipment.AddExtraMainHand(TestObjectMother.CreateWeapon("Claw", 4));
            return monster;
        }

        var application = new GameApplication(TestObjectMother.CreateWorld(random: new SequenceRandomSource(1)), new[] { party },
            TestObjectMother.CreateGameConfig(), MonsterWithClaws, new SequenceRandomSource(1));
        application.StartCombat("party-1", new EncounterTemplate("ogre", "Ogre", [new CreatureTemplate("Ogre")]));
        var save = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch)))!;

        var restored = SaveRestorer.Restore(save, application.World, application.Config, MonsterWithClaws, new SequenceRandomSource(1))
            .ActiveCombats["party-1"].Monsters[0];

        Assert.Equal("Claw", Assert.Single(restored.Creature.Equipment.ExtraMainHands).Name);
        Assert.Equal(application.ActiveCombats["party-1"].Monsters[0].ExtraCooldowns.Single().TotalCooldown,
            Assert.Single(restored.ExtraCooldowns).TotalCooldown);
    }

    [Fact]
    public void A_hero_saves_only_its_own_attribute_points_and_reads_the_race_bonus_from_the_current_race()
    {
        var progression = new ProgressionConfig(5, 5, 5, 5);
        var dwarf = new Race("dwarf-id", "Dwarf", new Dictionary<AttributeType, float> { [AttributeType.Strength] = 3 }, isHeroRace: true);
        var hero = TestObjectMother.CreateCreature("Ayla", race: dwarf);
        var party = new GameParty("party-1", new TilePosition(0, 0));
        party.AddMember(hero);
        var application = new GameApplication(TestObjectMother.CreateWorld(random: new SequenceRandomSource(1)), new[] { party },
            TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster, new SequenceRandomSource(1));
        var strength = hero.Attributes[AttributeType.Strength].BasePoints;

        var saved = application.CreateSaveData(DateTimeOffset.UnixEpoch).Parties.Single().Members.Single();
        var stronger = new Race("dwarf-id", "Dwarf", new Dictionary<AttributeType, float> { [AttributeType.Strength] = 6 }, isHeroRace: true);
        var restored = SaveRestorer.Restore(JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch)))!,
            application.World, application.Config, TestObjectMother.CreateMonster, new SequenceRandomSource(1), races: [stronger]).Parties.Get("party-1").Members[0];

        Assert.Equal(strength + 3, hero.Attributes[AttributeType.Strength].Points);
        Assert.Equal(strength, saved.Attributes["Strength"].Points);
        Assert.Equal(strength + 6, restored.Attributes[AttributeType.Strength].Points);
    }

    [Fact]
    public void A_saved_weapon_reads_its_template_and_its_material_weight_from_the_current_content()
    {
        var (application, hero) = CreateApplication();
        var template = new WeaponTemplate("Dagger", WeaponSize.Light, WeaponDamageCategory.Cutting, Id: "dagger");
        var iron = new MaterialItem("Iron", 1, 1, "iron");
        hero.Equipment.MainHand = (WeaponInstance)new EquipmentFactory().Create(template, 3, iron);
        var json = JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch));
        var save = JsonSerializer.Deserialize<SaveData>(json)!;
        var renamed = template with { Name = "Knife", Size = WeaponSize.Medium };
        var heavierIron = iron with { Weight = 5 };

        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            new SequenceRandomSource(1), currentWeapons: [renamed], currentMaterials: [heavierIron])
            .Parties.Get("party-1").Members[0].Equipment.MainHand!;

        Assert.Equal("Knife", restored.Name);
        Assert.Equal(WeaponSize.Medium, restored.Size);
        Assert.Equal(3, restored.Level);
        Assert.Equal("Iron", restored.Material);
        Assert.Equal(EquipmentMaterialRule.Weight(EquipmentMaterialRule.MaterialQuantity(renamed)!.Value, heavierIron), restored.Weight);
    }

    [Fact]
    public void Saved_materials_and_crafted_pieces_read_their_name_and_weight_from_the_current_content()
    {
        var (application, hero) = CreateApplication();
        var ore = new MaterialItem("Iron", 1, 3, "iron", MaterialKind.Ore);
        var dagger = CraftingRecipe.Weapon("dagger", "Dagger", MaterialKind.Ingot, WeaponSize.Light);
        var ingot = new CraftingOrder(CraftingRecipe.Ingot(application.Config.Smelting), ore).CreateItem();
        hero.Inventory.AddItem(ingot with { Name = "Old iron", Weight = 99 });
        hero.Inventory.AddItem(new Item("Old dagger", 1, 99, 1, $"dagger:{ingot.Id}", Material: "Iron"));

        var restored = SaveRestorer.Restore(application.CreateSaveData(DateTimeOffset.UnixEpoch), application.World, application.Config,
            TestObjectMother.CreateMonster, currentMaterials: [ore], recipes: [dagger with { EquipmentName = "Knife" }]).Parties.Get("party-1").Members[0];

        Assert.Equal(("Iron", ingot.Weight), Described(restored, ingot.Id));
        Assert.Equal(("Knife", ingot.Weight / 2), Described(restored, $"dagger:{ingot.Id}"));

        static (string, float) Described(Creature hero, string id) => (hero.Inventory.GetItem(id, 1)!.Name, hero.Inventory.GetItem(id, 1)!.Weight);
    }
}
