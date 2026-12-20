using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Hero;

public sealed class EquipmentPoolNaturalGearTests
{
    private static readonly EquipmentSlot[] PieceSlots =
    [
        EquipmentSlot.Offhand, EquipmentSlot.Head, EquipmentSlot.Neck, EquipmentSlot.Wrist, EquipmentSlot.Hand,
        EquipmentSlot.FingerLeft, EquipmentSlot.FingerRight, EquipmentSlot.Waist, EquipmentSlot.Feet
    ];

    private static EquipmentPool Pool(params (EquipmentSlot Slot, NaturalGear Gear)[] natural) =>
        new(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>(),
            naturalGear: natural.ToDictionary(entry => entry.Slot, entry => entry.Gear));

    [Theory]
    [MemberData(nameof(PieceSlotData))]
    public void A_natural_piece_is_instanced_at_the_monster_level_in_its_slot_without_stats_or_weight(EquipmentSlot slot)
    {
        var equipment = Pool((slot, new NaturalPiece())).CreateEquipment(new SequenceRandomSource(), 4);

        var piece = equipment.AdditionalItems[slot];
        Assert.Equal(4, piece.Level);
        Assert.Equal(slot, piece.Slot);
        Assert.Equal(EquipmentKind.Other, piece.Kind);
        Assert.Equal(0, piece.Weight);
        Assert.Equal(0, equipment.TotalWeight);
    }

    [Fact]
    public void Every_slot_can_be_natural_at_once()
    {
        var pool = Pool(
            (EquipmentSlot.MainHand, new NaturalWeapon(WeaponSize.Light, WeaponDamageCategory.Cutting)),
            (EquipmentSlot.Chest, new NaturalArmor(ArmorCategory.Light)),
            (EquipmentSlot.Offhand, new NaturalPiece()),
            (EquipmentSlot.Head, new NaturalPiece()),
            (EquipmentSlot.Feet, new NaturalPiece()));

        var equipment = pool.CreateEquipment(new SequenceRandomSource(), 2);

        Assert.NotNull(equipment.MainHand);
        Assert.NotNull(equipment.Chest);
        Assert.Equal(3, equipment.AdditionalItems.Count);
    }

    [Fact]
    public void A_natural_offhand_can_be_a_weapon_with_its_own_size_and_damage_type()
    {
        var equipment = Pool((EquipmentSlot.Offhand, new NaturalWeapon(WeaponSize.Heavy, WeaponDamageCategory.Smashing)))
            .CreateEquipment(new SequenceRandomSource(), 3);

        Assert.Null(equipment.MainHand);
        Assert.Equal(3, equipment.Offhand!.Level);
        Assert.Equal(WeaponSize.Heavy, equipment.Offhand.Size);
        Assert.Equal(WeaponDamageCategory.Smashing, equipment.Offhand.DamageCategory);
        Assert.Equal(WeaponStats.For(WeaponSize.Heavy), equipment.Offhand.Stats);
    }

    [Fact]
    public void A_natural_offhand_can_be_a_shield()
    {
        var equipment = Pool((EquipmentSlot.Offhand, new NaturalShield(ShieldSize.Medium))).CreateEquipment(new SequenceRandomSource(), 5);

        var shield = equipment.AdditionalItems[EquipmentSlot.Offhand];
        Assert.Equal(EquipmentKind.Shield, shield.Kind);
        Assert.Equal(ShieldSize.Medium, shield.ShieldSize);
        Assert.Equal(15, shield.ParryLevels);
        Assert.Equal(5, shield.Level);
        Assert.Null(equipment.Offhand);
    }

    [Fact]
    public void A_natural_shield_whose_size_is_not_chosen_has_no_stats()
    {
        var equipment = Pool((EquipmentSlot.Offhand, new NaturalShield())).CreateEquipment(new SequenceRandomSource(), 5);

        var shield = equipment.AdditionalItems[EquipmentSlot.Offhand];
        Assert.Null(shield.Shield);
        Assert.Equal(0, shield.ParryLevels);
    }

    [Fact]
    public void A_natural_shield_cannot_come_with_a_two_handed_weapon()
    {
        var club = new WeaponTemplate("Greatclub", WeaponSize.Heavy, WeaponDamageCategory.Smashing, TwoHanded: true);
        var candidates = new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>> { [EquipmentSlot.MainHand] = [club] };

        Assert.Throws<ArgumentException>(() => new EquipmentPool(candidates,
            naturalGear: new Dictionary<EquipmentSlot, NaturalGear> { [EquipmentSlot.Offhand] = new NaturalShield(ShieldSize.Heavy) }));
    }

    [Fact]
    public void A_natural_main_hand_and_offhand_weapon_coexist()
    {
        var equipment = Pool(
            (EquipmentSlot.MainHand, new NaturalWeapon(WeaponSize.Medium, WeaponDamageCategory.Cutting)),
            (EquipmentSlot.Offhand, new NaturalWeapon(WeaponSize.Light, WeaponDamageCategory.Piercing)))
            .CreateEquipment(new SequenceRandomSource(), 1);

        Assert.Equal(WeaponDamageCategory.Cutting, equipment.MainHand!.DamageCategory);
        Assert.Equal(WeaponDamageCategory.Piercing, equipment.Offhand!.DamageCategory);
    }

    [Theory]
    [InlineData(EquipmentSlot.Head)]
    [InlineData(EquipmentSlot.Feet)]
    [InlineData(EquipmentSlot.FingerLeft)]
    public void A_slot_with_real_equipment_cannot_also_be_natural(EquipmentSlot slot)
    {
        var item = new SlottedEquipmentTemplate("Item", slot);
        var candidates = new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>> { [slot] = [item] };

        Assert.Throws<ArgumentException>(() => new EquipmentPool(candidates,
            naturalGear: new Dictionary<EquipmentSlot, NaturalGear> { [slot] = new NaturalPiece() }));
    }

    [Fact]
    public void Natural_gear_only_fills_the_slots_its_kind_allows()
    {
        Assert.Throws<ArgumentException>(() => Pool((EquipmentSlot.Head, new NaturalWeapon(WeaponSize.Light, WeaponDamageCategory.Cutting))));
        Assert.Throws<ArgumentException>(() => Pool((EquipmentSlot.Offhand, new NaturalArmor(ArmorCategory.Light))));
        Assert.Throws<ArgumentException>(() => Pool((EquipmentSlot.MainHand, new NaturalShield())));
        Assert.Throws<ArgumentException>(() => Pool((EquipmentSlot.MainHand, new NaturalPiece())));
        Assert.Throws<ArgumentException>(() => Pool((EquipmentSlot.Chest, new NaturalPiece())));
        Assert.Throws<ArgumentException>(() => Pool((EquipmentSlot.Head, new NaturalShield())));
        Assert.Throws<ArgumentException>(() => Pool((EquipmentSlot.Extra, new NaturalPiece())));
        Assert.Throws<ArgumentException>(() => Pool((EquipmentSlot.None, new NaturalPiece())));
    }

    [Fact]
    public void A_chosen_main_hand_weapon_replaces_only_the_natural_main_hand()
    {
        var sword = TestObjectMother.CreateWeapon("Sword", 1);
        var pool = Pool(
            (EquipmentSlot.MainHand, new NaturalWeapon(WeaponSize.Light, WeaponDamageCategory.Cutting)),
            (EquipmentSlot.Head, new NaturalPiece()));

        var equipment = pool.WithMainHand(sword).CreateEquipment(new SequenceRandomSource(), 1);

        Assert.Equal("Sword", equipment.MainHand!.Name);
        Assert.True(equipment.AdditionalItems.ContainsKey(EquipmentSlot.Head));
    }

    public static TheoryData<EquipmentSlot> PieceSlotData() => new(PieceSlots);
}
