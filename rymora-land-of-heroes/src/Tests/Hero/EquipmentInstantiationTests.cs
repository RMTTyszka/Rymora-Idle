using System.Text.Json;
using System.Text.Json.Nodes;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Hero;

public sealed class EquipmentInstantiationTests
{
    [Fact]
    public void Equipment_factory_preserves_the_stable_catalog_id()
    {
        var id = Guid.NewGuid().ToString();
        var template = new SlottedEquipmentTemplate("Ring", EquipmentSlot.Finger, Id: id);
        var instance = Assert.IsType<SlottedEquipmentInstance>(new EquipmentFactory().Create(template, 1));
        Assert.Equal(id, instance.Id);
    }

    [Fact]
    public void Equipment_factory_and_save_serialization_preserve_the_weight()
    {
        var factory = new EquipmentFactory();
        var weapon = factory.Create(TestObjectMother.CreateWeapon("Sword", 1) with { Weight = 3.5f }, 1);
        var armor = factory.Create(new ArmorTemplate("Plate", ArmorCategory.Heavy, Weight: 12), 1);
        var ring = factory.Create(new SlottedEquipmentTemplate("Ring", EquipmentSlot.Finger, Weight: 0.5f), 1);
        var restored = JsonSerializer.Deserialize<WeaponInstance>(JsonSerializer.Serialize((WeaponInstance)weapon))!;

        Assert.Equal([3.5f, 12f, 0.5f], new[] { weapon.Weight, armor.Weight, ring.Weight });
        Assert.Equal(3.5f, restored.Weight);
    }

    [Fact]
    public void Old_equipment_saves_without_a_weight_weigh_nothing()
    {
        var item = JsonSerializer.Deserialize<SlottedEquipmentInstance>("{\"Name\":\"Old ring\",\"Level\":1,\"Slot\":\"Finger\"}")!;
        Assert.Equal(0, item.Weight);
    }

    [Theory]
    [InlineData(EquipmentKind.Shield)]
    [InlineData(EquipmentKind.Catalyst)]
    public void Offhand_types_survive_instantiation_and_save_serialization(EquipmentKind kind)
    {
        var template = new SlottedEquipmentTemplate("Offhand", EquipmentSlot.Offhand, kind);
        var instance = Assert.IsType<SlottedEquipmentInstance>(new EquipmentFactory().Create(template, 2));
        var equipment = new Equipment();
        equipment.Equip(EquipmentSlot.Offhand, instance);
        var saved = JsonSerializer.Serialize(equipment.AdditionalItems[EquipmentSlot.Offhand]);
        var restored = JsonSerializer.Deserialize<SlottedEquipmentInstance>(saved)!;

        Assert.Equal(kind, restored.Kind);
        Assert.True(Equipment.CanEquip(EquipmentSlot.Offhand, restored));
        Assert.False(Equipment.CanEquip(EquipmentSlot.Head, restored));
        Assert.False(Equipment.CanEquip(EquipmentSlot.Head, new SlottedEquipmentTemplate("Invalid", EquipmentSlot.Head, kind)));
    }

    [Fact]
    public void Old_equipment_saves_without_a_kind_remain_usable()
    {
        var item = JsonSerializer.Deserialize<SlottedEquipmentInstance>("{\"Name\":\"Old shield\",\"Level\":1,\"Slot\":\"Offhand\"}")!;
        Assert.Equal(EquipmentKind.Other, item.Kind);
        Assert.True(Equipment.CanEquip(EquipmentSlot.Offhand, item));
    }

    [Fact]
    public void Rings_are_compatible_with_both_fingers_and_keep_their_equipped_positions()
    {
        var template = new SlottedEquipmentTemplate("Ring", EquipmentSlot.Finger);
        var factory = new EquipmentFactory();
        var equipment = new Equipment();
        var left = Assert.IsType<SlottedEquipmentInstance>(factory.Create(template, 2));
        var right = Assert.IsType<SlottedEquipmentInstance>(factory.Create(template, 3));

        Assert.True(Equipment.CanEquip(EquipmentSlot.FingerLeft, template));
        Assert.True(Equipment.CanEquip(EquipmentSlot.FingerRight, template));
        Assert.False(Equipment.CanEquip(EquipmentSlot.Finger, template));
        Assert.False(Equipment.CanEquip(EquipmentSlot.Neck, template));
        equipment.Equip(EquipmentSlot.FingerLeft, left);
        equipment.Equip(EquipmentSlot.FingerRight, right);

        Assert.Equal(EquipmentSlot.FingerLeft, equipment.AdditionalItems[EquipmentSlot.FingerLeft].Slot);
        Assert.Equal(EquipmentSlot.FingerRight, equipment.AdditionalItems[EquipmentSlot.FingerRight].Slot);
        Assert.Equal(2, equipment.AdditionalItems[EquipmentSlot.FingerLeft].Level);
        Assert.Equal(3, equipment.AdditionalItems[EquipmentSlot.FingerRight].Level);
        Assert.Equal(EquipmentSlot.Finger, left.Slot);
    }

    [Theory]
    [InlineData(EquipmentSlot.FingerLeft, EquipmentSlot.FingerRight)]
    [InlineData(EquipmentSlot.FingerRight, EquipmentSlot.FingerLeft)]
    public void Legacy_rings_can_be_equipped_on_either_finger(EquipmentSlot oldSlot, EquipmentSlot targetSlot)
    {
        var equipment = new Equipment();
        equipment.Equip(targetSlot, new SlottedEquipmentInstance("Old ring", 1, oldSlot));
        Assert.Equal(targetSlot, equipment.AdditionalItems[targetSlot].Slot);
    }

    [Fact]
    public void Equipment_instances_receive_the_requested_level_independently_of_the_template()
    {
        var template = new SlottedEquipmentTemplate("Shield", EquipmentSlot.Offhand);
        var factory = new EquipmentFactory();

        var first = Assert.IsType<SlottedEquipmentInstance>(factory.Create(template, 2));
        var second = Assert.IsType<SlottedEquipmentInstance>(factory.Create(template, 5));

        Assert.Equal(2, first.Level);
        Assert.Equal(5, second.Level);
        Assert.Equal(template.Name, first.Name);
        Assert.NotSame(first, second);
    }

    [Fact]
    public void Replacing_an_offhand_accessory_with_a_weapon_leaves_only_one_equipped_item()
    {
        var equipment = new Equipment();
        var shield = new SlottedEquipmentInstance("Shield", 1, EquipmentSlot.Offhand);
        var dagger = TestObjectMother.CreateWeapon("Dagger", 1) with { Slot = EquipmentSlot.Offhand };

        equipment.Equip(EquipmentSlot.Offhand, shield);
        Assert.Null(equipment.Offhand);
        Assert.Equal(shield, equipment.AdditionalItems[EquipmentSlot.Offhand]);

        equipment.Equip(EquipmentSlot.Offhand, dagger);
        Assert.Equal(dagger, equipment.Offhand);
        Assert.Empty(equipment.AdditionalItems);

        equipment.Equip(EquipmentSlot.Offhand, shield);
        Assert.Null(equipment.Offhand);
        Assert.Equal(shield, equipment.AdditionalItems[EquipmentSlot.Offhand]);
    }

    [Fact]
    public void Invalid_slot_assignments_do_not_modify_the_equipment()
    {
        var equipment = new Equipment();
        var crown = new SlottedEquipmentInstance("Crown", 3, EquipmentSlot.Head);
        var dagger = TestObjectMother.CreateWeapon("Dagger", 1) with { Slot = EquipmentSlot.Offhand };
        var armor = new ArmorInstance("Chainmail", 1, ArmorCategory.Medium);

        Assert.False(Equipment.CanEquip(EquipmentSlot.None, crown));
        Assert.False(Equipment.CanEquip(EquipmentSlot.MainHand, dagger));
        Assert.False(Equipment.CanEquip(EquipmentSlot.Neck, crown));
        Assert.False(Equipment.CanEquip(EquipmentSlot.Head, armor));
        Assert.Throws<ArgumentException>(() => equipment.Equip(EquipmentSlot.Neck, crown));
        Assert.Empty(equipment.AdditionalItems);
    }

    [Fact]
    public void Saved_monster_restores_generated_level_points_and_equipment_without_running_its_factory()
    {
        var config = TestObjectMother.CreateGameConfig();
        var world = TestObjectMother.CreateWorld(new SequenceRandomSource(1));
        var party = new GameParty("party-1", new TilePosition(0, 0));
        party.AddMember(TestObjectMother.CreateCreature("Hero"));

        var equipped = new Equipment();
        var weapon = new WeaponInstance("Spear", 1, WeaponSize.Medium, WeaponDamageCategory.Piercing);
        var armor = new ArmorInstance("Chainmail", 3, ArmorCategory.Medium);
        equipped.Equip(EquipmentSlot.MainHand, weapon);
        equipped.Equip(EquipmentSlot.Chest, armor);
        foreach (var slot in Enum.GetValues<EquipmentSlot>().Where(slot =>
                     slot is not (EquipmentSlot.None or EquipmentSlot.MainHand or EquipmentSlot.Chest or EquipmentSlot.Finger)))
        {
            var itemSlot = slot is EquipmentSlot.FingerLeft or EquipmentSlot.FingerRight ? EquipmentSlot.Finger : slot;
            var kind = slot == EquipmentSlot.Offhand ? EquipmentKind.Shield : EquipmentKind.Other;
            equipped.Equip(slot, new SlottedEquipmentInstance(slot.ToString(), 3, itemSlot, kind));
        }

        var monster = new Creature(
            "Guard",
            StatBlock<AttributeType>.Create(17, 5),
            StatBlock<SkillType>.Create(19, 5),
            StatBlock<PropertyType>.Create(0, 1),
            equipped,
            config.Life,
            level: 3);
        var application = new GameApplication(world, [party], config, (_, _) => monster);
        application.StartCombat(party.Id, new EncounterTemplate("guards", "Guards",
            [new CreatureTemplate("Guard", default)]));
        var json = JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch));
        var save = JsonSerializer.Deserialize<SaveData>(json)!;

        var restored = SaveRestorer.Restore(save, world, config, (_, _) => throw new InvalidOperationException("Unexpected monster reroll."));
        var restoredMonster = Assert.Single(restored.ActiveCombats[party.Id].Monsters);

        Assert.Equal(3, restoredMonster.Creature.Level);
        Assert.Equal(17, restoredMonster.Creature.Attributes[AttributeType.Strength].Points);
        Assert.Equal(19, restoredMonster.Creature.Skills[SkillType.Parry].Points);
        Assert.Equal(weapon, restoredMonster.Creature.Equipment.MainHand);
        Assert.Equal(armor, restoredMonster.Creature.Equipment.Chest);
        Assert.Equal(equipped.AdditionalItems.OrderBy(pair => pair.Key),
            restoredMonster.Creature.Equipment.AdditionalItems.OrderBy(pair => pair.Key));
        Assert.Null(restoredMonster.OffhandCooldown);
    }

    [Fact]
    public void Save_without_level_slot_or_additional_items_restores_legacy_defaults()
    {
        var scenario = ApplicationObjectMother.ApplicationWithMineActionQueued();
        var application = scenario.InputApplication;
        var snapshot = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var payload = JsonSerializer.SerializeToNode(snapshot)!;
        var hero = payload["Parties"]![0]!["Members"]![0]!.AsObject();
        var equipment = hero["Equipment"]!.AsObject();
        hero.Remove("Level");
        equipment.Remove("AdditionalItems");
        equipment["MainHand"]!.AsObject().Remove("Slot");

        var save = payload.Deserialize<SaveData>()!;
        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster);
        var creature = restored.Parties.Get("party-1").Leader!;

        Assert.Equal(1, creature.Level);
        Assert.Equal(EquipmentSlot.MainHand, creature.Equipment.MainHand!.Slot);
        Assert.Empty(creature.Equipment.AdditionalItems);
    }

    [Fact]
    public void Save_rejects_a_weapon_and_an_accessory_occupying_the_same_offhand()
    {
        var scenario = ApplicationObjectMother.ApplicationWithMineActionQueued();
        var application = scenario.InputApplication;
        var hero = application.Parties.Get("party-1").Leader!;
        hero.Equipment.Offhand = TestObjectMother.CreateWeapon("Dagger", 1);
        var payload = JsonSerializer.SerializeToNode(application.CreateSaveData(DateTimeOffset.UnixEpoch))!;
        var equipment = payload["Parties"]![0]!["Members"]![0]!["Equipment"]!.AsObject();
        equipment["AdditionalItems"] = JsonSerializer.SerializeToNode(
            new[] { new SlottedEquipmentInstance("Shield", 1, EquipmentSlot.Offhand) });

        var save = payload.Deserialize<SaveData>()!;

        Assert.Throws<InvalidOperationException>(() => SaveValidation.Validate(save));
    }
}
