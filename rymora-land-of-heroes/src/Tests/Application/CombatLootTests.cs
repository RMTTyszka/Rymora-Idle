using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Loot;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class CombatLootTests
{
    private const string MonsterId = "goblin-id";
    private const int NoProgressionRoll = 10_000;
    private static readonly TilePosition Place = new(0, 0);
    private static readonly ItemTemplate Fang = new("fang-id", "Wolf Fang", 1, 2, ItemUses.Ingredient | ItemUses.Sellable);

    [Fact]
    public void Winning_a_combat_hands_the_drops_to_the_leader()
    {
        var (application, party) = CreateApplication(drops: 3);

        WinCombat(application, party);

        Assert.Equal(3, party.Leader!.Inventory.GetQuantity("fang-id", 1));
        Assert.Equal(application.PlayTimeSeconds, Assert.Single(party.Leader.Inventory.GetBatches("fang-id", 1)).AcquiredAtSeconds);
        Assert.Empty(application.Ground.All);
        Assert.Contains(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.ItemLooted && entry.Quantity == 3);
    }

    [Fact]
    public void A_monster_without_drops_gives_no_loot()
    {
        var (application, party) = CreateApplication(drops: 0);

        WinCombat(application, party);

        Assert.Empty(party.Leader!.Inventory.Items);
    }

    [Fact]
    public void The_leader_takes_units_until_slowed_and_the_next_hero_takes_the_rest()
    {
        var (application, party) = CreateApplication(drops: RoomForOneHero + 2, heroes: 2);

        WinCombat(application, party);

        Assert.Equal(RoomForOneHero, party.Members[0].Inventory.GetQuantity("fang-id", 1));
        Assert.Equal(2, party.Members[1].Inventory.GetQuantity("fang-id", 1));
        Assert.Empty(application.Ground.All);
    }

    [Fact]
    public void Loot_nobody_can_carry_without_slowing_stays_on_the_ground_for_ten_minutes()
    {
        var (application, party) = CreateApplication(drops: RoomForOneHero + 4);

        WinCombat(application, party);

        Assert.Equal(RoomForOneHero, party.Leader!.Inventory.GetQuantity("fang-id", 1));
        var onGround = Assert.Single(application.Ground.At(Place, application.PlayTimeSeconds));
        Assert.Equal(4, onGround.Item.Quantity);
        Assert.True(application.HasGroundLoot(party.Id));

        application.Update((float)LootGround.LifetimeSeconds + 1);

        Assert.Empty(application.Ground.All);
        Assert.False(application.HasGroundLoot(party.Id));
    }

    [Fact]
    public void Collecting_takes_what_fits_and_leaves_the_rest_with_its_expiry()
    {
        var (application, party) = CreateApplication(drops: RoomForOneHero + 4);
        WinCombat(application, party);
        var expiry = Assert.Single(application.Ground.All).ExpiresAtSeconds;
        Assert.False(application.CollectGroundLoot(party.Id));

        party.Leader!.Inventory.RemoveItem("fang-id", 1, 3);
        Assert.True(application.CollectGroundLoot(party.Id));

        Assert.Equal(RoomForOneHero, party.Leader.Inventory.GetQuantity("fang-id", 1));
        var left = Assert.Single(application.Ground.All);
        Assert.Equal(1, left.Item.Quantity);
        Assert.Equal(expiry, left.ExpiresAtSeconds);
    }

    [Fact]
    public void Collecting_needs_loot_where_the_group_stands()
    {
        var (application, party) = CreateApplication(drops: RoomForOneHero + 4);
        WinCombat(application, party);
        party.Position = new TilePosition(1, 0);

        Assert.False(application.HasGroundLoot(party.Id));
        Assert.False(application.CollectGroundLoot(party.Id));
    }

    [Fact]
    public void Ground_loot_survives_a_save()
    {
        var (application, party) = CreateApplication(drops: RoomForOneHero + 4);
        WinCombat(application, party);

        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            currentItems: new ItemCatalog([Fang]));

        var loot = Assert.Single(restored.Ground.All);
        Assert.Equal(Place, loot.Position);
        Assert.Equal(4, loot.Item.Quantity);
        Assert.Equal("Wolf Fang", loot.Item.Name);
        Assert.Equal(Assert.Single(application.Ground.All).ExpiresAtSeconds, loot.ExpiresAtSeconds);
    }

    /// <summary>How many fangs a fresh hero takes before being slowed.</summary>
    private static int RoomForOneHero =>
        TestObjectMother.CreateGameConfig().Carrying.GetUnitsWithoutSlowing(TestObjectMother.CreateCreature("Hero"), Fang.Weight);

    private static (GameApplication Application, GameParty Party) CreateApplication(int drops, int heroes = 1)
    {
        var party = new GameParty("party", Place);
        for (var index = 0; index < heroes; index++)
        {
            var hero = TestObjectMother.CreateCreature($"Hero {index}");
            hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Greatsword", attackSpeed: 1, baseDamage: 100);
            party.AddMember(hero);
        }

        var monsterDrops = new TestMonsterDrops(drops == 0 ? [] : [new ItemDrop(Fang, 100, drops)]);
        var application = new GameApplication(TestObjectMother.CreateWorld(new SequenceRandomSource()), [party],
            TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster, randomSource: new FixedRandomSource(1),
            progressionRandomSource: new FixedRandomSource(NoProgressionRoll), initiativeRandomSource: new FixedRandomSource(1),
            items: new ItemCatalog([Fang]), monsterDrops: monsterDrops);
        return (application, party);
    }

    private static void WinCombat(GameApplication application, GameParty party)
    {
        application.StartCombat(party.Id, new EncounterTemplate("goblin", "Goblin",
            [new CreatureTemplate("Goblin", new SpriteReference("goblin"), CreatureId: MonsterId)]));
        for (var second = 0; second < 30 && application.ActiveCombats.Count > 0; second++)
        {
            application.Update(1);
        }

        Assert.Empty(application.ActiveCombats);
    }

    private sealed class TestMonsterDrops(IReadOnlyList<ItemDrop> drops) : IMonsterDrops
    {
        public IReadOnlyList<ItemDrop> DropsOf(string monsterTemplateId) => monsterTemplateId == MonsterId ? drops : [];
    }
}
