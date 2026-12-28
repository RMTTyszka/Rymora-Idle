using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class HeroEquippingTests
{
    private static readonly MaterialItem Iron = new("Iron", Level: 1, Weight: 4, "iron", MaterialKind.Ore);
    private static readonly MaterialItem Steel = new("Steel", Level: 3, Weight: 5, "steel", MaterialKind.Ore);
    private static readonly WeaponTemplate Sword = new("Sword", WeaponSize.Medium, WeaponDamageCategory.Cutting, Id: "sword");
    private static readonly ArmorTemplate Mail = new("Mail", ArmorCategory.Medium, "mail");
    private static readonly SlottedEquipmentTemplate Helmet = new("Helmet", EquipmentSlot.Head, Id: "helmet", Weight: 2);
    private static readonly SlottedEquipmentTemplate Ring = new("Ring", EquipmentSlot.Finger, Id: "ring", Weight: 0.5f);
    private static readonly WeaponTemplate Greatsword =
        new("Greatsword", WeaponSize.Heavy, WeaponDamageCategory.Cutting, Id: "greatsword", TwoHanded: true);
    private static readonly SlottedEquipmentTemplate Shield =
        new("Shield", EquipmentSlot.Offhand, EquipmentKind.Shield, "shield", ShieldSize: ShieldSize.Medium);
    private static readonly EquipmentCatalog Catalog = new([Sword, Greatsword], [Mail, Helmet, Ring, Shield],
        new MaterialRegistry([Iron, Steel], []));

    [Fact]
    public void A_crafted_stack_becomes_the_piece_with_the_level_and_material_of_the_stack()
    {
        var piece = Assert.IsType<WeaponInstance>(Catalog.CreateInstance(Stack("sword:steel", "Sword", level: 3, "Steel")));

        Assert.Equal(("Sword", 3, "Steel"), (piece.Name, piece.Level, piece.Material));
        Assert.Equal(EquipmentMaterialRule.Weight(2, Steel), piece.Weight);
    }

    [Fact]
    public void A_stack_that_is_not_equipment_of_the_content_is_not_a_piece()
    {
        Assert.Null(Catalog.CreateInstance(new Item("Pebble", 1, 1, 5, "pebble")));
        Assert.Null(Catalog.CreateInstance(Stack("sword:unknown-metal", "Sword", 1, "Iron")));
        Assert.Null(Catalog.CreateInstance(Stack("axe:iron", "Axe", 1, "Iron")));
    }

    [Fact]
    public void A_worn_piece_goes_back_to_the_stack_crafting_stores_the_same_piece_under()
    {
        var worn = Catalog.CreateInstance(Stack("sword:iron", "Sword", 1, "Iron"))!;

        var stack = Catalog.CreateItem(worn);

        Assert.Equal(("sword:iron", "Iron", 1, 1), (stack.Id, stack.Material, stack.Level, stack.Quantity));
        Assert.Equal(worn.Weight, stack.Weight);
    }

    [Fact]
    public void Slots_offered_follow_what_the_equipment_rules_allow()
    {
        var (application, hero) = CreateApplication();

        Assert.Equal([EquipmentSlot.MainHand, EquipmentSlot.Offhand], application.GetEquipSlots(Stack("sword:iron", "Sword", 1, "Iron")));
        Assert.Equal([EquipmentSlot.Chest], application.GetEquipSlots(Stack("mail:iron", "Mail", 1, "Iron")));
        Assert.Equal([EquipmentSlot.Head], application.GetEquipSlots(Stack("helmet:iron", "Helmet", 1, "Iron")));
        Assert.Equal([EquipmentSlot.FingerLeft, EquipmentSlot.FingerRight], application.GetEquipSlots(Stack("ring:iron", "Ring", 1, "Iron")));
        Assert.Empty(application.GetEquipSlots(new Item("Pebble", 1, 1, 5, "pebble")));
        Assert.NotNull(hero);
    }

    [Fact]
    public void A_shield_and_a_two_handed_weapon_block_each_other_and_the_backpack_says_why()
    {
        var (application, hero) = CreateApplication();
        hero.Inventory.AddItem(Stack("greatsword:iron", "Greatsword", 1, "Iron"));
        hero.Inventory.AddItem(Stack("shield:iron", "Shield", 1, "Iron"));
        Assert.True(application.EquipItem(hero, "greatsword:iron", 1, EquipmentSlot.MainHand));

        Assert.False(application.EquipItem(hero, "shield:iron", 1, EquipmentSlot.Offhand));
        Assert.NotNull(application.GetEquipBlock(hero, Stack("shield:iron", "Shield", 1, "Iron")));
        Assert.Equal(1, hero.Inventory.GetQuantity("shield:iron", 1));

        Assert.True(application.UnequipItem(hero, EquipmentSlot.MainHand));
        Assert.True(application.EquipItem(hero, "shield:iron", 1, EquipmentSlot.Offhand));
        Assert.NotNull(application.GetEquipBlock(hero, Stack("greatsword:iron", "Greatsword", 1, "Iron")));
        Assert.False(application.EquipItem(hero, "greatsword:iron", 1, EquipmentSlot.MainHand));
    }

    [Fact]
    public void Equipping_takes_one_unit_from_the_stack_and_wears_it()
    {
        var (application, hero) = CreateApplication();
        hero.Inventory.AddItem(Stack("sword:iron", "Sword", 1, "Iron") with { Quantity = 2 });

        Assert.True(application.EquipItem(hero, "sword:iron", 1, EquipmentSlot.MainHand));

        Assert.Equal(1, hero.Inventory.GetQuantity("sword:iron", 1));
        Assert.Equal("Sword", hero.Equipment.MainHand!.Name);
    }

    [Fact]
    public void Equipping_over_a_worn_piece_swaps_it_into_the_backpack()
    {
        var (application, hero) = CreateApplication();
        hero.Equipment.Equip(EquipmentSlot.Chest, Assert.IsType<ArmorInstance>(Catalog.CreateInstance(Stack("mail:iron", "Mail", 1, "Iron"))));
        hero.Inventory.AddItem(Stack("mail:steel", "Mail", 3, "Steel"));

        Assert.True(application.EquipItem(hero, "mail:steel", 3, EquipmentSlot.Chest));

        Assert.Equal(3, hero.Equipment.Chest!.Level);
        Assert.Equal(1, hero.Inventory.GetQuantity("mail:iron", 1));
        Assert.Equal(0, hero.Inventory.GetQuantity("mail:steel", 3));
    }

    [Fact]
    public void A_piece_in_the_wrong_slot_stays_in_the_backpack()
    {
        var (application, hero) = CreateApplication();
        hero.Inventory.AddItem(Stack("helmet:iron", "Helmet", 1, "Iron"));

        Assert.False(application.EquipItem(hero, "helmet:iron", 1, EquipmentSlot.Feet));

        Assert.Equal(1, hero.Inventory.GetQuantity("helmet:iron", 1));
        Assert.Null(hero.Equipment.Get(EquipmentSlot.Feet));
    }

    [Fact]
    public void Taking_a_piece_off_puts_it_in_the_backpack_and_equipping_it_again_restores_it()
    {
        var (application, hero) = CreateApplication();
        hero.Inventory.AddItem(Stack("ring:steel", "Ring", 3, "Steel"));
        Assert.True(application.EquipItem(hero, "ring:steel", 3, EquipmentSlot.FingerRight));
        var worn = hero.Equipment.Get(EquipmentSlot.FingerRight);

        Assert.True(application.UnequipItem(hero, EquipmentSlot.FingerRight));
        Assert.Null(hero.Equipment.Get(EquipmentSlot.FingerRight));
        Assert.Equal(1, hero.Inventory.GetQuantity("ring:steel", 3));

        Assert.True(application.EquipItem(hero, "ring:steel", 3, EquipmentSlot.FingerRight));
        Assert.Equal(worn, hero.Equipment.Get(EquipmentSlot.FingerRight));
    }

    [Fact]
    public void An_empty_slot_has_nothing_to_take_off()
    {
        var (application, hero) = CreateApplication();

        Assert.False(application.UnequipItem(hero, EquipmentSlot.Head));
    }

    [Fact]
    public void Carried_weight_is_the_same_before_and_after_a_swap()
    {
        var (application, hero) = CreateApplication();
        hero.Equipment.Equip(EquipmentSlot.Chest, Assert.IsType<ArmorInstance>(Catalog.CreateInstance(Stack("mail:iron", "Mail", 1, "Iron"))));
        hero.Inventory.AddItem(Catalog.CreateItem(hero.Equipment.Chest!));
        var before = hero.CarriedWeight;

        application.UnequipItem(hero, EquipmentSlot.Chest);
        application.EquipItem(hero, "mail:iron", 1, EquipmentSlot.Chest);

        Assert.Equal(before, hero.CarriedWeight);
    }

    [Fact]
    public void Equipment_cannot_be_changed_during_combat()
    {
        var (application, hero, party) = CreateApplicationWithParty();
        hero.Inventory.AddItem(Stack("mail:iron", "Mail", 1, "Iron"));
        hero.Equipment.Equip(EquipmentSlot.Head, Assert.IsType<SlottedEquipmentInstance>(Catalog.CreateInstance(Stack("helmet:iron", "Helmet", 1, "Iron"))));
        party.IsInCombat = true;

        Assert.False(application.EquipItem(hero, "mail:iron", 1, EquipmentSlot.Chest));
        Assert.False(application.UnequipItem(hero, EquipmentSlot.Head));
        Assert.Equal(1, hero.Inventory.GetQuantity("mail:iron", 1));
        Assert.NotNull(hero.Equipment.Get(EquipmentSlot.Head));
    }

    [Fact]
    public void A_piece_joins_a_stack_crafted_under_another_weight()
    {
        var (application, hero) = CreateApplication();
        hero.Equipment.Equip(EquipmentSlot.Chest, Assert.IsType<ArmorInstance>(Catalog.CreateInstance(Stack("mail:iron", "Mail", 1, "Iron"))));
        hero.Inventory.AddItem(Stack("mail:iron", "Mail", 1, "Iron") with { Weight = 99 });

        Assert.True(application.UnequipItem(hero, EquipmentSlot.Chest));

        Assert.Equal(2, hero.Inventory.GetQuantity("mail:iron", 1));
    }

    /// <summary>Metal pieces are made of ingots, whose id is the one of the processing followed by the one of the ore.</summary>
    [Fact]
    public void A_piece_forged_from_an_ingot_can_be_worn_saved_and_taken_off_with_the_weight_of_the_ingot()
    {
        var recipes = new[] { CraftingRecipe.Weapon("sword", "Sword", MaterialKind.Ingot, WeaponSize.Medium) };
        var config = TestObjectMother.CreateGameConfig();
        var materials = new MaterialRegistry([Iron], CraftingRecipe.WithProcessing(recipes, config));
        var ingot = materials.Find("ingot:iron")!;
        var forged = new CraftingOrder(recipes[0], ingot).CreateItem();
        var (application, hero) = CreateApplication(new EquipmentCatalog([Sword], [], materials));
        hero.Inventory.AddItem(forged);

        Assert.True(application.EquipItem(hero, forged.Id, 1, EquipmentSlot.MainHand));
        Assert.Equal(EquipmentMaterialRule.Weight(2, ingot), hero.Equipment.MainHand!.Weight);

        var restored = SaveRestorer.Restore(application.CreateSaveData(DateTimeOffset.UnixEpoch), application.World, config,
            TestObjectMother.CreateMonster, currentWeapons: [Sword], currentMaterials: [Iron], recipes: recipes).Parties.All.Single().Members[0];
        Assert.Equal(hero.Equipment.MainHand, restored.Equipment.MainHand);

        Assert.True(application.UnequipItem(hero, EquipmentSlot.MainHand));
        Assert.Equal(1, hero.Inventory.GetQuantity(forged.Id, 1));
    }

    [Fact]
    public void A_shield_weighs_the_material_it_is_made_of_and_not_its_record()
    {
        var shield = Catalog.CreateInstance(Stack("shield:steel", "Shield", 3, "Steel"))!;

        Assert.Equal(EquipmentMaterialRule.Weight(2, Steel), shield.Weight);
    }

    [Fact]
    public void A_worn_piece_keeps_its_material_through_a_save()
    {
        var (application, hero) = CreateApplication();
        hero.Inventory.AddItem(Stack("helmet:steel", "Helmet", 3, "Steel"));
        application.EquipItem(hero, "helmet:steel", 3, EquipmentSlot.Head);

        var restored = SaveRestorer.Restore(application.CreateSaveData(DateTimeOffset.UnixEpoch), application.World, application.Config,
            TestObjectMother.CreateMonster, currentMaterials: [Iron, Steel], currentEquipment: [Mail, Helmet, Ring]);

        Assert.Equal("Steel", restored.Parties.All.Single().Members[0].Equipment.Get(EquipmentSlot.Head)!.Material);
    }

    private static Item Stack(string id, string name, int level, string material) =>
        new(name, level, 1, 1, id, Material: material);

    private static (GameApplication Application, Creature Hero) CreateApplication(EquipmentCatalog? catalog = null)
    {
        var (application, hero, _) = CreateApplicationWithParty(catalog);
        return (application, hero);
    }

    private static (GameApplication Application, Creature Hero, GameParty Party) CreateApplicationWithParty(EquipmentCatalog? catalog = null)
    {
        var party = new GameParty("party", new TilePosition(0, 0));
        var hero = TestObjectMother.CreateCreature("Ayla");
        party.AddMember(hero);
        var application = new GameApplication(TestObjectMother.CreateWorld(new SequenceRandomSource()), [party],
            TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster, equipment: catalog ?? Catalog);
        return (application, hero, party);
    }
}
