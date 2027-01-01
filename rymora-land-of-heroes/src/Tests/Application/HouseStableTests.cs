using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using static RymoraLandOfHeroes.Core.Tests.Application.HouseTests;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

/// <summary>The stable of the house (Ramiro, 2027-01-01): kept animals make materials, collecting them is a gathering action, and animals are trained there.</summary>
public sealed class HouseStableTests
{
    private const string Sheep = "sheep";
    private const string Bull = "bull";

    private static readonly MaterialItem Wool = new("Wool", 0, 0.5f, "wool", MaterialKind.Wool);
    private static readonly MaterialItem Leather = new("Leather", 4, 1, "raw-leather", MaterialKind.RawLeather);

    [Fact]
    public void An_animal_is_trained_only_at_the_house_when_it_has_a_stable()
    {
        var (app, party) = Stable(house: Cottage);
        Assert.False(app.CanTrainAt(Field));

        var (stable, _) = Stable();
        Assert.True(stable.CanTrainAt(Field));
        Assert.False(stable.CanTrainAt(new TilePosition(1, 0)));
    }

    [Fact]
    public void A_kept_animal_makes_its_materials_with_play_time_at_the_rate_of_the_config()
    {
        var (app, party) = Stable();
        Keep(app, party, Sheep);
        Assert.Equal(0, Ready(app));

        app.Update(app.Config.Houses.StableUnitsPerHour > 0 ? 3_600f / app.Config.Houses.StableUnitsPerHour * 3 : 0);

        Assert.Equal(3, Ready(app));
    }

    [Fact]
    public void The_materials_wait_in_the_stable_only_up_to_the_stock_of_the_config()
    {
        var (app, party) = Stable();
        Keep(app, party, Sheep);

        app.Update(3_600 * 100);

        Assert.Equal(app.Config.Houses.StableStock, Ready(app));
    }

    [Fact]
    public void Collecting_takes_the_ready_materials_into_the_backpack_with_the_level_of_the_animal()
    {
        var (app, party) = Stable(skillTests: TestObjectMother.EffortlessSkillTests);
        var animal = Keep(app, party, Sheep, level: 3);
        app.Update(3_600f / app.Config.Houses.StableUnitsPerHour * 3);
        var hero = party.Leader!;

        Assert.True(app.StartGatheringActivity(party.Id, hero.Id, PartyActionType.TendStable, null));
        CollectAll(app);

        Assert.Equal(3, animal.Level);
        Assert.Equal(3, hero.Inventory.GetQuantity(Wool.Id, 3));
        Assert.Equal(0, Ready(app));
        Assert.True(party.ActionQueue.IsIdle);
        Assert.False(app.StartGatheringActivity(party.Id, hero.Id, PartyActionType.TendStable, null));
    }

    [Fact]
    public void A_kept_mount_makes_no_materials_even_when_its_creature_lists_some()
    {
        var (app, party) = Stable();
        var hero = party.Leader!;
        hero.SetMount(TestObjectMother.CreateLeveledMonster(new CreatureTemplate(Sheep, null, Sheep), 1));
        Assert.True(app.KeepMount(party.Id, hero.Id));

        app.Update(3_600);

        Assert.Equal(0, Ready(app));
        Assert.Empty(app.House!.StableClocks);
    }

    [Fact]
    public void A_material_with_a_level_in_the_catalog_keeps_it()
    {
        var (app, party) = Stable(skillTests: TestObjectMother.EffortlessSkillTests);
        Keep(app, party, Bull);
        app.Update(3_600f / app.Config.Houses.StableUnitsPerHour);
        var hero = party.Leader!;

        app.StartGatheringActivity(party.Id, hero.Id, PartyActionType.TendStable, null);
        CollectAll(app);

        Assert.Equal(1, hero.Inventory.GetQuantity(Leather.Id, Leather.Level));
    }

    [Fact]
    public void A_failed_test_takes_nothing_from_the_stable()
    {
        var (app, party) = Stable(roll: 1);
        Keep(app, party, Sheep);
        app.Update(3_600f / app.Config.Houses.StableUnitsPerHour * 2);

        app.StartGatheringActivity(party.Id, party.Leader!.Id, PartyActionType.TendStable, null);
        CollectAll(app);

        Assert.Equal(0, party.Leader!.Inventory.GetQuantity(Wool.Id, 1));
        Assert.Equal(2, Ready(app));
    }

    [Fact]
    public void An_animal_that_gives_several_materials_gives_one_of_them_each_time()
    {
        var picks = new Queue<int>([2, 1]);
        var (app, party) = Stable(skillTests: TestObjectMother.EffortlessSkillTests, random: new ScriptedRandom(picks));
        var animal = Keep(app, party, "flock");
        app.Update(3_600f / app.Config.Houses.StableUnitsPerHour * 2);

        app.StartGatheringActivity(party.Id, party.Leader!.Id, PartyActionType.TendStable, null);
        CollectAll(app);

        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(Leather.Id, Leather.Level));
        Assert.Equal(1, party.Leader.Inventory.GetQuantity(Wool.Id, animal.Level));
    }

    [Fact]
    public void An_animal_taken_out_stops_making_materials_and_starts_over_when_kept_again()
    {
        var (app, party) = Stable();
        var animal = Keep(app, party, Sheep);
        app.Update(3_600f / app.Config.Houses.StableUnitsPerHour * 4);
        Assert.Equal(4, Ready(app));

        Assert.True(app.TakeAnimal(party.Id, party.Leader!.Id, app.House!.KeptAnimals.Single()));
        Assert.Empty(app.GetStable());
        Assert.True(app.KeepAnimal(party.Id, party.Leader.Id));

        Assert.Equal(0, Ready(app));
        Assert.Equal(animal.Id, app.House.KeptAnimals.Single().Creature.Id);
    }

    [Fact]
    public void A_house_without_a_stable_makes_nothing_from_its_kept_animals()
    {
        var (app, party) = Stable(house: Cottage);
        Keep(app, party, Sheep);
        app.Update(3_600);

        Assert.Empty(app.GetStable());
        Assert.False(app.StartGatheringActivity(party.Id, party.Leader!.Id, PartyActionType.TendStable, null));
    }

    [Fact]
    public void The_time_each_kept_animal_makes_materials_from_is_saved()
    {
        var (app, party) = Stable();
        var animal = Keep(app, party, Sheep);
        app.Update(500);

        var save = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(app.CreateSaveData(DateTimeOffset.UnixEpoch)))!;
        var restored = SaveRestorer.Restore(save, CreateWorld(), app.Config, TestObjectMother.CreateMonster, houseTypes: app.HouseTypes);

        Assert.Equal(app.House!.StableClocks[animal.Id], restored.House!.StableClocks[animal.Id]);
    }

    private static int Ready(GameApplication app) => app.GetStable().Sum(entry => entry.Ready);

    private static void CollectAll(GameApplication app)
    {
        for (var cycles = 0; cycles < 6; cycles++)
        {
            app.Update(app.Config.Collection.GetGatheringActionTime(PartyActionType.TendStable));
        }
    }

    /// <summary>Puts a creature of the template with the leader as their animal and leaves it at the house.</summary>
    private static Creature Keep(GameApplication app, GameParty party, string template, int level = 1)
    {
        var animal = TestObjectMother.CreateLeveledMonster(new CreatureTemplate(template, null, template), level);
        party.Leader!.SetCompanion(new TamedAnimal(animal, TerrainType.Plain));
        Assert.True(app.KeepAnimal(party.Id, party.Leader.Id));
        return animal;
    }

    /// <summary>A game whose finished house is the manor, which has a stable, or the cottage, which has none.</summary>
    private static (GameApplication App, GameParty Party) Stable(string house = Manor, int roll = 100, SkillTestConfig? skillTests = null, IRandomSource? random = null)
    {
        var (app, party) = CreateApplication(roll, monsterOf: MonsterOf, skillTests: skillTests, random: random);
        app.World.RestoreHouse(new PlayerHouse(Field, null, house));
        return (app, party);
    }

    /// <summary>Every roll is its highest, so every skill test passes; the picks between the two materials of an animal come from <paramref name="picks"/>.</summary>
    private sealed class ScriptedRandom(Queue<int> picks) : IRandomSource
    {
        public int NextInclusive(int min, int max) => max == 2 ? picks.Dequeue() : max;
    }

    private static MonsterTemplate? MonsterOf(string id) => id switch
    {
        Sheep => Template(Sheep, [Wool]),
        Bull => Template(Bull, [Leather]),
        "flock" => Template("flock", [Wool, Leather]),
        _ => null
    };

    private static MonsterTemplate Template(string name, IReadOnlyList<MaterialItem> materials) =>
        new(name, new MonsterArchetype("beast", "Beast"), new LifeConfig(10, 0), default,
            new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
            {
                [EquipmentSlot.MainHand] = [TestObjectMother.CreateWeapon("Bite", 1)]
            }), tamable: true, stableMaterials: materials);
}
