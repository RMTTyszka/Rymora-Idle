using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Tests.Content;

public sealed class RaceTests
{
    [Fact]
    public void A_race_is_not_a_hero_race_unless_flagged()
    {
        Assert.False(new Race("orc-id", "Orc").IsHeroRace);
        Assert.True(new Race("human-id", "Human", isHeroRace: true).IsHeroRace);
    }
}
