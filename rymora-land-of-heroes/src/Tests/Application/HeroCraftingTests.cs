using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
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

public sealed class HeroCraftingTests
{
    private static readonly TilePosition Forge = new(0, 0);
    private static readonly TilePosition Field = new(1, 0);
    private static readonly MaterialItem Iron = new("Iron", Level: 1, Weight: 3, "iron", MaterialKind.Ingot);
    private static readonly MaterialItem Silver = new("Silver", Level: 4, Weight: 2, "silver", MaterialKind.Ingot);
    private static readonly MaterialItem IronOre = new("Iron", Level: 1, Weight: 3, "iron-ore", MaterialKind.Ore);
    private static readonly MaterialItem Oak = new("Oak", Level: 1, Weight: 4, "oak", MaterialKind.Wood);
    private static readonly CraftingRecipe Dagger = new("dagger", "Adaga", MaterialKind.Ingot, MaterialQuantity: 2);
    private static readonly CraftingRecipe Ring = new("ring", "Anel", MaterialKind.Ingot, MaterialQuantity: 1);
    private static readonly CraftingRecipe Bow = new("bow", "Arco", MaterialKind.Wood, MaterialQuantity: 3);
    private static readonly CraftingOrder IronDagger = new(Dagger, Iron);
    private static readonly CraftingOrder SilverDagger = new(Dagger, Silver);
    private static readonly CraftingOrder SilverRing = new(Ring, Silver);
    private static readonly CraftingConfig Crafting =
        new(AttemptSeconds: 5, FailuresToLoseMaterial: 2);
    private const int Pass = 100;
    private const int IronMiss = 28;
    private const int NoSkillGain = 10_000;

    [Fact]
    public void Each_crafted_item_consumes_its_material_and_goes_to_the_inventory()
    {
        var (application, party) = CreateApplication(iron: 4);

        Assert.True(application.StartCrafting(party.Id, IronDagger, 2));
        application.Update(5);

        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(IronDagger.ItemId, Iron.Level));
        Assert.Equal(2, party.Leader!.Inventory.GetQuantity(Iron.Id, Iron.Level));
    }

    [Fact]
    public void Crafting_ends_after_the_requested_items_are_made()
    {
        var (application, party) = CreateApplication(iron: 4);

        application.StartCrafting(party.Id, IronDagger, 2);
        application.Update(10);

        Assert.Equal(2, party.Leader!.Inventory.GetQuantity(IronDagger.ItemId, Iron.Level));
        Assert.True(party.ActionQueue.IsIdle);
        Assert.Contains(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.ItemCrafted && entry.Quantity == 2);
    }

    [Fact]
    public void Crafted_item_takes_the_level_of_its_material()
    {
        var item = SilverDagger.CreateItem();

        Assert.Equal(Silver.Level, item.Level);
        Assert.Equal(Silver.Name, item.Material);
        Assert.Null(item.Kind);
    }

    [Fact]
    public void Same_equipment_made_of_different_materials_is_kept_apart()
    {
        var (application, party) = CreateApplication(iron: 2, silver: 2);

        application.StartCrafting(party.Id, IronDagger, 1);
        application.Update(5);
        application.StartCrafting(party.Id, SilverDagger, 1);
        application.Update(5);

        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(IronDagger.ItemId, Iron.Level));
        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(SilverDagger.ItemId, Silver.Level));
    }

    [Fact]
    public void Options_pair_each_carried_material_with_the_equipment_of_its_kind()
    {
        var (application, party) = CreateApplication(iron: 1, oak: 1);

        var options = application.GetCraftingOptions(party.Id);

        Assert.Equal([IronDagger, new CraftingOrder(Ring, Iron), new CraftingOrder(Bow, Oak)], options.OrderBy(option => option.Recipe.EquipmentName));
    }

    [Fact]
    public void Equipment_cannot_be_crafted_from_a_material_of_another_kind()
    {
        var (application, party) = CreateApplication(oak: 4);

        Assert.Equal(CraftingAvailability.Unavailable, application.GetCraftingAvailability(party.Id, new CraftingOrder(Dagger, Oak)));
    }

    [Fact]
    public void Failed_attempt_costs_only_time_and_is_repeated()
    {
        var (application, party) = CreateApplication(iron: 2, rolls: [IronMiss, Pass]);

        application.StartCrafting(party.Id, IronDagger, 1);
        application.Update(5);

        Assert.Equal(2, party.Leader!.Inventory.GetQuantity(Iron.Id, Iron.Level));
        Assert.Equal(0, party.ActionQueue.Current!.ExecutedCount);

        application.Update(5);

        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(IronDagger.ItemId, Iron.Level));
    }

    [Fact]
    public void Only_the_second_failure_in_a_row_loses_the_material()
    {
        var (application, party) = CreateApplication(silver: 1, rolls: [1, 1]);

        application.StartCrafting(party.Id, SilverRing, 1);
        application.Update(5);

        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(Silver.Id, Silver.Level));

        application.Update(5);

        Assert.Equal(0, party.Leader!.Inventory.GetQuantity(Silver.Id, Silver.Level));
        Assert.Equal(0, party.Leader!.Inventory.GetQuantity(SilverRing.ItemId, Silver.Level));
    }

    [Fact]
    public void Each_item_starts_counting_failures_again()
    {
        var (application, party) = CreateApplication(iron: 4, rolls: [IronMiss, Pass, IronMiss, Pass]);

        application.StartCrafting(party.Id, IronDagger, 2);
        application.Update(20);

        Assert.Equal(2, party.Leader!.Inventory.GetQuantity(IronDagger.ItemId, Iron.Level));
        Assert.DoesNotContain(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.CraftingMaterialLost);
    }

    [Fact]
    public void Crafting_stops_when_the_material_runs_out()
    {
        var (application, party) = CreateApplication(silver: 1, rolls: [1, 1]);

        application.StartCrafting(party.Id, SilverRing, 1);
        application.Update(10);

        Assert.True(party.ActionQueue.IsIdle);
        Assert.Contains(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.CraftingMaterialLost);
    }

    [Fact]
    public void Requested_quantity_is_limited_by_the_material_carried()
    {
        var (application, party) = CreateApplication(iron: 5);

        application.StartCrafting(party.Id, IronDagger, 10);

        Assert.Equal(2, party.ActionQueue.CurrentOrNextRequest!.LimitCount);
    }

    [Fact]
    public void Harder_material_lowers_the_chance_of_crafting()
    {
        var (application, party) = CreateApplication();

        Assert.Equal(0.5f, application.GetCraftingSuccessChance(party.Id, Iron), 3);
        Assert.Equal(0.2f, application.GetCraftingSuccessChance(party.Id, Silver), 3);
    }

    [Fact]
    public void Blacksmithing_raises_the_chance_of_crafting()
    {
        var (application, party) = CreateApplication();

        party.Leader!.Skills[SkillType.Blacksmithing].AddPoints(50);

        Assert.Equal(0.7f, application.GetCraftingSuccessChance(party.Id, Silver), 3);
    }

    [Fact]
    public void Material_loss_chance_is_the_chance_of_failing_twice_in_a_row()
    {
        var (application, party) = CreateApplication();

        Assert.Equal(0.25f, application.GetCraftingMaterialLossChance(party.Id, Iron), 3);
        Assert.Equal(0.64f, application.GetCraftingMaterialLossChance(party.Id, Silver), 3);
    }

    [Fact]
    public void Crafting_needs_a_forge_in_the_current_place()
    {
        var (application, party) = CreateApplication(iron: 2, position: Field);

        Assert.Equal(CraftingAvailability.NoForge, application.GetCraftingAvailability(party.Id, IronDagger));
        Assert.False(application.StartCrafting(party.Id, IronDagger, 1));
    }

    [Fact]
    public void Crafting_reports_missing_material_and_unknown_equipment()
    {
        var (application, party) = CreateApplication(iron: 1);

        Assert.Equal(CraftingAvailability.NotEnoughMaterial, application.GetCraftingAvailability(party.Id, IronDagger));
        Assert.Equal(CraftingAvailability.Unavailable, application.GetCraftingAvailability(party.Id, new CraftingOrder(Dagger with { EquipmentId = "missing" }, Iron)));
    }

    [Fact]
    public void Crafting_can_be_stopped()
    {
        var (application, party) = CreateApplication(iron: 2);
        application.StartCrafting(party.Id, IronDagger, 1);

        application.StopActivity(party.Id);

        Assert.True(party.ActionQueue.IsIdle);
    }

    [Fact]
    public void Crafting_in_progress_survives_a_save_and_finishes_after_loading()
    {
        var (application, party) = CreateApplication(iron: 2);
        application.StartCrafting(party.Id, IronDagger, 1);
        application.Update(3);

        var json = JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch));
        var restored = SaveRestorer.Restore(JsonSerializer.Deserialize<SaveData>(json)!, application.World, application.Config,
            TestObjectMother.CreateMonster, new SequenceRandomSource(Pass),
            progressionRandomSource: new SequenceRandomSource(NoSkillGain, NoSkillGain), recipes: application.Recipes);
        var restoredParty = restored.Parties.Get(party.Id);
        restored.Update(2);

        Assert.Equal(1, restoredParty.Leader!.Inventory.GetQuantity(IronDagger.ItemId, Iron.Level));
    }

    [Fact]
    public void A_failure_in_a_row_survives_a_save()
    {
        var (application, party) = CreateApplication(silver: 1, rolls: [1]);
        application.StartCrafting(party.Id, SilverRing, 1);
        application.Update(5);

        var json = JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch));
        var restored = SaveRestorer.Restore(JsonSerializer.Deserialize<SaveData>(json)!, application.World, application.Config,
            TestObjectMother.CreateMonster, new SequenceRandomSource(1),
            progressionRandomSource: new SequenceRandomSource(NoSkillGain, NoSkillGain), recipes: application.Recipes);
        restored.Update(5);

        Assert.Equal(0, restored.Parties.Get(party.Id).Leader!.Inventory.GetQuantity(Silver.Id, Silver.Level));
    }

    [Fact]
    public void Crafting_settings_need_a_positive_attempt_time_and_at_least_one_failure_to_lose_material()
    {
        Assert.True(Crafting.IsValid());
        Assert.False((Crafting with { AttemptSeconds = 0 }).IsValid());
        Assert.False((Crafting with { FailuresToLoseMaterial = 0 }).IsValid());
    }

    [Fact]
    public void Two_recipes_for_the_same_equipment_are_rejected()
    {
        var party = new GameParty("party-1", Forge);

        Assert.Throws<ArgumentException>(() => new GameApplication(CreateWorld(), [party], TestObjectMother.CreateGameConfig(),
            (template, _) => TestObjectMother.CreateMonster(template), recipes: [Dagger, Dagger with { MaterialQuantity = 3 }]));
    }

    [Fact]
    public void Smelting_turns_five_ores_into_an_ingot_of_the_same_metal_that_weighs_two_and_a_half_ores()
    {
        var (application, party) = CreateApplication(ironOre: 10);
        var smelting = Assert.Single(application.GetCraftingOptions(party.Id));

        Assert.True(application.StartCrafting(party.Id, smelting, 1));
        application.Update(5);

        var ingot = party.Leader!.Inventory.GetItem(smelting.ItemId, IronOre.Level);
        Assert.NotNull(ingot);
        Assert.Equal((IronOre.Name, MaterialKind.Ingot, 7.5f, (string?)null), (ingot.Name, ingot.Kind!.Value, ingot.Weight, ingot.Material));
        Assert.Equal(5, party.Leader.Inventory.GetQuantity(IronOre.Id, IronOre.Level));
        Assert.Contains(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.ItemCrafted
            && entry.Subject == "Lingote" && entry.Material == IronOre.Name);
    }

    [Fact]
    public void Smelted_ingots_are_what_metal_equipment_is_made_of()
    {
        var (application, party) = CreateApplication(ironOre: 10);
        var smelting = Assert.Single(application.GetCraftingOptions(party.Id));
        application.StartCrafting(party.Id, smelting, 2);
        application.Update(10);

        var options = application.GetCraftingOptions(party.Id).Where(order => order.Material.Kind == MaterialKind.Ingot);

        Assert.Equal(["Adaga", "Anel"], options.Select(order => order.Recipe.EquipmentName).Order());
    }

    [Fact]
    public void Equipment_cannot_use_the_id_reserved_for_ingots()
    {
        var party = new GameParty("party-1", Forge);

        Assert.Throws<ArgumentException>(() => new GameApplication(CreateWorld(), [party], TestObjectMother.CreateGameConfig(),
            (template, _) => TestObjectMother.CreateMonster(template), recipes: [Dagger with { EquipmentId = CraftingRecipe.IngotId }]));
    }

    private static (GameApplication Application, GameParty Party) CreateApplication(
        int iron = 0, int silver = 0, int oak = 0, int[]? rolls = null, TilePosition? position = null, int ironOre = 0)
    {
        var party = new GameParty("party-1", position ?? Forge);
        party.AddMember(TestObjectMother.CreateCreature("Ayla"));
        AddMaterial(party, Iron, iron);
        AddMaterial(party, IronOre, ironOre);
        AddMaterial(party, Silver, silver);
        AddMaterial(party, Oak, oak);
        var application = new GameApplication(CreateWorld(), [party],
            TestObjectMother.CreateGameConfig() with { SkillTests = SkillTestConfig.Default, Crafting = Crafting },
            (template, _) => TestObjectMother.CreateMonster(template),
            new SequenceRandomSource(rolls ?? Enumerable.Repeat(Pass, 20).ToArray()),
            progressionRandomSource: new SequenceRandomSource(Enumerable.Repeat(NoSkillGain, 20).ToArray()),
            recipes: [Dagger, Ring, Bow]);
        return (application, party);
    }

    private static WorldState CreateWorld()
    {
        var tiles = TestObjectMother.CreateWorld(new SequenceRandomSource()).Tiles
            .Select(tile => tile.Position == Forge
                ? tile with { Place = new PlaceDefinition("smithy", "Ferraria", Forge, Forges: [new ForgeDefinition("forge", "Forja do Bram")]) }
                : tile);
        return new WorldState(tiles, new SequenceRandomSource());
    }

    private static void AddMaterial(GameParty party, MaterialItem material, int quantity)
    {
        if (quantity > 0)
        {
            party.Leader!.Inventory.AddItem(new Item(material.Name, material.Level, material.Weight, quantity, material.Id, material.Kind));
        }
    }
}
