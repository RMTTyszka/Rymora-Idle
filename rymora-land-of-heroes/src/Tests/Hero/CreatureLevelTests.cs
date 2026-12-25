using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Hero;

/// <summary>
/// The level of every creature is worked out from its points (Ramiro, 2026-12-25): the average of its 10 highest skills plus
/// the average of its 3 highest attributes, divided by 10, rounded down, never below 1.
/// </summary>
public sealed class CreatureLevelTests
{
    [Theory]
    [InlineData(5, 5, 1)]
    [InlineData(25, 25, 5)]
    [InlineData(24, 25, 4)]
    [InlineData(100, 100, 20)]
    public void The_level_is_the_average_of_the_highest_skills_plus_the_average_of_the_highest_attributes_divided_by_ten(
        float skillPoints, float attributePoints, int level)
    {
        var creature = Creature(skillPoints, attributePoints);

        Assert.Equal(level, creature.Level);
    }

    [Fact]
    public void Only_the_ten_highest_skills_and_the_three_highest_attributes_count()
    {
        var creature = Creature(0, 0);
        foreach (var skill in Enum.GetValues<SkillType>().Take(10))
        {
            creature.Skills[skill].AddPoints(30);
        }

        foreach (var attribute in Enum.GetValues<AttributeType>().Take(3))
        {
            creature.Attributes[attribute].AddPoints(30);
        }

        Assert.Equal(6, creature.Level);
    }

    [Fact]
    public void The_level_never_goes_below_one()
    {
        Assert.Equal(1, Creature(-50, 0).Level);
    }

    [Fact]
    public void The_level_follows_the_points_as_they_change()
    {
        var creature = Creature(10, 10);
        Assert.Equal(2, creature.Level);

        foreach (var skill in Enum.GetValues<SkillType>())
        {
            creature.Skills[skill].AddPoints(10);
        }

        Assert.Equal(3, creature.Level);
    }

    [Fact]
    public void The_counts_and_the_divisor_come_from_the_config()
    {
        var creature = Creature(20, 20, new CreatureLevelConfig(SkillCount: 1, AttributeCount: 1, Divisor: 4));

        Assert.Equal(10, creature.Level);
    }

    private static Creature Creature(float skillPoints, float attributePoints, CreatureLevelConfig? config = null)
    {
        var template = TestObjectMother.CreateCreature("Template");
        return new Creature("Creature", StatBlock<AttributeType>.Create(attributePoints, 5), StatBlock<SkillType>.Create(skillPoints, 5),
            StatBlock<PropertyType>.Create(0, 1), template.Equipment, new LifeConfig(100, 0), levelConfig: config);
    }
}
