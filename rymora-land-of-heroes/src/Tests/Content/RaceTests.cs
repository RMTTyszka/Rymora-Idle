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

    [Fact]
    public void A_race_has_no_property_bonuses_unless_given()
    {
        Assert.Empty(new Race("orc-id", "Orc").PropertyBonuses);
    }

    [Fact]
    public void A_race_keeps_its_property_bonuses_and_penalties_with_no_limit_on_the_penalty()
    {
        var race = new Race("brute-id", "Brute", propertyBonuses: new Dictionary<PropertyType, float>
        {
            [PropertyType.Protection] = 4, [PropertyType.Evasion] = -12
        });

        Assert.Equal(4, race.PropertyBonuses[PropertyType.Protection]);
        Assert.Equal(-12, race.PropertyBonuses[PropertyType.Evasion]);
    }

    [Theory]
    [InlineData(PropertyType.Life)]
    [InlineData(PropertyType.SpiritPoints)]
    [InlineData(PropertyType.ValiantPoints)]
    [InlineData(PropertyType.Reaction)]
    public void A_race_cannot_give_a_property_that_has_no_function_yet(PropertyType property)
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new Race("odd-id", "Odd", propertyBonuses: new Dictionary<PropertyType, float> { [property] = 1 }));

        Assert.Contains(property.ToString(), error.Message);
    }

    [Fact]
    public void A_race_rejects_a_property_bonus_that_is_not_a_number()
    {
        Assert.Throws<ArgumentException>(() =>
            new Race("odd-id", "Odd", propertyBonuses: new Dictionary<PropertyType, float> { [PropertyType.Hit] = float.NaN }));
    }
}
