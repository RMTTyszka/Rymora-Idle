using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using System.Text.Json;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

/// <summary>Resting outside a Safe place with a sleeping bag or a tent (Ramiro, 2026-12-27).</summary>
public sealed class ShelterRestTests
{
    private static readonly ItemTemplate SleepingBag = new("sleeping-bag", "Sleeping Bag", 1, 3.75f, ItemUses.Sellable,
        shelter: new RestShelter(ShelterCoverage.Hero, 0, 60));
    private static readonly ItemTemplate Tent = new("tent", "Tent", 1, 18.75f, ItemUses.Sellable,
        shelter: new RestShelter(ShelterCoverage.Party, 20, 80));
    private static readonly ItemCatalog Items = new([SleepingBag, Tent]);
    private static readonly TilePosition Origin = new(0, 0);
    private static readonly EncounterTemplate Wolves = new("wolves", "Wolves", [new CreatureTemplate("Wolf")]);

    [Theory]
    [InlineData(1, 20)]
    [InlineData(20, 80)]
    [InlineData(10, 48.42f)]
    [InlineData(35, 80)]
    public void A_shelter_reduction_grows_in_a_straight_line_from_level_one_to_level_twenty(int level, float expected)
    {
        Assert.Equal(expected, Tent.Shelter!.ReductionAt(level), 2);
    }

    [Fact]
    public void A_sleeping_bag_reduces_nothing_at_level_one_and_sixty_percent_at_level_twenty()
    {
        Assert.Equal(0, SleepingBag.Shelter!.ReductionAt(1));
        Assert.Equal(60, SleepingBag.Shelter.ReductionAt(20));
    }

    [Fact]
    public void Resting_outside_a_safe_place_needs_a_shelter()
    {
        var (application, _) = CreateApplication([]);

        Assert.False(application.CanRestAt("party", Origin));
        Assert.False(application.StartRestingActivity("party"));
    }

    [Fact]
    public void A_party_needs_one_sleeping_bag_for_each_living_hero()
    {
        var (application, party) = CreateApplication([Bag(level: 1, quantity: 2)], heroCount: 3);

        Assert.False(application.CanRestAt(party.Id, Origin));

        party.Members[2].Inventory.AddItem(Bag(level: 1, quantity: 1));
        Assert.True(application.CanRestAt(party.Id, Origin));

        party.Members[2].TakeDamage(1000);
        Assert.False(party.Members[2].IsAlive);
        Assert.True(application.StartRestingActivity(party.Id));
    }

    [Fact]
    public void One_tent_covers_the_whole_party_and_is_used_up_when_the_rest_starts()
    {
        var (application, party) = CreateApplication([TentItem(level: 1, quantity: 2)], heroCount: 3);
        Assert.True(application.StartRestingActivity(party.Id));

        application.Update(0.1f);
        application.Update(0.1f);

        Assert.Equal(1, party.Members[0].Inventory.GetQuantity(Tent.Id, 1));
        Assert.Equal(new RestShelterCover(Tent.Id, 1), party.ActionQueue.Current!.Shelter);
    }

    [Fact]
    public void The_lowest_level_among_the_sleeping_bags_used_sets_the_reduction_and_the_highest_levels_are_used_first()
    {
        var (application, party) = CreateApplication([Bag(level: 20, quantity: 1), Bag(level: 10, quantity: 1), Bag(level: 1, quantity: 1)], heroCount: 2);

        var plan = application.FindRestShelter(party.Id)!;

        Assert.Equal(new RestShelterCover(SleepingBag.Id, 10), plan.Cover);
        Assert.Equal(SleepingBag.Shelter!.ReductionAt(10), plan.ReductionPercent);
        plan.Consume();
        Assert.Equal(1, party.Members[0].Inventory.GetQuantity(SleepingBag.Id, 1));
        Assert.Equal(0, party.Members[0].Inventory.GetQuantity(SleepingBag.Id, 20));
        Assert.Equal(0, party.Members[0].Inventory.GetQuantity(SleepingBag.Id, 10));
    }

    [Fact]
    public void Shelters_do_not_add_up_the_one_that_reduces_most_is_used()
    {
        var (application, party) = CreateApplication([TentItem(level: 1, quantity: 1), Bag(level: 20, quantity: 1)]);

        var plan = application.FindRestShelter(party.Id)!;

        Assert.Equal(new RestShelterCover(SleepingBag.Id, 20), plan.Cover);
        plan.Consume();
        Assert.Equal(1, party.Members[0].Inventory.GetQuantity(Tent.Id, 1));
    }

    [Fact]
    public void A_shelter_rest_heals_like_a_rest_and_uses_nothing_at_a_safe_place()
    {
        var (application, party) = CreateApplication([TentItem(level: 1, quantity: 1)], isSafe: true);
        party.Members[0].TakeDamage(50);
        var life = party.Members[0].Life;

        Assert.True(application.StartRestingActivity(party.Id));
        application.Update(10);

        Assert.True(party.Members[0].Life > life);
        Assert.Null(party.ActionQueue.Current!.Shelter);
        Assert.Equal(1, party.Members[0].Inventory.GetQuantity(Tent.Id, 1));
    }

    [Fact]
    public void A_shelter_rest_outside_a_safe_place_recovers_life_and_rolls_an_encounter_every_interval()
    {
        var (application, party) = CreateApplication([TentItem(level: 1, quantity: 1)], encounterProbability: 20);
        application.SetAdvancedHistoryEnabled(true);
        party.Members[0].TakeDamage(5);
        Assert.True(application.StartRestingActivity(party.Id));

        application.Update(3);

        var checks = EncounterChecks(application);
        Assert.Equal(3, checks.Length);
        Assert.All(checks, check => Assert.Equal(1600, check.Threshold));
    }

    [Fact]
    public void The_shelter_takes_its_percentage_off_the_encounter_chance_of_an_explore()
    {
        var (application, party) = CreateApplication([Bag(level: 20, quantity: 1)], encounterProbability: 50);
        application.SetAdvancedHistoryEnabled(true);
        Assert.True(application.StartRestingActivity(party.Id));

        application.Update(1);

        Assert.Equal(2000, Assert.Single(EncounterChecks(application)).Threshold!.Value, 1);
        Assert.False(party.IsInCombat);
    }

    [Fact]
    public void An_ambush_starts_a_combat_and_the_rest_goes_on_afterwards_without_using_another_shelter()
    {
        var (application, party) = CreateApplication([TentItem(level: 1, quantity: 2)], encounterProbability: 100, roll: 1);
        Assert.True(application.StartRestingActivity(party.Id));

        application.Update(1);

        Assert.True(party.IsInCombat);
        Assert.Equal(1, party.Members[0].Inventory.GetQuantity(Tent.Id, 1));
        Assert.Equal(PartyActionType.Rest, party.ActionQueue.Current!.Request.ActionType);
    }

    [Fact]
    public void Resting_on_a_place_meets_the_first_level_encounters_of_exploring_it()
    {
        var (application, party) = CreateApplication([TentItem(level: 1, quantity: 1)], encounterProbability: 100, roll: 1, level: new PlaceLevel([Wolves]));
        Assert.True(application.StartRestingActivity(party.Id));

        application.Update(1);

        Assert.Equal(Wolves.Id, application.ActiveCombats[party.Id].EncounterId);
    }

    [Fact]
    public void A_saved_shelter_rest_keeps_its_shelter_and_uses_nothing_more_after_loading()
    {
        var (application, party) = CreateApplication([TentItem(level: 7, quantity: 2)]);
        Assert.True(application.StartRestingActivity(party.Id));
        application.Update(0.5f);

        var save = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch)))!;
        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster, currentItems: Items);
        restored.Update(0.5f);

        var restoredParty = restored.Parties.Get(party.Id);
        Assert.Equal(new RestShelterCover(Tent.Id, 7), restoredParty.ActionQueue.Current!.Shelter);
        Assert.Equal(1, restoredParty.Members[0].Inventory.GetQuantity(Tent.Id, 7));
    }

    private static Item Bag(int level, int quantity) => Item.FromTemplate(SleepingBag, quantity) with { Level = level };

    private static Item TentItem(int level, int quantity) => Item.FromTemplate(Tent, quantity) with { Level = level };

    private static RollResult[] EncounterChecks(GameApplication application) => application.ActivityHistory.EntriesWithRolls
        .Where(entry => entry.Roll is { Kind: RollKind.EncounterCheck }).Select(entry => entry.Roll!.Value).ToArray();

    /// <summary>The first hero carries <paramref name="carried"/>; <paramref name="roll"/> is what every die shows.</summary>
    private static (GameApplication Application, GameParty Party) CreateApplication(Item[] carried, int heroCount = 1, bool isSafe = false,
        float encounterProbability = 0, int roll = 10000, PlaceLevel? level = null)
    {
        var place = level is null && !isSafe ? null : new PlaceDefinition("camp", "Camp", Origin, level is null ? null : [level], IsSafe: isSafe);
        var tile = new WorldTile(Origin, new TerrainData(TerrainType.Plain, true, 100, 1, 0, false, false, false), null, new ZoneData("zone", "Zone", 1, 0))
        {
            Place = place,
            TerrainEncounters = level is null ? [Wolves] : []
        };
        var party = new GameParty("party", Origin);
        for (var index = 0; index < heroCount; index++)
        {
            party.AddMember(TestObjectMother.CreateCreature($"Hero {index}"));
        }

        foreach (var item in carried)
        {
            party.Members[0].Inventory.AddItem(item);
        }

        var application = new GameApplication(new WorldState([tile], new FixedRandomSource(roll)), [party],
            TestObjectMother.CreateGameConfig(encounterProbability), TestObjectMother.CreateMonster,
            randomSource: new FixedRandomSource(roll), initiativeRandomSource: new FixedRandomSource(1), items: Items);
        return (application, party);
    }
}
