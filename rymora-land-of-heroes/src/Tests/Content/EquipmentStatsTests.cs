using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Tests.Content;

public sealed class EquipmentStatsTests
{
    public static TheoryData<WeaponSize, WeaponStats> WeaponSizes => new()
    {
        { WeaponSize.Light, new WeaponStats(AttackSpeed: 5, BaseDamage: 13, DamageMultiplier: 1, HitModifier: 0, Penetration: 0, CounterPotential: 15) },
        { WeaponSize.Medium, new WeaponStats(AttackSpeed: 10, BaseDamage: 13, DamageMultiplier: 2, HitModifier: 0, Penetration: 1, CounterPotential: 10) },
        { WeaponSize.Heavy, new WeaponStats(AttackSpeed: 13, BaseDamage: 13, DamageMultiplier: 3, HitModifier: 10, Penetration: 8, CounterPotential: 5) }
    };

    public static TheoryData<ArmorCategory, ArmorStats> ArmorCategories => new()
    {
        { ArmorCategory.Light, new ArmorStats(Protection: 3, Evasion: 10) },
        { ArmorCategory.Medium, new ArmorStats(Protection: 5, Evasion: 5) },
        { ArmorCategory.Heavy, new ArmorStats(Protection: 14, Evasion: 0) }
    };

    [Theory]
    [MemberData(nameof(WeaponSizes))]
    public void A_weapon_takes_every_combat_number_from_its_size(WeaponSize size, WeaponStats expected)
    {
        var weapon = new WeaponTemplate("Weapon", size, WeaponDamageCategory.Cutting);

        Assert.Equal(expected, weapon.Stats);
    }

    [Fact]
    public void Changing_the_size_of_a_weapon_changes_its_combat_numbers()
    {
        var weapon = new WeaponTemplate("Weapon", WeaponSize.Light, WeaponDamageCategory.Cutting);

        Assert.Equal(WeaponStats.For(WeaponSize.Heavy), (weapon with { Size = WeaponSize.Heavy }).Stats);
    }

    [Fact]
    public void An_instantiated_weapon_keeps_the_numbers_of_its_size_at_any_level()
    {
        var template = new WeaponTemplate("Weapon", WeaponSize.Medium, WeaponDamageCategory.Piercing);

        var instance = new EquipmentFactory().Create(template, 4);

        Assert.Equal(WeaponStats.For(WeaponSize.Medium), Assert.IsType<WeaponInstance>(instance).Stats);
    }

    [Theory]
    [MemberData(nameof(ArmorCategories))]
    public void An_armor_takes_protection_and_evasion_from_its_category(ArmorCategory category, ArmorStats expected)
    {
        var armor = new EquipmentFactory().Create(new ArmorTemplate("Armor", category), 2);

        Assert.Equal(expected, Assert.IsType<ArmorInstance>(armor).Stats);
    }
}
