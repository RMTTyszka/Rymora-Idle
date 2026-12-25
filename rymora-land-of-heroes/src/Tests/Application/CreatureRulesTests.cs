using System.Text.Json;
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

    private static (GameApplication Application, GameParty Party) CreateApplication(bool isSafe = false)
    {
        var tile = new WorldTile(Camp, new TerrainData(TerrainType.Plain, true, 100, 1, 0, false, false, false), null,
            new ZoneData("zone", "Zone", 1, 0))
        {
            Place = new PlaceDefinition("place", "Place", Camp, IsSafe: isSafe)
        };
        var party = new GameParty("party", Camp);
        var hero = TestObjectMother.CreateCreature("Hero");
        hero.SetCompanion(new TamedAnimal(TestObjectMother.CreateCreature(Wolf, new LifeConfig(100, 0), templateId: Wolf), TerrainType.Plain));
        party.AddMember(hero);
        var application = new GameApplication(new WorldState([tile], new SequenceRandomSource(1)), [party], TestObjectMother.CreateGameConfig(),
            TestObjectMother.CreateLeveledMonster, effects: new EffectCatalog([Burn]));
        return (application, party);
    }

    private static GameApplication Restore(GameApplication application, Func<string, MonsterTemplate?>? monsterOf) =>
        SaveRestorer.Restore(
            JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch)))!,
            application.World, application.Config, TestObjectMother.CreateLeveledMonster, effects: new EffectCatalog([Burn]),
            monsterOf: monsterOf);
}
