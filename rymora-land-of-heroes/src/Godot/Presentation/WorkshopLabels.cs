using RymoraLandOfHeroes.Core.Crafting;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

internal static class WorkshopLabels
{
    public static string Name(Workshop workshop) => workshop switch
    {
        Workshop.Forge => "Forja",
        Workshop.Tannery => "Curtume",
        Workshop.Sawmill => "Serraria",
        _ => workshop.ToString()
    };
}
