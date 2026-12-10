using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Tests.Hero;

public sealed class HeroFactoryTests
{
    private readonly HeroFactory _factory = new(new ProgressionConfig(5, 5, 5, 5));

    [Fact]
    public void A_hero_without_a_race_starts_with_the_initial_attribute_points()
    {
        var attributes = _factory.CreateAttributes(null);

        Assert.All(attributes.All.Values, stat => Assert.Equal(5, stat.Points));
    }

    [Fact]
    public void Race_attribute_points_are_added_to_the_initial_points_including_penalties()
    {
        var elf = new Race("elf-id", "Elf",
            new Dictionary<AttributeType, float> { [AttributeType.Agility] = 3, [AttributeType.Strength] = -2 }, isHeroRace: true);

        var attributes = _factory.CreateAttributes(elf);

        Assert.Equal(8, attributes[AttributeType.Agility].Points);
        Assert.Equal(3, attributes[AttributeType.Strength].Points);
        Assert.Equal(5, attributes[AttributeType.Vitality].Points);
    }

    [Fact]
    public void A_race_that_is_not_a_hero_race_is_rejected()
    {
        var orc = new Race("orc-id", "Orc");

        var error = Assert.Throws<InvalidOperationException>(() => _factory.CreateAttributes(orc));

        Assert.Contains("Orc", error.Message);
    }

    [Fact]
    public void Hero_attribute_points_never_start_below_the_minimum()
    {
        var frail = new Race("frail-id", "Frail", new Dictionary<AttributeType, float> { [AttributeType.Vitality] = -9 }, isHeroRace: true);

        var attributes = _factory.CreateAttributes(frail);

        Assert.Equal(AttributeLimits.MinimumPoints, attributes[AttributeType.Vitality].Points);
    }

    [Fact]
    public void Distributed_attribute_points_are_added_to_the_initial_points()
    {
        var distributed = new PointAllocation<AttributeType>(20, 15);
        for (var point = 0; point < 15; point++)
        {
            distributed.TryAdd(AttributeType.Strength);
        }

        distributed.TryAdd(AttributeType.Wisdom);

        var attributes = _factory.CreateAttributes(null, distributed);

        Assert.Equal(20, attributes[AttributeType.Strength].Points);
        Assert.Equal(6, attributes[AttributeType.Wisdom].Points);
        Assert.Equal(5, attributes[AttributeType.Agility].Points);
    }

    [Fact]
    public void The_race_bonus_comes_on_top_of_a_full_distributed_cap()
    {
        var dwarf = new Race("dwarf-id", "Dwarf", new Dictionary<AttributeType, float> { [AttributeType.Strength] = 3 }, isHeroRace: true);
        var distributed = new PointAllocation<AttributeType>(20, 15);
        for (var point = 0; point < 15; point++)
        {
            distributed.TryAdd(AttributeType.Strength);
        }

        var attributes = _factory.CreateAttributes(dwarf, distributed);

        Assert.Equal(23, attributes[AttributeType.Strength].Points);
    }

    [Fact]
    public void The_minimum_applies_to_the_initial_and_race_points_before_the_distributed_points_are_added()
    {
        var frail = new Race("frail-id", "Frail", new Dictionary<AttributeType, float> { [AttributeType.Vitality] = -9 }, isHeroRace: true);
        var distributed = new PointAllocation<AttributeType>(20, 15);
        distributed.TryAdd(AttributeType.Vitality);
        distributed.TryAdd(AttributeType.Vitality);

        var attributes = _factory.CreateAttributes(frail, distributed);

        Assert.Equal(AttributeLimits.MinimumPoints + 2, attributes[AttributeType.Vitality].Points);
    }

    [Fact]
    public void A_distribution_does_not_make_a_race_that_is_not_for_heroes_acceptable()
    {
        var orc = new Race("orc-id", "Orc");

        Assert.Throws<InvalidOperationException>(() => _factory.CreateAttributes(orc, new PointAllocation<AttributeType>(20, 15)));
    }

    [Fact]
    public void Skills_start_at_the_initial_points()
    {
        var skills = _factory.CreateSkills();

        Assert.Equal(Enum.GetValues<SkillType>().Length, skills.All.Count);
        Assert.All(skills.All.Values, stat => Assert.Equal(5, stat.Points));
    }

    [Fact]
    public void Distributed_skill_points_are_added_to_the_initial_points()
    {
        var distributed = new PointAllocation<SkillType>(50, 30);
        for (var point = 0; point < 30; point++)
        {
            distributed.TryAdd(SkillType.Swordmanship);
        }

        distributed.TryAdd(SkillType.Mining);

        var skills = _factory.CreateSkills(distributed);

        Assert.Equal(35, skills[SkillType.Swordmanship].Points);
        Assert.Equal(6, skills[SkillType.Mining].Points);
        Assert.Equal(5, skills[SkillType.Alchemy].Points);
    }
}
