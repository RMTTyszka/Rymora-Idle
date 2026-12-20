using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Hero;

/// <summary>The default per-level amounts are 1 for every bonus, except 2 and 10 for the weapon's attack damage, which its size's damage multiplier then multiplies.</summary>
public sealed class ItemLevelBonusTests
{
    private static readonly ItemLevelBonusRules Rules = ItemLevelBonusRules.Default;

    private static IReadOnlyList<(PropertyType Property, float Amount)> PropertiesOf(EquipmentSlot slot, IEquipmentInstance item) =>
        Rules.BonusesOf(slot, item).OfType<PropertyBonus>().Select(bonus => (bonus.Property, bonus.Amount)).ToArray();

    private static SlottedEquipmentInstance Piece(EquipmentSlot slot, int level, EquipmentKind kind = EquipmentKind.Other) =>
        new("Piece", level, slot, kind);

    private static SlottedEquipmentInstance Shield(ShieldSize size, int level) =>
        new("Shield", level, EquipmentSlot.Offhand, EquipmentKind.Shield, ShieldSize: size);

    private static WeaponInstance Sword(int level, WeaponSize size = WeaponSize.Medium) =>
        new("Sword", level, size, WeaponDamageCategory.Cutting);

    [Theory]
    [InlineData(EquipmentSlot.Head, PropertyType.PowerDefense)]
    [InlineData(EquipmentSlot.Neck, PropertyType.SpiritPoints)]
    [InlineData(EquipmentSlot.FingerLeft, PropertyType.SpecialPower)]
    [InlineData(EquipmentSlot.FingerRight, PropertyType.SpecialPower)]
    [InlineData(EquipmentSlot.Waist, PropertyType.Resiliense)]
    [InlineData(EquipmentSlot.Wrist, PropertyType.Critical)]
    [InlineData(EquipmentSlot.Feet, PropertyType.AttackSpeed)]
    public void A_worn_piece_gives_its_slot_property_for_each_level_above_the_first(EquipmentSlot slot, PropertyType property)
    {
        Assert.Equal([(property, 3f)], PropertiesOf(slot, Piece(slot, level: 4)));
    }

    [Theory]
    [InlineData(EquipmentSlot.MainHand)]
    [InlineData(EquipmentSlot.Chest)]
    [InlineData(EquipmentSlot.Offhand)]
    [InlineData(EquipmentSlot.Head)]
    [InlineData(EquipmentSlot.Neck)]
    [InlineData(EquipmentSlot.FingerLeft)]
    [InlineData(EquipmentSlot.Waist)]
    [InlineData(EquipmentSlot.Wrist)]
    [InlineData(EquipmentSlot.Feet)]
    public void A_level_one_item_gives_nothing(EquipmentSlot slot)
    {
        IEquipmentInstance item = slot switch
        {
            EquipmentSlot.MainHand => Sword(1),
            EquipmentSlot.Chest => new ArmorInstance("Armor", 1, ArmorCategory.Light),
            _ => Piece(slot, 1)
        };

        Assert.Empty(Rules.BonusesOf(slot, item));
    }

    [Fact]
    public void The_main_hand_weapon_gives_hit_and_both_attack_damage_amounts_but_its_own_speed_but_no_critical_or_power_damage()
    {
        Assert.Equal([(PropertyType.AttackSpeed, 2f), (PropertyType.Hit, 2f), (PropertyType.AttackDamage, 48f)], PropertiesOf(EquipmentSlot.MainHand, Sword(3)));
    }

    [Theory]
    [InlineData(WeaponSize.Light, 36)]
    [InlineData(WeaponSize.Medium, 72)]
    [InlineData(WeaponSize.Heavy, 108)]
    public void The_attack_damage_of_a_weapon_level_is_multiplied_by_the_damage_multiplier_of_its_size(WeaponSize size, float expected)
    {
        Assert.Equal(expected, Rules.WeaponBonus(Sword(4, size), PropertyType.AttackDamage));
    }

    [Fact]
    public void The_hit_and_attack_speed_of_a_weapon_level_do_not_depend_on_its_size()
    {
        Assert.Equal(Rules.WeaponBonus(Sword(4, WeaponSize.Light), PropertyType.Hit), Rules.WeaponBonus(Sword(4, WeaponSize.Heavy), PropertyType.Hit));
        Assert.Equal(Rules.WeaponBonus(Sword(4, WeaponSize.Light), PropertyType.AttackSpeed), Rules.WeaponBonus(Sword(4, WeaponSize.Heavy), PropertyType.AttackSpeed));
    }

    [Fact]
    public void The_two_attack_damage_amounts_are_configured_apart()
    {
        var rules = new ItemLevelBonusRules(ItemLevelBonusConfig.Default with
        {
            WeaponAttackDamagePerLevel = 3, WeaponExtraAttackDamagePerLevel = 5
        });

        var bonus = Assert.Single(rules.BonusesOf(EquipmentSlot.MainHand, Sword(3)), entry => entry is PropertyBonus { Property: PropertyType.AttackDamage });

        Assert.Equal(32, bonus.Amount);
    }

    [Fact]
    public void An_offhand_weapon_gives_the_same_hit_attack_damage_and_speed_as_a_main_hand_weapon()
    {
        Assert.Equal([(PropertyType.AttackSpeed, 4f), (PropertyType.Hit, 4f), (PropertyType.AttackDamage, 96f)], PropertiesOf(EquipmentSlot.Offhand, Sword(5)));
    }

    [Fact]
    public void The_bonus_of_a_weapon_is_the_one_of_its_own_level_for_its_own_attacks_only()
    {
        Assert.Equal(2, Rules.WeaponBonus(Sword(3), PropertyType.Hit));
        Assert.Equal(48, Rules.WeaponBonus(Sword(3), PropertyType.AttackDamage));
        Assert.Equal(0, Rules.WeaponBonus(Sword(3), PropertyType.Critical));
        Assert.Equal(0, Rules.WeaponBonus(Sword(1), PropertyType.Hit));
    }

    [Fact]
    public void The_bonuses_of_the_weapons_are_not_global_properties()
    {
        var creature = TestObjectMother.CreateCreature("Ayla");
        creature.Equipment.MainHand = Sword(5);
        creature.Equipment.Offhand = Sword(5) with { Slot = EquipmentSlot.Offhand };

        var combatant = new Core.Combat.Combatant(creature);

        Assert.Equal(creature.Properties[PropertyType.Hit].GetValue(), combatant.GetProperty(PropertyType.Hit));
        Assert.Equal(creature.Properties[PropertyType.AttackDamage].GetValue(), combatant.GetProperty(PropertyType.AttackDamage));
        Assert.Equal(0, creature.EquipmentBonus(PropertyType.Hit));
    }

    [Theory]
    [InlineData(ShieldSize.Light, 1, 1)]
    [InlineData(ShieldSize.Medium, 1, 3)]
    [InlineData(ShieldSize.Heavy, 1, 5)]
    [InlineData(ShieldSize.Light, 4, 4)]
    [InlineData(ShieldSize.Medium, 4, 12)]
    [InlineData(ShieldSize.Heavy, 4, 20)]
    public void A_shield_gives_the_parry_of_its_size_times_its_level(ShieldSize size, int level, float parry)
    {
        var bonus = Assert.Single(Rules.BonusesOf(EquipmentSlot.Offhand, Shield(size, level)));

        Assert.Equal(new SkillLevelBonus(SkillType.Parry, parry), bonus);
    }

    [Fact]
    public void A_shield_without_a_size_gives_nothing()
    {
        Assert.Empty(Rules.BonusesOf(EquipmentSlot.Offhand, Piece(EquipmentSlot.Offhand, 4, EquipmentKind.Shield)));
    }

    [Fact]
    public void A_catalyst_gives_special_hit()
    {
        Assert.Equal([(PropertyType.SpecialHit, 3f)],
            PropertiesOf(EquipmentSlot.Offhand, Piece(EquipmentSlot.Offhand, 4, EquipmentKind.Catalyst)));
    }

    [Fact]
    public void Gloves_give_special_hit_to_the_character_like_any_other_slot_bonus()
    {
        var creature = TestObjectMother.CreateCreature("Ayla");
        var before = new Combatant(creature).GetProperty(PropertyType.SpecialHit);

        creature.Equipment.Equip(EquipmentSlot.Hand, Piece(EquipmentSlot.Hand, 4));

        Assert.Equal(before + 3, new Combatant(creature).GetProperty(PropertyType.SpecialHit));
    }

    [Fact]
    public void A_catalyst_and_a_shield_are_item_stats_that_never_enter_the_character_properties()
    {
        var creature = TestObjectMother.CreateCreature("Ayla");
        var combatant = new Combatant(creature);
        var before = combatant.GetProperty(PropertyType.SpecialHit);

        creature.Equipment.Equip(EquipmentSlot.Offhand, Piece(EquipmentSlot.Offhand, 4, EquipmentKind.Catalyst));

        Assert.Equal(before, combatant.GetProperty(PropertyType.SpecialHit));
        Assert.Equal(0, creature.EquipmentBonus(PropertyType.SpecialHit));
        Assert.Equal(3, creature.OffhandBonus(PropertyType.SpecialHit));

        creature.Equipment.Equip(EquipmentSlot.Offhand, Shield(ShieldSize.Light, 4));

        Assert.Equal(0, creature.OffhandBonus(PropertyType.SpecialHit));
        Assert.Equal(4, creature.OffhandSkillLevels(SkillType.Parry));
    }

    [Fact]
    public void Another_kind_of_offhand_gives_nothing()
    {
        Assert.Empty(Rules.BonusesOf(EquipmentSlot.Offhand, Piece(EquipmentSlot.Offhand, 4)));
    }

    [Fact]
    public void Chest_armor_gives_flat_evasion_per_level()
    {
        Assert.Equal([(PropertyType.Evasion, 4f)], PropertiesOf(EquipmentSlot.Chest, new ArmorInstance("Armor", 5, ArmorCategory.Medium)));
    }

    [Theory]
    [InlineData(ArmorCategory.Light, 1, 3)]
    [InlineData(ArmorCategory.Medium, 4, 20)]
    [InlineData(ArmorCategory.Heavy, 3, 42)]
    public void Armor_protection_is_the_one_of_its_category_times_its_level(ArmorCategory category, int level, float protection)
    {
        Assert.Equal(protection, new ArmorInstance("Armor", level, category).Protection);
    }

    [Theory]
    [InlineData(WeaponSize.Light, 5, 0)]
    [InlineData(WeaponSize.Medium, 4, 1)]
    [InlineData(WeaponSize.Heavy, 3, 8)]
    public void Weapon_penetration_is_the_one_of_its_size_whatever_its_level(WeaponSize size, int level, float penetration)
    {
        Assert.Equal(penetration, Sword(level, size).Penetration);
    }

    [Fact]
    public void Both_rings_give_power_damage_and_add_up()
    {
        var creature = TestObjectMother.CreateCreature("Ayla");
        creature.Equipment.Equip(EquipmentSlot.FingerLeft, Piece(EquipmentSlot.Finger, 3));
        creature.Equipment.Equip(EquipmentSlot.FingerRight, Piece(EquipmentSlot.Finger, 5));

        Assert.Equal(6, creature.EquipmentBonus(PropertyType.SpecialPower));
    }

    [Fact]
    public void Equipment_bonuses_add_to_the_property_of_the_creature()
    {
        var creature = TestObjectMother.CreateCreature("Ayla");
        creature.Properties[PropertyType.Critical].AddPoints(2);
        creature.Equipment.Equip(EquipmentSlot.Wrist, Piece(EquipmentSlot.Wrist, 4));

        Assert.Equal(5, new Core.Combat.Combatant(creature).GetProperty(PropertyType.Critical));
    }

    [Fact]
    public void A_neck_item_raises_the_maximum_spirit_points_but_not_the_current_ones()
    {
        var creature = TestObjectMother.CreateCreature("Ayla");
        var maximum = creature.MaxSpiritPoints;

        creature.Equipment.Equip(EquipmentSlot.Neck, Piece(EquipmentSlot.Neck, 4));

        Assert.Equal(maximum + 3, creature.MaxSpiritPoints);
        Assert.Equal(maximum, creature.SpiritPoints);
    }

    [Fact]
    public void A_shield_adds_levels_to_parry_only_while_it_is_worn()
    {
        var creature = TestObjectMother.CreateCreature("Ayla");
        creature.Equipment.Equip(EquipmentSlot.Offhand, Shield(ShieldSize.Medium, 4));

        Assert.Equal(12, creature.OffhandSkillLevels(SkillType.Parry));
        Assert.Equal(0, creature.OffhandSkillLevels(SkillType.Tactics));
    }

    [Fact]
    public void The_config_of_the_game_gives_each_amount()
    {
        var rules = new ItemLevelBonusRules(ItemLevelBonusConfig.Default with { WristCriticalPerLevel = 2.5f });

        Assert.Equal(new PropertyBonus(PropertyType.Critical, 5), Assert.Single(rules.BonusesOf(EquipmentSlot.Wrist, Piece(EquipmentSlot.Wrist, 3))));
    }
}
