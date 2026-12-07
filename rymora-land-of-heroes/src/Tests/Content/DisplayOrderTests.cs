using RymoraLandOfHeroes.Core.Common;

namespace RymoraLandOfHeroes.Core.Tests.Content;

public sealed class DisplayOrderTests
{
    [Fact]
    public void Orders_names_alphabetically_ignoring_accents_without_modifying_the_input()
    {
        var values = new[] { "Zebra", "Éclair", "Apple" };
        Assert.Equal(new[] { "Apple", "Éclair", "Zebra" }, DisplayOrder.ByName(values, value => value));
        Assert.Equal("Zebra", values[0]);
    }

    [Fact]
    public void Orders_level_first_and_name_as_tiebreaker()
    {
        var values = new[] { (Name: "Zinc", Level: 2), (Name: "Iron", Level: 1), (Name: "Amber", Level: 2) };
        Assert.Equal(new[] { "Iron", "Amber", "Zinc" },
            DisplayOrder.ByLevel(values, value => value.Level, value => value.Name).Select(value => value.Name));
    }
}
