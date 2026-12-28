using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Loot;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class MountTests
{
    private const string Horse = "horse";
    private const string Wolf = "wolf";
    private const float BodyWeight = 75;
    private static readonly TilePosition Grove = new(0, 0);
    private static readonly MaterialItem Leather = new("Leather I", 1, 1, "leather", MaterialKind.RawLeather);

    [Fact]
    public void Taming_a_creature_flagged_as_a_mount_gives_the_hero_a_mount_and_no_fighting_animal()
    {
        var (app, party) = CreateApplication(terrainTamables: [Horse]);

        Assert.True(app.StartTamingActivity(party.Id, party.Leader!.Id));
        app.Update(30);

        Assert.Equal(Horse, party.Leader!.Mount?.TemplateId);
        Assert.Null(party.Leader!.Companion);
        Assert.Empty(party.Fighters.Skip(1));
        Assert.True(party.ActionQueue.IsIdle);
    }

    [Fact]
    public void A_second_mount_of_the_hero_runs_away_and_the_hero_goes_on_taming()
    {
        var (app, party) = CreateApplication(terrainTamables: [Horse]);
        var first = SetMount(party.Leader!);

        Assert.True(app.CanTame(party.Id, party.Leader!.Id));
        Assert.True(app.StartTamingActivity(party.Id, party.Leader!.Id));
        app.Update(30);

        Assert.Same(first, party.Leader!.Mount);
        Assert.Equal(PartyActionType.Tame, party.ActionQueue.Current?.Request.ActionType);
        Assert.Contains(app.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.AnimalRanAway);
    }

    [Fact]
    public void Owning_an_animal_does_not_stop_taming_and_a_second_fighting_animal_runs_away()
    {
        var (app, party) = CreateApplication(terrainTamables: [Wolf]);
        var animal = party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 1);

        Assert.True(app.StartTamingActivity(party.Id, party.Leader!.Id));
        app.Update(30);

        Assert.Same(animal, party.Leader!.Companion);
        Assert.Equal(PartyActionType.Tame, party.ActionQueue.Current?.Request.ActionType);
    }

    [Fact]
    public void A_hero_with_a_fighting_animal_can_still_tame_a_mount()
    {
        var (app, party) = CreateApplication(terrainTamables: [Horse]);
        party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 1);

        Assert.True(app.StartTamingActivity(party.Id, party.Leader!.Id));
        app.Update(30);

        Assert.NotNull(party.Leader!.Companion);
        Assert.Equal(Horse, party.Leader!.Mount?.TemplateId);
    }

    [Fact]
    public void A_region_list_lets_heroes_tame_where_the_terrain_has_no_animals()
    {
        var (app, party) = CreateApplication(terrainTamables: [], regionTamables: [Horse]);

        Assert.True(app.IsTamingAvailableAt(Grove));
        Assert.True(app.StartTamingActivity(party.Id, party.Leader!.Id));
        app.Update(30);

        Assert.Equal(Horse, party.Leader!.Mount?.TemplateId);
    }

    [Fact]
    public void With_a_region_list_and_a_terrain_list_the_terrain_list_is_drawn_the_secondary_share_of_the_time()
    {
        var world = CreateWorld(terrainTamables: [Wolf], regionTamables: [Horse], new FixedRandomSource(10));

        Assert.Equal(Wolf, world.SelectTamableCreature(Grove, secondaryPoolChance: 10));
        Assert.Equal(Horse, world.SelectTamableCreature(Grove, secondaryPoolChance: 9));
    }

    [Fact]
    public void A_mounted_party_travels_at_the_speed_its_mounts_give()
    {
        var (app, party) = CreateApplication(mountSpeedPercent: 50);
        SetMount(party.Leader!);

        Assert.Equal(1.5f, app.GetTravelPace(party.Id, mounted: true), 3);
        Assert.Equal(1f, app.GetTravelPace(party.Id, mounted: false), 3);
    }

    [Fact]
    public void A_hero_without_a_mount_walks_and_sets_the_pace_of_a_mounted_party()
    {
        var (app, party) = CreateApplication(mountSpeedPercent: 50);
        party.AddMember(TestObjectMother.CreateCreature("Walker"));
        SetMount(party.Leader!);

        Assert.Equal(1f, app.GetTravelPace(party.Id, mounted: true), 3);
    }

    [Fact]
    public void A_rider_puts_a_body_weight_and_all_they_carry_on_the_mount()
    {
        var (app, party) = CreateApplication(mountSpeedPercent: 50);
        var hero = party.Leader!;
        var mount = SetMount(hero, strong: false);
        hero.Inventory.AddItem(new Item("Ore", 1, app.GetCarryingCapacity(mount) - BodyWeight - hero.CarriedWeight + 1, 1, "ore"), 0);
        Assert.Equal(1f, app.GetTravelPace(party.Id, mounted: false), 3);

        Assert.True(app.SetMountedMode(party.Id, true));
        Assert.True(app.IsOverloaded(party.Id));
        Assert.False(app.StartTravelActivity(party.Id, new TilePosition(1, 0), mounted: true));
        Assert.True(app.StartTravelActivity(party.Id, new TilePosition(1, 0), mounted: false));
    }

    [Fact]
    public void A_rider_is_no_longer_slowed_by_their_own_load_when_the_mount_carries_it_easily()
    {
        var (app, party) = CreateApplication(mountSpeedPercent: 50);
        var hero = party.Leader!;
        SetMount(hero);
        hero.Inventory.AddItem(new Item("Ore", 1, 0.9f * app.GetCarryingCapacity(hero) - hero.CarriedWeight, 1, "ore"), 0);

        Assert.Equal(0.5f, app.GetTravelPace(party.Id, mounted: false), 3);
        Assert.Equal(1.5f, app.GetTravelPace(party.Id, mounted: true), 3);
    }

    [Fact]
    public void A_mount_used_for_cargo_gives_no_speed_but_its_load_slows_the_party()
    {
        var (app, party) = CreateApplication(mountSpeedPercent: 50);
        var mount = SetMount(party.Leader!);
        mount.Inventory.AddItem(new Item("Ore", 1, 0.9f * app.GetCarryingCapacity(mount), 1, "ore"), 0);

        Assert.Equal(0.5f, app.GetTravelPace(party.Id, mounted: false), 3);
    }

    [Fact]
    public void Gathering_fills_the_mount_first_when_the_hero_asks_for_it_and_the_hero_otherwise()
    {
        var (app, party) = CreateApplication();
        var hero = party.Leader!;
        var mount = SetMount(hero);

        Assert.True(app.StartGatheringActivity(party.Id, hero.Id, PartyActionType.Hunt, null));
        app.Update(60);
        Assert.Null(mount.Inventory.GetItem(Leather.Name, 1));
        Assert.NotNull(hero.Inventory.GetItem(Leather.Name, 1));

        app.StopActivity(party.Id);
        app.SetMountInventoryFirst(hero, true);
        Assert.True(app.StartGatheringActivity(party.Id, hero.Id, PartyActionType.Hunt, null));
        app.Update(60);
        Assert.NotNull(mount.Inventory.GetItem(Leather.Name, 1));
    }

    [Fact]
    public void Loot_goes_to_a_holder_list_in_order_and_each_share_names_the_hero()
    {
        var hero = TestObjectMother.CreateCreature("Hero");
        var mount = TestObjectMother.CreateCreature("Horse");
        var distributor = new LootDistributor(new CarryingConfig(100, 0, 0.8f, 0.5f));

        var result = distributor.Give([hero], _ => [mount, hero], new Item("Bone", 1, 1, 3, "bone"), 0);

        Assert.Equal(3, mount.Inventory.GetItem("Bone", 1)!.Quantity);
        Assert.Null(hero.Inventory.GetItem("Bone", 1));
        Assert.Same(hero, Assert.Single(result.Shares).Hero);
    }

    [Fact]
    public void Items_pass_between_a_hero_and_their_mount()
    {
        var (app, party) = CreateApplication();
        var mount = SetMount(party.Leader!);
        mount.Inventory.AddItem(new Item("Ore", 1, 1, 2, "ore"), 0);

        Assert.True(app.TransferItem(mount, party.Leader!, "ore", 1, 1));
        Assert.Equal(1, party.Leader!.Inventory.GetItem("ore", 1)!.Quantity);
        Assert.Contains(mount, party.ItemCarriers);
    }

    [Fact]
    public void When_the_party_dies_its_mounts_die_with_everything_they_carry()
    {
        var (app, party) = CreateApplication();
        var mount = SetMount(party.Leader!);
        mount.Inventory.AddItem(new Item("Ore", 1, 1, 2, "ore"), 0);

        party.Leader!.TakeDamage(party.Leader!.MaxLife);
        app.Update(1);

        Assert.Null(party.Leader!.Mount);
        Assert.Contains(app.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.AnimalDied && entry.Subject == mount.Name);
    }

    [Fact]
    public void A_mount_goes_to_another_hero_who_has_none_and_is_released_for_good()
    {
        var (app, party) = CreateApplication();
        var second = TestObjectMother.CreateCreature("Second");
        party.AddMember(second);
        var mount = SetMount(party.Leader!);

        Assert.True(app.GiveMount(party.Id, party.Leader!, party.Id, second));
        Assert.Same(mount, second.Mount);
        SetMount(party.Leader!);
        Assert.Equal(HeroMoveRefusal.Invalid, app.CheckMountMove(party.Id, party.Leader!, party.Id, second).Refusal);

        Assert.True(app.ReleaseMount(party.Id, second.Id));
        Assert.Null(second.Mount);
    }

    [Fact]
    public void The_mount_its_backpack_and_the_choices_survive_a_save()
    {
        var (app, party) = CreateApplication();
        var mount = SetMount(party.Leader!);
        mount.Inventory.AddItem(new Item("Ore", 1, 1, 2, "ore"), 0);
        app.SetMountInventoryFirst(party.Leader!, true);
        app.SetMountedMode(party.Id, true);

        var save = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(app.CreateSaveData(DateTimeOffset.UnixEpoch)))!;
        var restored = SaveRestorer.Restore(save, CreateWorld([], [], new FixedRandomSource(100)), CreateConfig(),
            TestObjectMother.CreateLeveledMonster, monsterOf: MonsterOf(50));

        var hero = restored.Parties.Get(party.Id).Leader!;
        Assert.Equal((mount.Id, Horse, 2), (hero.Mount?.Id, hero.Mount?.TemplateId, hero.Mount?.Inventory.GetItem("ore", 1)?.Quantity));
        Assert.True(hero.PrioritizesMountInventory);
        Assert.True(restored.Parties.Get(party.Id).MountedMode);
        Assert.Equal(50, restored.MountTraitsOf(hero.Mount!)!.SpeedPercent);
    }

    /// <summary>Gives the hero a mount; a strong one carries ten times what the hero does.</summary>
    private static Creature SetMount(Creature hero, bool strong = true)
    {
        var mount = TestObjectMother.CreateLeveledMonster(new CreatureTemplate(Horse, null, Horse), 1);
        if (strong)
        {
            mount.Attributes[AttributeType.Strength].AddPoints(500);
        }

        hero.SetMount(mount);
        return mount;
    }

    private static GameConfig CreateConfig() => TestObjectMother.CreateGameConfig() with
    {
        Animals = new AnimalConfig(30, 10, 20, 500),
        Carrying = new CarryingConfig(100, 10, 0.8f, 0.5f, BodyWeight)
    };

    private static Func<string, MonsterTemplate?> MonsterOf(float mountSpeedPercent) => id => id switch
    {
        Horse => CreateTemplate(Horse, new MountTraits(mountSpeedPercent)),
        Wolf => CreateTemplate(Wolf, null),
        _ => null
    };

    private static MonsterTemplate CreateTemplate(string name, MountTraits? mount) =>
        new(name, new MonsterArchetype("beast", "Beast"), new LifeConfig(10, 0), default,
            new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
            {
                [EquipmentSlot.MainHand] = [TestObjectMother.CreateWeapon("Bite", 1)]
            }), tamable: true, mount: mount);

    private static WorldState CreateWorld(IReadOnlyList<string> terrainTamables, IReadOnlyList<string> regionTamables, IRandomSource random)
    {
        var hunting = new Dictionary<PartyActionType, HazardMaterials>
        {
            [PartyActionType.Hunt] = HazardMaterials.Everywhere([Leather], GatheringChances.Default)
        };
        var source = TestObjectMother.CreateWorld(new SequenceRandomSource(), huntingPositions: [Grove], hazardMaterials: hunting);
        return new WorldState(source.Tiles.Select(tile => tile.Position == Grove
            ? tile with
            {
                Terrain = tile.Terrain with { TamableCreatureIds = terrainTamables },
                Region = tile.Region! with { Tamables = new TamableAnimals(regionTamables, null) }
            }
            : tile), random, hazardMaterials: hunting);
    }

    private static (GameApplication App, GameParty Party) CreateApplication(
        IReadOnlyList<string>? terrainTamables = null, IReadOnlyList<string>? regionTamables = null, float mountSpeedPercent = 50)
    {
        var party = new GameParty("riders", Grove);
        party.AddMember(TestObjectMother.CreateCreature("Rider"));
        var world = CreateWorld(terrainTamables ?? [Wolf], regionTamables ?? [], new FixedRandomSource(100));
        var app = new GameApplication(world, [party], CreateConfig(), TestObjectMother.CreateLeveledMonster, new FixedRandomSource(100),
            monsterOf: MonsterOf(mountSpeedPercent));
        return (app, party);
    }
}
