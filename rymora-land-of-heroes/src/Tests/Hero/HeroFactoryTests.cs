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
}
