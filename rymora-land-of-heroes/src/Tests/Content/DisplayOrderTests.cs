using RymoraLandOfHeroes.Core.Common;

namespace RymoraLandOfHeroes.Core.Tests.Content;

public sealed class DisplayOrderTests
{
    [Fact]
    public void Orders_names_in_portuguese_without_modifying_the_input()
    {
        var values = new[] { "Zebra", "Águia", "Abelha" };
        Assert.Equal(new[] { "Abelha", "Águia", "Zebra" }, DisplayOrder.ByName(values, value => value));
        Assert.Equal("Zebra", values[0]);
    }

    [Fact]
    public void Orders_level_first_and_name_as_tiebreaker()
    {
        var values = new[] { (Name: "Zinco", Level: 2), (Name: "Ferro", Level: 1), (Name: "Âmbar", Level: 2) };
        Assert.Equal(new[] { "Ferro", "Âmbar", "Zinco" },
            DisplayOrder.ByLevel(values, value => value.Level, value => value.Name).Select(value => value.Name));
    }
}
