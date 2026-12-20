using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Hero;

public sealed class ShieldTests
{
    private static SlottedEquipmentInstance Shield(ShieldSize size, int level = 1) =>
        new("Shield", level, EquipmentSlot.Offhand, EquipmentKind.Shield, ShieldSize: size);

    private static WeaponInstance Greatsword { get; } =
        new("Greatsword", 1, WeaponSize.Heavy, WeaponDamageCategory.Cutting, TwoHanded: true);

    private static WeaponInstance Sword { get; } = new("Sword", 1, WeaponSize.Medium, WeaponDamageCategory.Cutting);

    [Theory]
    [InlineData(ShieldSize.Light, 1, 0)]
    [InlineData(ShieldSize.Medium, 3, 5)]
    [InlineData(ShieldSize.Heavy, 5, 10)]
    public void The_size_of_the_shield_sets_its_parry_per_level_and_the_hit_its_bearer_loses(ShieldSize size, float parryPerLevel, float hitPenalty)
    {
        var stats = ShieldStats.For(size);

        Assert.Equal(parryPerLevel, stats.ParryPerLevel);
        Assert.Equal(hitPenalty, stats.HitPenalty);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData(ShieldSize.Light, 0)]
    [InlineData(ShieldSize.Medium, 5)]
    [InlineData(ShieldSize.Heavy, 10)]
    public void A_creature_loses_the_hit_of_the_shield_it_wears(ShieldSize? size, float penalty)
    {
        var creature = TestObjectMother.CreateCreature("Ayla");
        if (size is { } shieldSize)
        {
            creature.Equipment.Equip(EquipmentSlot.Offhand, Shield(shieldSize));
        }

        Assert.Equal(penalty, creature.ShieldHitPenalty);
    }

    [Fact]
    public void A_shield_cannot_be_worn_with_a_two_handed_weapon()
    {
        var equipment = new Equipment { MainHand = Greatsword };

        Assert.False(equipment.CanWear(EquipmentSlot.Offhand, Shield(ShieldSize.Light)));
        Assert.NotNull(equipment.WearBlockOf(Shield(ShieldSize.Heavy)));
    }

    [Fact]
    public void A_two_handed_weapon_cannot_be_wielded_with_a_shield()
    {
        var equipment = new Equipment { MainHand = Sword };
        equipment.Equip(EquipmentSlot.Offhand, Shield(ShieldSize.Medium));

        Assert.False(equipment.CanWear(EquipmentSlot.MainHand, Greatsword));
        Assert.True(equipment.CanWear(EquipmentSlot.MainHand, Sword));
    }

    [Fact]
    public void A_shield_goes_with_a_one_handed_weapon_and_a_two_handed_weapon_goes_without_a_shield()
    {
        var withSword = new Equipment { MainHand = Sword };
        var bare = new Equipment();

        Assert.True(withSword.CanWear(EquipmentSlot.Offhand, Shield(ShieldSize.Medium)));
        Assert.True(bare.CanWear(EquipmentSlot.MainHand, Greatsword));
        Assert.Null(bare.WearBlockOf(Greatsword));
    }

    [Fact]
    public void A_shield_does_not_change_the_counter_of_the_main_hand_weapon()
    {
        var creature = TestObjectMother.CreateCreature("Ayla");
        creature.Equipment.MainHand = Sword;
        var counterBefore = new Core.Combat.Combatant(creature).GetProperty(PropertyType.Counter);

        creature.Equipment.Equip(EquipmentSlot.Offhand, Shield(ShieldSize.Heavy, 4));

        Assert.Equal(counterBefore, new Core.Combat.Combatant(creature).GetProperty(PropertyType.Counter));
        Assert.Equal(Sword.Stats.CounterPotential, creature.Equipment.MainHand.Stats.CounterPotential);
    }
}
