using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Tests.Content;

public sealed class RaceTests
{
    [Fact]
    public void A_race_is_not_a_hero_race_unless_flagged()
    {
        Assert.False(new Race("orc-id", "Orc").IsHeroRace);
        Assert.True(new Race("human-id", "Human", isHeroRace: true).IsHeroRace);
    }

    [Fact]
    public void An_attribute_penalty_of_five_is_accepted()
    {
        var race = new Race("frail-id", "Frail", new Dictionary<AttributeType, float> { [AttributeType.Vitality] = -5 });

        Assert.Equal(-5, race.AttributeBonuses[AttributeType.Vitality]);
    }

    [Fact]
    public void An_attribute_penalty_above_five_is_rejected()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new Race("frail-id", "Frail", new Dictionary<AttributeType, float> { [AttributeType.Vitality] = -6 }));

        Assert.Contains("Frail", error.Message);
    }
}
