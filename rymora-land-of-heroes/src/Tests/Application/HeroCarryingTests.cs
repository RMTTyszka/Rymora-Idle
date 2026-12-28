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
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class HeroCarryingTests
{
    private static readonly TilePosition Smithy = new(0, 0);
    private static readonly TilePosition Field = new(1, 0);
    private static readonly MaterialItem Iron = new("Iron", Level: 1, Weight: 3, "iron", MaterialKind.Ore);
    private static readonly CraftingRecipe Dagger = new("dagger", "Dagger", MaterialKind.Ore, MaterialQuantity: 2, Weight: 10);
    private static readonly CraftingOrder IronDagger = new(Dagger, Iron);
    private static readonly CarryingConfig Carrying =
        new(BaseCapacity: 50, CapacityPerStrength: 10, SlowLoadRatio: 0.8f, SlowSpeedMultiplier: 0.5f);
    private const float Capacity = 60;
    private const int Pass = 100;

    [Fact]
    public void Capacity_grows_with_strength()
    {
        var hero = TestObjectMother.CreateCreature("Ayla");
        Assert.Equal(Capacity, Carrying.GetCapacity(hero));

        hero.Attributes[AttributeType.Strength].AddPoints(10);

        Assert.Equal(80, Carrying.GetCapacity(hero));
    }

    [Theory]
    [InlineData(47.9f, Encumbrance.Normal)]
    [InlineData(48, Encumbrance.Slowed)]
    [InlineData(60, Encumbrance.Slowed)]
    [InlineData(60.5f, Encumbrance.Immobile)]
    public void Hero_is_slowed_from_eighty_percent_of_the_capacity_and_stuck_above_it(float weight, Encumbrance expected)
    {
        var hero = TestObjectMother.CreateCreature("Ayla");
        Carry(hero, weight);

        Assert.Equal(expected, Carrying.GetEncumbrance(hero));
    }

    [Theory]
    [InlineData(0, 3, 15)]
    [InlineData(40, 3, 2)]
    [InlineData(40, 2, 3)]
    [InlineData(48, 1, 0)]
    [InlineData(55, 1, 0)]
    [InlineData(40, 0, int.MaxValue)]
    public void Units_without_slowing_stop_before_the_weight_that_slows_the_hero(float carried, float unitWeight, int expected)
    {
        var hero = TestObjectMother.CreateCreature("Ayla");
        Carry(hero, carried);

        var units = Carrying.GetUnitsWithoutSlowing(hero, unitWeight);

        Assert.Equal(expected, units);
        if (units is > 0 and < int.MaxValue)
        {
            var loaded = TestObjectMother.CreateCreature("Bram");
            Carry(loaded, carried + units * unitWeight);
            Assert.Equal(Encumbrance.Normal, Carrying.GetEncumbrance(loaded));
        }
    }

    [Fact]
    public void Worn_equipment_counts_toward_the_weight()
    {
        var hero = TestObjectMother.CreateCreature("Ayla");

        hero.Equipment.Chest = new ArmorInstance("Plate", 1, ArmorCategory.Heavy, Weight: 50);

        Assert.Equal(50, hero.CarriedWeight);
        Assert.Equal(Encumbrance.Slowed, Carrying.GetEncumbrance(hero));
    }

    [Fact]
    public void Gathering_stops_before_an_item_would_take_the_hero_past_the_capacity()
    {
        var (application, party) = CreateApplication(load: 54);

        Assert.True(application.StartGatheringActivity(party.Id, PartyActionType.Mine, Iron));
        application.Update(10);

        Assert.Equal(2, party.Leader!.Inventory.GetQuantity(Iron.Id, Iron.Level));
        Assert.Equal(Capacity, party.Leader.CarriedWeight);
        Assert.True(party.ActionQueue.IsIdle);
        Assert.Contains(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.InventoryFull);
    }

    [Fact]
    public void The_history_names_the_hero_who_gathers_not_the_leader()
    {
        var (application, party) = CreateApplication();
        var gatherer = TestObjectMother.CreateCreature("Bram");
        party.AddMember(gatherer);

        Assert.True(application.StartGatheringActivity(party.Id, gatherer.Id, PartyActionType.Mine, Iron));
        application.Update(1);

        Assert.Equal("Bram", application.ActivityHistory.Entries.First(entry => entry.Kind == ActivityEventKind.MiningStarted).ActorName);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(57, true)]
    [InlineData(58, false)]
    public void A_hero_can_gather_while_they_can_carry_one_of_the_materials_the_tile_gives(float load, bool expected)
    {
        var (application, party) = CreateApplication(load);

        Assert.Equal(expected, application.CanCarryGathered(party.Leader!, Smithy, PartyActionType.Mine));
    }

    [Fact]
    public void Gathering_cannot_start_when_the_hero_cannot_carry_one_more_item()
    {
        var (application, party) = CreateApplication(load: 58);

        Assert.False(application.StartGatheringActivity(party.Id, PartyActionType.Mine, Iron));
    }

    [Fact]
    public void A_slowed_group_takes_longer_to_gather()
    {
        var (application, party) = CreateApplication(load: 48);

        application.StartGatheringActivity(party.Id, PartyActionType.Mine, Iron);
        application.Update(1);
        Assert.Equal(0, party.Leader!.Inventory.GetQuantity(Iron.Id, Iron.Level));

        application.Update(1);
        Assert.Equal(1, party.Leader.Inventory.GetQuantity(Iron.Id, Iron.Level));
    }

    [Fact]
    public void A_group_with_a_hero_carrying_too_much_cannot_travel_or_explore()
    {
        var (application, party) = CreateApplication();
        var companion = TestObjectMother.CreateCreature("Bram");
        party.AddMember(companion);
        Carry(companion, 61);

        Assert.True(application.IsOverloaded(party.Id));
        Assert.False(application.StartTravelActivity(party.Id, Field));
        Assert.False(application.StartExplorationActivity(party.Id));
    }

    [Fact]
    public void A_slowed_group_takes_longer_to_travel()
    {
        var (application, party) = CreateApplication(load: 48);

        Assert.True(application.StartTravelActivity(party.Id, Field));
        var duration = party.ActionQueue.CurrentOrNextRequest!.TravelDuration;
        application.Update(duration);

        Assert.Equal(Smithy, party.Position);
        application.Update(duration);
        Assert.Equal(Field, party.Position);
    }

    [Fact]
    public void Crafted_item_weighs_what_the_equipment_record_says()
    {
        Assert.Equal(Dagger.Weight, IronDagger.CreateItem().Weight);
        Assert.Equal(4, IronDagger.WeightChange);
    }

    [Fact]
    public void Crafting_stops_before_an_item_would_take_the_crafter_past_the_capacity()
    {
        var (application, party) = CreateApplication(load: 44, iron: 4);

        Assert.True(application.StartCrafting(party.Id, IronDagger, 2));
        application.Update(10);

        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(IronDagger.ItemId, Iron.Level));
        Assert.True(party.ActionQueue.IsIdle);
        Assert.Equal(CraftingAvailability.TooHeavy, application.GetCraftingAvailability(party.Id, IronDagger));
        Assert.Contains(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.InventoryFull);
    }

    [Fact]
    public void Crafting_takes_its_materials_from_the_hero_first_and_then_from_their_mount()
    {
        var (application, party) = CreateApplication(iron: 1);
        var mount = TestObjectMother.CreateCreature("Horse");
        mount.Inventory.AddItem(new Item(Iron.Name, Iron.Level, Iron.Weight, 3, Iron.Id, Iron.Kind));
        party.Leader!.SetMount(mount);

        Assert.True(application.StartCrafting(party.Id, IronDagger, 2));
        application.Update(10);

        Assert.Equal(2, party.Leader!.Inventory.GetQuantity(IronDagger.ItemId, Iron.Level));
        Assert.Equal(0, party.Leader!.Inventory.GetQuantity(Iron.Id, Iron.Level));
        Assert.Equal(0, mount.Inventory.GetQuantity(Iron.Id, Iron.Level));
    }

    [Fact]
    public void Heroes_in_the_same_place_hand_items_to_each_other()
    {
        var party = CreateParty(iron: 3);
        var other = new GameParty("party-2", Smithy);
        other.AddMember(TestObjectMother.CreateCreature("Bram"));
        var application = Create(party, other);
        var giver = party.Leader!;
        var receiver = other.Leader!;

        Assert.Equal([receiver], application.GetItemReceivers(giver));
        Assert.True(application.TransferItem(giver, receiver, Iron.Id, Iron.Level, 2));

        Assert.Equal(1, giver.Inventory.GetQuantity(Iron.Id, Iron.Level));
        Assert.Equal(2, receiver.Inventory.GetQuantity(Iron.Id, Iron.Level));
    }

    [Fact]
    public void Heroes_in_different_places_cannot_hand_items_to_each_other()
    {
        var party = CreateParty(iron: 1);
        var other = new GameParty("party-2", Field);
        other.AddMember(TestObjectMother.CreateCreature("Bram"));
        var application = Create(party, other);

        Assert.False(application.TransferItem(party.Leader!, other.Leader!, Iron.Id, Iron.Level, 1));
        Assert.Empty(application.GetItemReceivers(party.Leader!));
        Assert.False(application.CanTransferItems(party.Leader!, party.Leader!));
    }

    [Fact]
    public void Items_cannot_be_handed_over_during_combat()
    {
        var (application, party) = CreateApplication(iron: 1);
        var companion = TestObjectMother.CreateCreature("Bram");
        party.AddMember(companion);
        party.IsInCombat = true;

        Assert.False(application.TransferItem(party.Leader!, companion, Iron.Id, Iron.Level, 1));
    }

    [Fact]
    public void A_slowed_hero_attacks_at_a_slower_pace()
    {
        var slowed = TestObjectMother.CreateCreature("Ayla");
        var free = TestObjectMother.CreateCreature("Bram");
        Carry(slowed, 48);
        var monster = TestObjectMother.CreateCreature("Goblin");

        var combat = new CombatInstance([slowed, free], [monster], TestObjectMother.CreateGameConfig().Combat,
            initiativeRandomSource: new SequenceRandomSource(1, 1, 1), carrying: Carrying);

        Assert.Equal(0.5f, combat.Heroes[0].ActionSpeed);
        Assert.Equal(1, combat.Heroes[1].ActionSpeed);
        Assert.Equal(1, combat.Monsters[0].ActionSpeed);
    }

    [Fact]
    public void A_strength_bonus_from_an_effect_frees_a_slowed_hero_while_it_lasts()
    {
        var hero = TestObjectMother.CreateCreature("Ayla");
        Carry(hero, 48);
        var combat = CombatWith(hero);
        var bearer = combat.Heroes[0];

        bearer.ApplyEffect(EffectObjectMother.Active(EffectObjectMother.AttributeEffect("might", AttributeType.Strength, 5), 10, bearer));
        Assert.Equal(1, bearer.ActionSpeed);

        bearer.ClearEffects();
        Assert.Equal(0.5f, bearer.ActionSpeed);
    }

    [Fact]
    public void A_strength_penalty_from_an_effect_slows_a_hero_that_was_free()
    {
        var hero = TestObjectMother.CreateCreature("Ayla");
        Carry(hero, 42);
        var combat = CombatWith(hero);
        var bearer = combat.Heroes[0];
        Assert.Equal(1, bearer.ActionSpeed);

        bearer.ApplyEffect(EffectObjectMother.Active(EffectObjectMother.AttributeEffect("weak", AttributeType.Strength, -5), 10, bearer));

        Assert.Equal(0.5f, bearer.ActionSpeed);
    }

    private static CombatInstance CombatWith(Creature hero) =>
        new([hero], [TestObjectMother.CreateCreature("Goblin")], TestObjectMother.CreateGameConfig().Combat,
            initiativeRandomSource: new SequenceRandomSource(1, 1), carrying: Carrying);

    [Fact]
    public void Each_hero_keeps_what_they_carry_after_a_save()
    {
        var (application, party) = CreateApplication(iron: 3);

        var json = JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch));
        var restored = SaveRestorer.Restore(JsonSerializer.Deserialize<SaveData>(json)!, application.World, application.Config,
            TestObjectMother.CreateMonster, new SequenceRandomSource(Pass), recipes: application.Recipes);

        Assert.Equal(3, restored.Parties.Get(party.Id).Leader!.Inventory.GetQuantity(Iron.Id, Iron.Level));
    }

    [Fact]
    public void Carrying_settings_need_a_slow_ratio_and_speed_between_zero_and_one()
    {
        Assert.True(Carrying.IsValid());
        Assert.False((Carrying with { SlowLoadRatio = 0 }).IsValid());
        Assert.False((Carrying with { SlowLoadRatio = 1.1f }).IsValid());
        Assert.False((Carrying with { SlowSpeedMultiplier = 0 }).IsValid());
        Assert.False((Carrying with { BaseCapacity = -1 }).IsValid());
        Assert.False((Carrying with { CapacityPerStrength = float.NaN }).IsValid());
    }

    private static (GameApplication Application, GameParty Party) CreateApplication(float load = 0, int iron = 0)
    {
        var party = CreateParty(load, iron);
        return (Create(party), party);
    }

    private static GameParty CreateParty(float load = 0, int iron = 0)
    {
        var party = new GameParty("party-1", Smithy);
        var hero = TestObjectMother.CreateCreature("Ayla");
        party.AddMember(hero);
        Carry(hero, load);
        if (iron > 0)
        {
            hero.Inventory.AddItem(new Item(Iron.Name, Iron.Level, Iron.Weight, iron, Iron.Id, Iron.Kind));
        }

        return party;
    }

    private static GameApplication Create(params GameParty[] parties) =>
        new(CreateWorld(), parties, TestObjectMother.CreateGameConfig() with { Carrying = Carrying },
            (template, _) => TestObjectMother.CreateMonster(template),
            new SequenceRandomSource(Enumerable.Repeat(Pass, 50).ToArray()),
            progressionRandomSource: new SequenceRandomSource(Enumerable.Repeat(10_000, 50).ToArray()),
            recipes: [Dagger]);

    private static WorldState CreateWorld()
    {
        var tiles = TestObjectMother.CreateWorld(new SequenceRandomSource(), minePositions: [Smithy]).Tiles
            .Select(tile => tile.Position == Smithy
                ? tile with
                {
                    Place = new PlaceDefinition("smithy", "Smithy", Smithy,
                        Workshops: [new WorkshopDefinition("forge", "Bram's Forge", Workshop.Forge)])
                }
                : tile);
        return new WorldState(tiles, new SequenceRandomSource(), hazardMaterials: new Dictionary<PartyActionType, HazardMaterials>
        {
            [PartyActionType.Mine] = HazardMaterials.Everywhere([Iron], GatheringChances.Default)
        });
    }

    private static void Carry(Creature hero, float weight)
    {
        if (weight > 0)
        {
            hero.Inventory.AddItem(new Item("Stone", 1, weight, 1));
        }
    }
}
