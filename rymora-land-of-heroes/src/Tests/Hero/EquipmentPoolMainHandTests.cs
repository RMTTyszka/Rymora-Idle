using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Tests.Hero;

public sealed class EquipmentPoolMainHandTests
{
    private static readonly WeaponTemplate Longsword = new("Longsword", WeaponSize.Medium, WeaponDamageCategory.Cutting, Id: "longsword");
    private static readonly WeaponTemplate Maul = new("Maul", WeaponSize.Heavy, WeaponDamageCategory.Smashing, Id: "maul");
    private static readonly MaterialItem Iron = new("Iron", 1, 1, "iron");

    [Fact]
    public void The_chosen_weapon_replaces_the_main_hand_and_is_made_of_the_standard_material()
    {
        var pool = new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
        {
            [EquipmentSlot.MainHand] = [Longsword]
        }, _ => Iron);

        var equipment = pool.WithMainHand(Maul).CreateEquipment(new SequenceRandomSource(), 1);

        var weapon = Assert.IsType<WeaponInstance>(equipment.MainHand);
        Assert.Equal("Maul", weapon.Name);
        Assert.Equal("Iron", weapon.Material);
    }

    [Fact]
    public void The_other_slots_are_kept()
    {
        var ring = new SlottedEquipmentTemplate("Ring", EquipmentSlot.FingerLeft);
        var pool = new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
        {
            [EquipmentSlot.MainHand] = [Longsword],
            [EquipmentSlot.FingerLeft] = [ring]
        });

        var equipment = pool.WithMainHand(Maul).CreateEquipment(new SequenceRandomSource(), 1);

        Assert.Equal("Ring", equipment.AdditionalItems[EquipmentSlot.FingerLeft].Name);
    }

    [Fact]
    public void A_pool_without_a_main_hand_gets_the_chosen_weapon()
    {
        var pool = new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>());

        var equipment = pool.WithMainHand(Maul).CreateEquipment(new SequenceRandomSource(), 1);

        Assert.Equal("Maul", equipment.MainHand!.Name);
    }

    [Fact]
    public void The_original_pool_is_unchanged()
    {
        var pool = new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
        {
            [EquipmentSlot.MainHand] = [Longsword]
        });

        pool.WithMainHand(Maul);

        Assert.Equal("Longsword", pool.CreateEquipment(new SequenceRandomSource(), 1).MainHand!.Name);
    }
}
