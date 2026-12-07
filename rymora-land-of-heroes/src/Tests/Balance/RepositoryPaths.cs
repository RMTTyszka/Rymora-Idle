namespace RymoraLandOfHeroes.Core.Tests.Balance;

/// <summary>Finds files of the Godot project from the folder the tests run in.</summary>
internal static class RepositoryPaths
{
    private const string ProjectMarker = "project.godot";

    public static string ProjectRoot { get; } = FindProjectRoot();

    public static string GameConfig => Path.Combine(ProjectRoot, "assets", "data", "game_config.json");

    public static string Docs(params string[] parts) => Path.Combine([ProjectRoot, "docs", .. parts]);

    private static string FindProjectRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, ProjectMarker)))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException($"No {ProjectMarker} found above {AppContext.BaseDirectory}.");
    }
}
