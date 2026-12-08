using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Loot;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Hero;

public sealed class MonsterFactoryTests
{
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
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new SequenceRandomSource());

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
            new Dictionary<AttributeType, float> { [AttributeType.Agility] = 3, [AttributeType.Strength] = -2, [AttributeType.Wisdom] = -9 });
        var template = new MonsterTemplate("Goblin Hunter", Combatant, new LifeConfig(100, 10), default, ArmedPool(),
            new Dictionary<AttributeType, float> { [AttributeType.Agility] = 1 }, race: goblin);
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new SequenceRandomSource());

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
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new SequenceRandomSource());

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
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new SequenceRandomSource());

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
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new SequenceRandomSource());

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
            [7, 13, 10, 8, 9, 11, .. Enumerable.Repeat(13, Enum.GetValues<SkillType>().Length)]);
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
    public void Equipment_for_each_slot_is_instantiated_at_the_monster_level()
    {
        var pool = new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
        {
            [EquipmentSlot.MainHand] = [TestObjectMother.CreateWeapon("Sword", 1)],
            [EquipmentSlot.Chest] = [new ArmorTemplate("Armor", ArmorCategory.Light)],
            [EquipmentSlot.Head] = [new SlottedEquipmentTemplate("Helmet", EquipmentSlot.Head)]
        });
        var template = new MonsterTemplate("Guard", Combatant, new LifeConfig(100, 10), default, pool);
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new SequenceRandomSource());

        var monster = factory.Create(template, 4, new RollRange(5, 5));

        Assert.Equal(4, monster.Equipment.MainHand!.Level);
        Assert.Equal(4, monster.Equipment.Chest!.Level);
        Assert.Equal(4, monster.Equipment.AdditionalItems[EquipmentSlot.Head].Level);
    }

    [Fact]
    public void The_same_template_can_create_monsters_at_different_location_levels()
    {
        var template = new MonsterTemplate("Guard", Combatant, new LifeConfig(100, 10), default, ArmedPool());
        var progression = new MonsterStatProgression(5, new Dictionary<int, RollRange> { [2] = new(7, 13) });
        var random = new SequenceRandomSource(Enumerable.Repeat(7, Enum.GetValues<AttributeType>().Length + Enum.GetValues<SkillType>().Length).ToArray());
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
    public void A_monster_drop_list_cannot_repeat_an_item()
    {
        var fang = new ItemTemplate("fang", "Fang", 1, 0.1f, ItemUses.Sellable);

        Assert.Throws<ArgumentException>(() => new MonsterTemplate("Wolf", Combatant, new LifeConfig(100, 10), default, ArmedPool(),
            drops: [new ItemDrop(fang, 10), new ItemDrop(fang, 20)]));
    }

    private static EquipmentPool ArmedPool() => new(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
    {
        [EquipmentSlot.MainHand] = [TestObjectMother.CreateWeapon("Sword", 3)]
    });
}
