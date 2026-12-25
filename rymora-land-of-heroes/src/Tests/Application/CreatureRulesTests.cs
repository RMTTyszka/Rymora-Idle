using System.Text.Json;
using System.Text.Json.Nodes;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

/// <summary>
/// Heroes, monsters and tamed animals are all creatures and follow the same rules (Ramiro, 2026-12-24): whatever acts on a
/// creature acts on each of them through the same code.
/// </summary>
public sealed class CreatureRulesTests
{
    private const string Wolf = "wolf";
    private static readonly TilePosition Camp = new(0, 0);
    private static readonly EffectDefinition Burn = new("burn", "Burn", 10,
        [new DamageOverTimePart(OverTimeMode.Fixed, 5, 2, DamageType.Fire)]);
    private static readonly EffectDefinition BulwarkEffect = new("bulwark-effect", "Bulwark", EffectDefinition.UnusedMinimumDuration,
        [new PropertyModifierPart(PropertyType.Protection, 10)]);
    private static readonly PowerDefinition Bulwark = new("bulwark", "Bulwark Stance", CombatPower.Passive, 0, 0, 0, [])
    {
        PassiveCategory = PassiveCategory.BattleStance, Effects = [new(BulwarkEffect.Id)]
    };
    private static readonly PowerCatalog Powers = new([Bulwark]);

    [Fact]
    public void Rest_heals_the_animal_at_the_pace_it_heals_the_heroes()
    {
        var (application, party) = CreateApplication(isSafe: true);
        var hero = party.Leader!;
        var animal = hero.Companion!.Creature;
        hero.TakeDamage(30);
        animal.TakeDamage(30);
        var (heroLife, animalLife) = (hero.Life, animal.Life);

        Assert.True(application.StartRestingActivity(party.Id));
        application.Update(10);

        Assert.Equal(hero.Life - heroLife, animal.Life - animalLife, 3);
        Assert.True(animal.Life > animalLife);
    }

    [Fact]
    public void Damage_over_time_hurts_the_animal_outside_combat_as_it_hurts_a_hero()
    {
        var (application, party) = CreateApplication();
        var animal = party.Leader!.Companion!.Creature;
        var life = animal.Life;
        animal.LastingEffects.Add(Burn, 60);

        application.Update(4);

        Assert.Equal(life - 10, animal.Life, 3);
    }

    [Fact]
    public void An_animal_killed_by_damage_over_time_is_gone_for_good()
    {
        var (application, party) = CreateApplication();
        var hero = party.Leader!;
        var animal = hero.Companion!.Creature;
        animal.TakeDamage(animal.Life - 1);
        animal.LastingEffects.Add(Burn, 60);

        application.Update(2);

        Assert.Null(hero.Companion);
        Assert.Contains(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.AnimalDied);
        Assert.DoesNotContain(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.HeroKilledByEffect);
    }

    [Fact]
    public void The_effects_an_animal_carries_beyond_combat_survive_a_save()
    {
        var (application, party) = CreateApplication();
        party.Leader!.Companion!.Creature.LastingEffects.Add(Burn, 60);
        application.Update(3);

        var restored = Restore(application, monsterOf: null);

        var animal = restored.Parties.Get(party.Id).Leader!.Companion!.Creature;
        Assert.Equal(new LastingEffect(Burn, 57, 3), animal.LastingEffects.All.Single());
    }

    [Fact]
    public void A_saved_animal_reads_its_kind_from_the_current_template_like_a_monster_of_a_saved_combat()
    {
        var (application, party) = CreateApplication();
        var elite = new MonsterTemplate(Wolf, new MonsterArchetype("beast-id", "Beast"), new LifeConfig(500, 0), default,
            new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
            {
                [EquipmentSlot.MainHand] = [TestObjectMother.CreateWeapon("Bite", 1)]
            }), rank: new MonsterRankProfile(MonsterRank.Elite, MonsterRankAbilities.Area));

        var restored = Restore(application, monsterOf: id => id == Wolf ? elite : null);

        var animal = restored.Parties.Get(party.Id).Leader!.Companion!.Creature;
        Assert.Equal(elite.Rank, animal.Rank);
        Assert.Equal(1500, animal.MaxLife);
    }

    [Fact]
    public void A_monster_weighed_down_by_what_it_carries_fights_slower_like_a_hero()
    {
        var config = TestObjectMother.CreateGameConfig();
        var monster = TestObjectMother.CreateCreature("Ogre");
        monster.Inventory.AddItem(new Item("Boulder", 1, 1000, 1));

        var combat = new CombatInstance([TestObjectMother.CreateCreature("Hero")], [monster], config.Combat, carrying: config.Carrying);

        Assert.Equal(config.Carrying.SlowSpeedMultiplier, combat.Monsters[0].ActionSpeed);
        Assert.Equal(1, combat.Heroes[0].ActionSpeed);
    }

    [Fact]
    public void A_party_travels_at_the_pace_of_its_most_burdened_fighter_animals_included()
    {
        var (application, party) = CreateApplication();
        party.Leader!.Companion!.Creature.Inventory.AddItem(new Item("Boulder", 1, 1000, 1));

        Assert.True(application.IsOverloaded(party.Id));
    }

    [Fact]
    public void The_player_turns_a_passive_power_of_the_animal_off_and_it_stays_off_after_a_save()
    {
        var (application, party) = CreateApplication();
        var animal = party.Leader!.Companion!.Creature;
        animal.Knowledge.LearnPower(Bulwark.Id, Powers);
        Assert.True(animal.Knowledge.IsPassiveActive(Bulwark.Id));

        Assert.True(application.DeactivatePassivePower(animal, Bulwark.Id));
        var restored = Restore(application, monsterOf: null);

        var restoredAnimal = restored.Parties.Get(party.Id).Leader!.Companion!.Creature;
        Assert.True(restoredAnimal.Knowledge.KnowsPower(Bulwark.Id));
        Assert.False(restoredAnimal.Knowledge.IsPassiveActive(Bulwark.Id));
        Assert.True(restored.ActivatePassivePower(restoredAnimal, Bulwark.Id));
    }

    [Fact]
    public void No_creature_attribute_reads_below_one_whatever_its_race_takes_away()
    {
        var frail = new Race("frail-id", "Frail", new Dictionary<AttributeType, float> { [AttributeType.Strength] = -Race.MaxAttributePenalty });
        var creature = TestObjectMother.CreateCreature("Weakling", race: frail);
        creature.Attributes[AttributeType.Strength].AddPoints(-2);

        Assert.Equal(AttributeLimits.MinimumPoints, creature.Attributes[AttributeType.Strength].Points);
    }

    [Fact]
    public void A_monster_reads_its_race_at_every_query_like_a_hero()
    {
        var race = new Race("ogre-id", "Ogre", new Dictionary<AttributeType, float> { [AttributeType.Strength] = 3 });
        var monster = TestObjectMother.CreateCreature("Ogre", race: race);

        Assert.Equal(5, monster.Attributes[AttributeType.Strength].BasePoints);
        Assert.Equal(8, monster.Attributes[AttributeType.Strength].Points);
    }

    [Fact]
    public void An_animal_saved_with_its_race_and_kind_inside_its_points_does_not_count_them_twice()
    {
        var race = new Race("wolf-race", "Wolf", new Dictionary<AttributeType, float> { [AttributeType.Strength] = 3 });
        var (application, party) = CreateApplication(race);
        var save = JsonSerializer.SerializeToNode(application.CreateSaveData(DateTimeOffset.UnixEpoch))!;
        var animal = save["Parties"]![0]!["Members"]![0]!["Companion"]!["Creature"]!.AsObject();
        animal.Remove("PointsExcludeBonuses");
        animal["Attributes"]!["Strength"]!["Points"] = 5 + 3 + 2;
        animal["Skills"]!["Wrestling"]!["Points"] = 5 + 4;

        var restored = SaveRestorer.Restore(save.Deserialize<SaveData>()!, application.World, application.Config,
            TestObjectMother.CreateLeveledMonster, effects: new EffectCatalog([Burn]), races: [race], monsterOf: id => id == Wolf ? WolfRecord(race) : null);

        var restoredAnimal = restored.Parties.Get(party.Id).Leader!.Companion!.Creature;
        Assert.Equal(10, restoredAnimal.Attributes[AttributeType.Strength].Points);
        Assert.Equal(5, restoredAnimal.Attributes[AttributeType.Strength].BasePoints);
        Assert.Equal(9, restoredAnimal.Skills[SkillType.Wrestling].Points);
    }

    [Fact]
    public void Points_an_animal_gains_stay_through_a_save_and_its_kind_is_read_from_the_current_record()
    {
        var (application, party) = CreateApplication();
        var animal = party.Leader!.Companion!.Creature;
        animal.Skills[SkillType.Wrestling].AddPoints(7);
        animal.Attributes[AttributeType.Strength].AddPoints(2);

        var restored = Restore(application, monsterOf: id => id == Wolf ? WolfRecord(race: null) : null);

        var restoredAnimal = restored.Parties.Get(party.Id).Leader!.Companion!.Creature;
        Assert.Equal((5 + 7, 5 + 7 + 4), (restoredAnimal.Skills[SkillType.Wrestling].BasePoints, restoredAnimal.Skills[SkillType.Wrestling].Points));
        Assert.Equal((5 + 2, 5 + 2 + 2), (restoredAnimal.Attributes[AttributeType.Strength].BasePoints, restoredAnimal.Attributes[AttributeType.Strength].Points));
    }

    /// <summary>The wolf's record: 2 Strength and 4 Wrestling of its own kind.</summary>
    private static MonsterTemplate WolfRecord(Race? race) =>
        new(Wolf, new MonsterArchetype("beast-id", "Beast"), new LifeConfig(100, 0), default,
            new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
            {
                [EquipmentSlot.MainHand] = [TestObjectMother.CreateWeapon("Bite", 1)]
            }), race: race,
            attributeBonuses: new Dictionary<AttributeType, float> { [AttributeType.Strength] = 2 },
            skillBonuses: new Dictionary<SkillType, float> { [SkillType.Wrestling] = 4 });

    private static (GameApplication Application, GameParty Party) CreateApplication(Race? animalRace) =>
        CreateApplication(isSafe: false, animalRace);

    private static (GameApplication Application, GameParty Party) CreateApplication(bool isSafe = false, Race? animalRace = null)
    {
        var tile = new WorldTile(Camp, new TerrainData(TerrainType.Plain, true, 100, 1, 0, false, false, false), null,
            new ZoneData("zone", "Zone", 1, 0))
        {
            Place = new PlaceDefinition("place", "Place", Camp, IsSafe: isSafe)
        };
        var party = new GameParty("party", Camp);
        var hero = TestObjectMother.CreateCreature("Hero");
        hero.SetCompanion(new TamedAnimal(TestObjectMother.CreateCreature(Wolf, new LifeConfig(100, 0), race: animalRace, templateId: Wolf),
            TerrainType.Plain));
        party.AddMember(hero);
        var application = new GameApplication(new WorldState([tile], new SequenceRandomSource(1)), [party], TestObjectMother.CreateGameConfig(),
            TestObjectMother.CreateLeveledMonster, effects: new EffectCatalog([Burn, BulwarkEffect]), powers: Powers);
        return (application, party);
    }

    private static GameApplication Restore(GameApplication application, Func<string, MonsterTemplate?>? monsterOf) =>
        SaveRestorer.Restore(
            JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch)))!,
            application.World, application.Config, TestObjectMother.CreateLeveledMonster, effects: new EffectCatalog([Burn, BulwarkEffect]),
            monsterOf: monsterOf, powers: Powers);
}
