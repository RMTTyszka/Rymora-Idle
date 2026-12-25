using RymoraLandOfHeroes.Core.Crafting;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

internal static class WorkshopLabels
{
    public static string Name(Workshop workshop) => workshop switch
    {
        Workshop.Forge => "Forge",
        Workshop.Tannery => "Tannery",
        Workshop.Sawmill => "Sawmill",
        Workshop.Jeweler => "Jeweler",
        Workshop.Tailor => "Tailor",
        Workshop.Alchemist => "Alchemist",
        _ => workshop.ToString()
    };
}
