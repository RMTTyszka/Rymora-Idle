using System.Text.Json;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Tests.Data;

public sealed class PropertyRenameSaveTests
{
    [Theory]
    [InlineData("PowerAttack", PropertyType.SpecialHit)]
    [InlineData("PowerDamage", PropertyType.SpecialPower)]
    [InlineData("SpecialHit", PropertyType.SpecialHit)]
    [InlineData("Hit", PropertyType.Hit)]
    public void A_property_saved_under_its_old_name_loads_as_the_new_one(string saved, PropertyType expected)
    {
        Assert.Equal(expected, JsonSerializer.Deserialize<PropertyType>($"\"{saved}\""));
        Assert.Equal(expected, JsonSerializer.Deserialize<Dictionary<PropertyType, float>>($"{{\"{saved}\": 2}}")!.Keys.Single());
    }

    [Fact]
    public void A_property_is_written_under_its_new_name()
    {
        Assert.Equal("\"SpecialPower\"", JsonSerializer.Serialize(PropertyType.SpecialPower));
    }
}
