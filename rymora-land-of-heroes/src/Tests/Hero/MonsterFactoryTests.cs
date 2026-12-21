using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Loot;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Hero;

public sealed class MonsterFactoryTests
{
    /// <summary>A roll past every magic level chance, so every monster item is level 1.</summary>
    private const int NoMagicRoll = 10_000;

    /// <summary>A roll that gives an item of the monster's own level.</summary>
    private const int SameLevelRoll = 500;

    private static readonly MonsterArchetype Combatant = new("combatant-id", "Combatant");

    [Fact]
    public void Monster_archetype_belongs_to_its_template()
    {
        var mage = new MonsterArchetype("mage-id", "Mage");

        var template = new MonsterTemplate("Mage", mage, new LifeConfig(100, 10), default, ArmedPool());

        Assert.Same(mage, template.Archetype);
    }

    [Fact]
    public void A_monster_keeps_the_archetype_id_of_its_template()
    {
        var template = new MonsterTemplate("Mage", new MonsterArchetype("mage-id", "Mage"), new LifeConfig(100, 10), default, ArmedPool());
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new FixedRandomSource(NoMagicRoll));

        Assert.Equal("mage-id", factory.Create(template, 1, new RollRange(5, 5)).ArchetypeId);
    }

    [Fact]
    public void Race_is_optional_and_belongs_to_its_template()
    {
        var goblin = new Race("goblin-id", "Goblin");

        var raceless = new MonsterTemplate("Bandit", Combatant, new LifeConfig(100, 10), default, ArmedPool());
        var goblinWarrior = new MonsterTemplate("Goblin Warrior", Combatant, new LifeConfig(100, 10), default, ArmedPool(), race: goblin);

        Assert.Null(raceless.Race);
        Assert.Same(goblin, goblinWarrior.Race);
    }

    [Fact]
    public void Race_attribute_points_are_added_to_the_monster_attribute_points_including_penalties()
    {
        var goblin = new Race("goblin-id", "Goblin",
            new Dictionary<AttributeType, float> { [AttributeType.Agility] = 3, [AttributeType.Strength] = -2, [AttributeType.Wisdom] = -5 });
        var template = new MonsterTemplate("Goblin Hunter", Combatant, new LifeConfig(100, 10), default, ArmedPool(),
            new Dictionary<AttributeType, float> { [AttributeType.Agility] = 1 }, race: goblin);
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new FixedRandomSource(NoMagicRoll));

        var monster = factory.Create(template, 1, new RollRange(5, 5));

        Assert.Equal(9, monster.Attributes[AttributeType.Agility].Points);
        Assert.Equal(3, monster.Attributes[AttributeType.Strength].Points);
        Assert.Equal(1, monster.Attributes[AttributeType.Wisdom].Points);
        Assert.Equal(5, monster.Attributes[AttributeType.Vitality].Points);
    }

    [Fact]
    public void Archetype_skill_points_are_added_to_the_monster_skill_points_including_negative_amounts()
    {
        var caster = new MonsterArchetype("caster-id", "Caster",
            new Dictionary<SkillType, float> { [SkillType.Magery] = 6, [SkillType.Wrestling] = -3, [SkillType.Mining] = 1 });
        var template = new MonsterTemplate("Shaman", caster, new LifeConfig(100, 10), default, ArmedPool(),
            skillBonuses: new Dictionary<SkillType, float> { [SkillType.Mining] = 2 });
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new FixedRandomSource(NoMagicRoll));

        var monster = factory.Create(template, 1, new RollRange(5, 5));

        Assert.Equal(11, monster.Skills[SkillType.Magery].Points);
        Assert.Equal(2, monster.Skills[SkillType.Wrestling].Points);
        Assert.Equal(8, monster.Skills[SkillType.Mining].Points);
        Assert.Equal(5, monster.Skills[SkillType.Archery].Points);
    }

    [Fact]
    public void Negative_attribute_points_are_subtracted_from_the_rolled_points()
    {
        var template = new MonsterTemplate("Weakling", Combatant, new LifeConfig(100, 10), default, ArmedPool(),
            new Dictionary<AttributeType, float> { [AttributeType.Strength] = -2 });
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new FixedRandomSource(NoMagicRoll));

        var monster = factory.Create(template, 1, new RollRange(5, 5));

        Assert.Equal(3, monster.Attributes[AttributeType.Strength].Points);
        Assert.Equal(5, monster.Attributes[AttributeType.Agility].Points);
    }

    [Fact]
    public void Attribute_points_never_drop_below_one_while_skill_points_can_go_below_zero()
    {
        var clumsy = new MonsterArchetype("clumsy-id", "Clumsy", new Dictionary<SkillType, float> { [SkillType.Parry] = -9 });
        var template = new MonsterTemplate("Weakling", clumsy, new LifeConfig(100, 10), default, ArmedPool(),
            new Dictionary<AttributeType, float> { [AttributeType.Strength] = -9, [AttributeType.Vitality] = -9 });
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new FixedRandomSource(NoMagicRoll));

        var monster = factory.Create(template, 1, new RollRange(5, 5));

        Assert.Equal(1, monster.Attributes[AttributeType.Strength].Points);
        Assert.Equal(1, monster.Attributes[AttributeType.Vitality].Points);
        Assert.Equal(-4, monster.Skills[SkillType.Parry].Points);
        Assert.Equal(102, monster.MaxLife);
    }

    [Fact]
    public void Explicit_ranges_are_used_and_unconfigured_levels_inherit_the_level_base()
    {
        var progression = new MonsterStatProgression(5, new Dictionary<int, RollRange> { [2] = new(7, 13) });

        Assert.Equal(new RollRange(5, 5), progression.GetRange(1));
        Assert.Equal(new RollRange(7, 13), progression.GetRange(2));
        Assert.Equal(new RollRange(15, 15), progression.GetRange(3));
    }

    [Fact]
    public void Generates_each_stat_in_points_and_applies_template_bonuses_before_calculating_life()
    {
        var random = new SequenceRandomSource(
            [7, 13, 10, 8, 9, 11, .. Enumerable.Repeat(13, Enum.GetValues<SkillType>().Length), SameLevelRoll]);
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, random);
        var template = new MonsterTemplate("Monster", Combatant, new LifeConfig(100, 10), new SpriteReference("monster"),
            ArmedPool(), new Dictionary<AttributeType, float> { [AttributeType.Strength] = 4, [AttributeType.Vitality] = 5 },
            new Dictionary<SkillType, float> { [SkillType.Mining] = 2 });

        var monster = factory.Create(template, 2, new RollRange(7, 13));

        Assert.Equal(2, monster.Level);
        Assert.Equal(2, monster.Equipment.MainHand!.Level);
        Assert.Equal(11, monster.Attributes[AttributeType.Strength].Points);
        Assert.Equal(13, monster.Attributes[AttributeType.Agility].Points);
        Assert.Equal(15, monster.Attributes[AttributeType.Vitality].Points);
        Assert.Equal(15, monster.Skills[SkillType.Mining].Points);
        Assert.Equal(13, monster.Skills[SkillType.Archery].Points);
        Assert.Equal(130, monster.Life);
        Assert.Equal(monster.MaxLife, monster.Life);
    }

    [Fact]
    public void Equipment_for_each_slot_gets_its_own_magic_level_against_the_monster_level()
    {
        var pool = new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
        {
            [EquipmentSlot.MainHand] = [TestObjectMother.CreateWeapon("Sword", 1)],
            [EquipmentSlot.Chest] = [new ArmorTemplate("Armor", ArmorCategory.Light)],
            [EquipmentSlot.Head] = [new SlottedEquipmentTemplate("Helmet", EquipmentSlot.Head)]
        });
        var template = new MonsterTemplate("Guard", Combatant, new LifeConfig(100, 10), default, pool);
        // One roll per slot, in slot order: main hand, head, chest.
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new SequenceRandomSource(1, 301, NoMagicRoll));

        var monster = factory.Create(template, 4, new RollRange(5, 5));

        Assert.Equal(6, monster.Equipment.MainHand!.Level);
        Assert.Equal(4, monster.Equipment.AdditionalItems[EquipmentSlot.Head].Level);
        Assert.Equal(1, monster.Equipment.Chest!.Level);
    }

    [Fact]
    public void The_same_template_can_create_monsters_at_different_location_levels()
    {
        var template = new MonsterTemplate("Guard", Combatant, new LifeConfig(100, 10), default, ArmedPool());
        var progression = new MonsterStatProgression(5, new Dictionary<int, RollRange> { [2] = new(7, 13) });
        var statRolls = Enumerable.Repeat(7, Enum.GetValues<AttributeType>().Length + Enum.GetValues<SkillType>().Length);
        var random = new SequenceRandomSource([SameLevelRoll, .. statRolls, SameLevelRoll]);
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, random);

        var first = factory.Create(template, 1, progression.GetRange(1));
        var second = factory.Create(template, 2, progression.GetRange(2));

        Assert.Equal(5, first.Attributes[AttributeType.Strength].Points);
        Assert.Equal(7, second.Attributes[AttributeType.Strength].Points);
        Assert.Equal(1, first.Equipment.MainHand!.Level);
        Assert.Equal(2, second.Equipment.MainHand!.Level);
    }

    [Fact]
    public void Picks_one_compatible_item_per_populated_slot_for_each_new_instance()
    {
        var sword = TestObjectMother.CreateWeapon("Sword", 3);
        var axe = TestObjectMother.CreateWeapon("Axe", 4);
        var bronzeRing = new SlottedEquipmentTemplate("Bronze ring", EquipmentSlot.FingerLeft);
        var silverRing = new SlottedEquipmentTemplate("Silver ring", EquipmentSlot.FingerLeft);
        var pool = new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
        {
            [EquipmentSlot.FingerLeft] = [bronzeRing, silverRing],
            [EquipmentSlot.MainHand] = [sword, axe],
            [EquipmentSlot.Feet] = []
        });
        var random = new SequenceRandomSource(1, 0, 0, 1);

        var first = pool.CreateEquipment(random, 1);
        var second = pool.CreateEquipment(random, 1);

        Assert.Equal(axe, first.MainHand);
        Assert.Equal(bronzeRing.Name, first.AdditionalItems[EquipmentSlot.FingerLeft].Name);
        Assert.Equal(sword, second.MainHand);
        Assert.Equal(silverRing.Name, second.AdditionalItems[EquipmentSlot.FingerLeft].Name);
        Assert.DoesNotContain(EquipmentSlot.Feet, second.AdditionalItems.Keys);
    }

    [Fact]
    public void A_ring_template_can_be_selected_for_both_monster_equipment_positions()
    {
        var ring = new SlottedEquipmentTemplate("Ring", EquipmentSlot.Finger);
        var pool = new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
        {
            [EquipmentSlot.FingerLeft] = [ring],
            [EquipmentSlot.FingerRight] = [ring]
        });

        var equipment = pool.CreateEquipment(new SequenceRandomSource(), 4);

        Assert.Equal("Ring", equipment.AdditionalItems[EquipmentSlot.FingerLeft].Name);
        Assert.Equal("Ring", equipment.AdditionalItems[EquipmentSlot.FingerRight].Name);
        Assert.Equal(EquipmentSlot.FingerLeft, equipment.AdditionalItems[EquipmentSlot.FingerLeft].Slot);
        Assert.Equal(EquipmentSlot.FingerRight, equipment.AdditionalItems[EquipmentSlot.FingerRight].Slot);
        Assert.NotSame(equipment.AdditionalItems[EquipmentSlot.FingerLeft], equipment.AdditionalItems[EquipmentSlot.FingerRight]);
    }

    [Fact]
    public void Rejects_a_candidate_that_does_not_fit_its_slot()
    {
        var helmet = new SlottedEquipmentTemplate("Helmet", EquipmentSlot.Head);
        var candidates = new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
        {
            [EquipmentSlot.Feet] = [helmet]
        };

        Assert.Throws<ArgumentException>(() => new EquipmentPool(candidates));
    }

    [Fact]
    public void A_natural_weapon_and_armor_fill_the_slots_as_if_worn()
    {
        var pool = new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>(),
            naturalGear: new Dictionary<EquipmentSlot, NaturalGear>
            {
                [EquipmentSlot.MainHand] = new NaturalWeapon(WeaponSize.Heavy, WeaponDamageCategory.Smashing),
                [EquipmentSlot.Chest] = new NaturalArmor(ArmorCategory.Medium)
            });
        var template = new MonsterTemplate("Bear", Combatant, new LifeConfig(100, 10), default, pool);
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new FixedRandomSource(NoMagicRoll));

        var monster = factory.Create(template, 3, new RollRange(5, 5));

        Assert.True(pool.HasMainHand);
        Assert.Equal(WeaponSize.Heavy, monster.Equipment.MainHand!.Size);
        Assert.Equal(WeaponDamageCategory.Smashing, monster.Equipment.MainHand.DamageCategory);
        Assert.Equal(WeaponStats.For(WeaponSize.Heavy), monster.Equipment.MainHand.Stats);
        Assert.Equal(ArmorCategory.Medium, monster.Equipment.Chest!.Category);
        Assert.Equal(ArmorStats.For(ArmorCategory.Medium), monster.Equipment.Chest.Stats);
    }

    [Fact]
    public void A_natural_weapon_can_sit_beside_real_armor_and_a_shield()
    {
        var pool = new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
        {
            [EquipmentSlot.Chest] = [new ArmorTemplate("Armor", ArmorCategory.Heavy)],
            [EquipmentSlot.Offhand] = [TestObjectMother.CreateWeapon("Shield", 1)]
        }, naturalGear: new Dictionary<EquipmentSlot, NaturalGear>
        {
            [EquipmentSlot.MainHand] = new NaturalWeapon(WeaponSize.Light, WeaponDamageCategory.Piercing)
        });

        var equipment = pool.CreateEquipment(new SequenceRandomSource(), 2);

        Assert.Equal(WeaponDamageCategory.Piercing, equipment.MainHand!.DamageCategory);
        Assert.Equal("Armor", equipment.Chest!.Name);
        Assert.Equal("Shield", equipment.Offhand!.Name);
    }

    [Fact]
    public void A_slot_cannot_have_both_a_natural_source_and_equipment()
    {
        var weaponSlot = new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
        {
            [EquipmentSlot.MainHand] = [TestObjectMother.CreateWeapon("Sword", 1)]
        };
        var armorSlot = new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
        {
            [EquipmentSlot.Chest] = [new ArmorTemplate("Armor", ArmorCategory.Light)]
        };

        Assert.Throws<ArgumentException>(() => new EquipmentPool(weaponSlot,
            naturalGear: new Dictionary<EquipmentSlot, NaturalGear>
            {
                [EquipmentSlot.MainHand] = new NaturalWeapon(WeaponSize.Light, WeaponDamageCategory.Cutting)
            }));
        Assert.Throws<ArgumentException>(() => new EquipmentPool(armorSlot, naturalGear: new Dictionary<EquipmentSlot, NaturalGear>
        {
            [EquipmentSlot.Chest] = new NaturalArmor(ArmorCategory.Light)
        }));
    }

    [Theory]
    [InlineData(WeaponDamageCategory.Catalyst)]
    [InlineData(WeaponDamageCategory.None)]
    public void A_natural_weapon_only_uses_the_damage_types_the_weapon_editor_offers(WeaponDamageCategory category)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NaturalWeapon(WeaponSize.Light, category));
    }

    [Fact]
    public void A_monster_with_a_natural_weapon_passes_the_main_hand_requirement()
    {
        var pool = new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>(),
            naturalGear: new Dictionary<EquipmentSlot, NaturalGear>
            {
                [EquipmentSlot.MainHand] = new NaturalWeapon(WeaponSize.Medium, WeaponDamageCategory.Cutting)
            });
        var template = new MonsterTemplate("Wolf", Combatant, new LifeConfig(100, 10), default, pool);
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new FixedRandomSource(NoMagicRoll));

        factory.Validate(template, new RollRange(5, 5));
    }

    [Fact]
    public void A_monster_drop_list_cannot_repeat_an_item()
    {
        var fang = new ItemTemplate("fang", "Fang", 1, 0.1f, ItemUses.Sellable);

        Assert.Throws<ArgumentException>(() => new MonsterTemplate("Wolf", Combatant, new LifeConfig(100, 10), default, ArmedPool(),
            drops: [new ItemDrop(fang, 10), new ItemDrop(fang, 20)]));
    }

    [Fact]
    public void A_monster_follows_the_strategy_of_its_template()
    {
        CombatStrategyRule heal = new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(40));
        var template = new MonsterTemplate("Shaman", Combatant, new LifeConfig(100, 10), default, ArmedPool(), strategy: [heal]);
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new FixedRandomSource(NoMagicRoll));

        Assert.Equal(heal, Assert.Single(factory.Create(template, 1, new RollRange(5, 5)).CombatStrategy));
    }

    [Fact]
    public void A_monster_without_strategy_has_no_rules()
    {
        var template = new MonsterTemplate("Bandit", Combatant, new LifeConfig(100, 10), default, ArmedPool());
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new FixedRandomSource(NoMagicRoll));

        Assert.Empty(factory.Create(template, 1, new RollRange(5, 5)).CombatStrategy);
    }

    [Fact]
    public void A_template_rejects_an_invalid_strategy_rule()
    {
        var invalid = new CombatStrategyRule(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.LifeAtMost);

        Assert.Throws<ArgumentException>(() => new MonsterTemplate("Shaman", Combatant, new LifeConfig(100, 10), default, ArmedPool(),
            strategy: [invalid]));
    }

    [Fact]
    public void A_monster_knows_the_powers_of_its_template()
    {
        var template = new MonsterTemplate("Shaman", Combatant, new LifeConfig(100, 10), default, ArmedPool(), powerIds: ["Heal", "heal", "Punch"]);
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new FixedRandomSource(NoMagicRoll));

        var monster = factory.Create(template, 1, new RollRange(5, 5));

        Assert.Equal(["Heal", "Punch"], template.PowerIds);
        Assert.True(monster.Knowledge.KnowsPower("Heal"));
        Assert.True(monster.Knowledge.KnowsPower("Punch"));
    }

    [Fact]
    public void A_monster_without_powers_knows_none()
    {
        var template = new MonsterTemplate("Bandit", Combatant, new LifeConfig(100, 10), default, ArmedPool());
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new FixedRandomSource(NoMagicRoll));

        Assert.Empty(factory.Create(template, 1, new RollRange(5, 5)).Knowledge.PowerIds);
    }

    [Fact]
    public void A_template_rejects_an_empty_power_id()
    {
        Assert.Throws<ArgumentException>(() => new MonsterTemplate("Shaman", Combatant, new LifeConfig(100, 10), default, ArmedPool(),
            powerIds: [" "]));
    }

    private static EquipmentPool ArmedPool() => new(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
    {
        [EquipmentSlot.MainHand] = [TestObjectMother.CreateWeapon("Sword", 3)]
    });

    [Fact]
    public void A_monster_has_the_property_bonuses_of_its_race_and_of_its_own_kind_added_together()
    {
        var goblin = new Race("goblin-id", "Goblin", propertyBonuses: new Dictionary<PropertyType, float>
        {
            [PropertyType.Evasion] = 3, [PropertyType.Hit] = -1
        });
        var template = new MonsterTemplate("Goblin Scout", Combatant, new LifeConfig(100, 10), default, ArmedPool(), race: goblin,
            propertyBonuses: new Dictionary<PropertyType, float> { [PropertyType.Evasion] = 2, [PropertyType.Threat] = 5 });
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new FixedRandomSource(NoMagicRoll));

        var monster = factory.Create(template, 1, new RollRange(5, 5));

        Assert.Equal(5, monster.InnateBonus(PropertyType.Evasion));
        Assert.Equal(-1, monster.InnateBonus(PropertyType.Hit));
        Assert.Equal(5, monster.InnateBonus(PropertyType.Threat));
        Assert.Equal(0, monster.InnateBonus(PropertyType.Critical));
    }

    [Fact]
    public void A_monster_has_the_property_bonuses_of_its_archetype_on_top_of_its_race_and_its_own_kind()
    {
        var goblin = new Race("goblin-id", "Goblin", propertyBonuses: new Dictionary<PropertyType, float> { [PropertyType.Evasion] = 3 });
        var agile = new MonsterArchetype("agile-id", "Agile", propertyBonuses: new Dictionary<PropertyType, float>
        {
            [PropertyType.Evasion] = 4, [PropertyType.Hit] = -2
        });
        var template = new MonsterTemplate("Goblin Scout", agile, new LifeConfig(100, 10), default, ArmedPool(), race: goblin,
            propertyBonuses: new Dictionary<PropertyType, float> { [PropertyType.Evasion] = 1 });
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new FixedRandomSource(NoMagicRoll));

        var monster = factory.Create(template, 20, new RollRange(100, 100));

        Assert.Equal(8, monster.InnateBonus(PropertyType.Evasion));
        Assert.Equal(-2, monster.InnateBonus(PropertyType.Hit));
        Assert.Equal(8, template.PropertyBonuses[PropertyType.Evasion]);
    }

    [Fact]
    public void An_archetype_cannot_give_a_property_that_has_no_function_yet()
    {
        Assert.Throws<ArgumentException>(() => new MonsterArchetype("odd-id", "Odd",
            propertyBonuses: new Dictionary<PropertyType, float> { [PropertyType.Life] = 2 }));
    }

    [Fact]
    public void The_property_bonuses_of_a_monster_do_not_grow_with_its_level()
    {
        var template = new MonsterTemplate("Scout", Combatant, new LifeConfig(100, 10), default, ArmedPool(),
            propertyBonuses: new Dictionary<PropertyType, float> { [PropertyType.Evasion] = 2 });
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new FixedRandomSource(NoMagicRoll));

        Assert.Equal(2, factory.Create(template, 1, new RollRange(5, 5)).InnateBonus(PropertyType.Evasion));
        Assert.Equal(2, factory.Create(template, 20, new RollRange(100, 100)).InnateBonus(PropertyType.Evasion));
    }

    [Fact]
    public void A_monster_template_cannot_give_a_property_that_has_no_function_yet()
    {
        Assert.Throws<ArgumentException>(() => new MonsterTemplate("Scout", Combatant, new LifeConfig(100, 10), default, ArmedPool(),
            propertyBonuses: new Dictionary<PropertyType, float> { [PropertyType.Life] = 2 }));
    }

    [Fact]
    public void A_monster_has_the_traits_of_its_race_and_of_its_own_kind_added_together_and_fixed_at_any_level()
    {
        var regeneration = new EffectDefinition("regen", "Regeneration", 1, [new HealOverTimePart(OverTimeMode.Fixed, 5, 2)]);
        var troll = new Race("troll-id", "Troll", traits: new CreatureTraits
        {
            InnateEffects = [regeneration],
            DamageReactions = [new DamageTakenReaction(DamageType.Fire, 50)]
        });
        var template = new MonsterTemplate("Cave Troll", Combatant, new LifeConfig(100, 10), default, ArmedPool(), race: troll,
            traits: new CreatureTraits { DamageReactions = [new DamageTakenReaction(DamageType.Cold, -25)] });
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new FixedRandomSource(NoMagicRoll));

        var monster = factory.Create(template, 12, new RollRange(5, 5));

        Assert.Equal([regeneration], monster.Traits.InnateEffects);
        Assert.Equal(2, monster.Traits.DamageReactions.Count);
    }

    [Fact]
    public void A_race_or_monster_cannot_carry_an_invalid_innate_effect_or_reaction()
    {
        var invalid = new CreatureTraits { DamageReactions = [new DamageTakenReaction(DamageType.Fire, 0)] };

        Assert.Throws<ArgumentException>(() => new Race("troll-id", "Troll", traits: invalid));
        Assert.Throws<ArgumentException>(() => new MonsterTemplate("Troll", Combatant, new LifeConfig(100, 10), default, ArmedPool(), traits: invalid));
    }
}
