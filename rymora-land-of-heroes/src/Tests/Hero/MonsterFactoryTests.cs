using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Hero;

public sealed class MonsterFactoryTests
{
    [Fact]
    public void Monster_class_belongs_to_its_template()
    {
        var template = new MonsterTemplate("Mage", new LifeConfig(100, 10), default,
            ArmedPool(), monsterClass: "MageTest");

        Assert.Equal("MageTest", template.Class);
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
        var template = new MonsterTemplate("Monster", new LifeConfig(100, 10), new SpriteReference("monster"),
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
            [EquipmentSlot.Chest] = [new ArmorTemplate("Armor", ArmorCategory.Light, 2, 1)],
            [EquipmentSlot.Head] = [new SlottedEquipmentTemplate("Helmet", EquipmentSlot.Head)]
        });
        var template = new MonsterTemplate("Guard", new LifeConfig(100, 10), default, pool);
        var factory = new MonsterFactory(TestObjectMother.CreateGameConfig().Progression, new SequenceRandomSource());

        var monster = factory.Create(template, 4, new RollRange(5, 5));

        Assert.Equal(4, monster.Equipment.MainHand!.Level);
        Assert.Equal(4, monster.Equipment.Chest!.Level);
        Assert.Equal(4, monster.Equipment.AdditionalItems[EquipmentSlot.Head].Level);
    }

    [Fact]
    public void The_same_template_can_create_monsters_at_different_location_levels()
    {
        var template = new MonsterTemplate("Guard", new LifeConfig(100, 10), default, ArmedPool());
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

    private static EquipmentPool ArmedPool() => new(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
    {
        [EquipmentSlot.MainHand] = [TestObjectMother.CreateWeapon("Sword", 3)]
    });
}
