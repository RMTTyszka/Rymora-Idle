using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.GodotAdapter.Data;

namespace RymoraLandOfHeroes.Core.Tests.Godot.Data;

public sealed class JsonSaveStoreTests
{
    [Fact]
    public void Save_then_load_round_trips_save_data()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"rymora-save-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "save-1.json");
        var store = new JsonSaveStore(path);
        var save = new SaveData(
            SaveData.CurrentVersion,
            DateTimeOffset.UnixEpoch,
            12,
            "party-1",
            nameof(Screen.Map),
            new[]
            {
                new PartySaveData(
                    "party-1",
                    new TilePositionSaveData(1, 2),
                    IsInCombat: false,
                    Members: Array.Empty<CreatureSaveData>(),
                    ActionQueue: new ActionQueueSaveData(null, Array.Empty<PartyActionRequestSaveData>()),
                    Automation: AutomationSaveData.Empty)
            },
            Array.Empty<CombatSaveData>());

        store.Save(save);
        var loaded = store.TryLoad();

        Assert.NotNull(loaded);
        Assert.Equal(12, loaded.PlayTimeSeconds);
        Assert.Equal("party-1", loaded.SelectedPartyId);
    }

    [Fact]
    public void TryLoad_returns_null_when_file_missing()
    {
        var path = Path.Combine(Path.GetTempPath(), $"rymora-missing-{Guid.NewGuid():N}", "save-1.json");
        var store = new JsonSaveStore(path);

        var loaded = store.TryLoad();

        Assert.Null(loaded);
    }

    [Fact]
    public void TryLoad_sets_aside_saves_from_before_heroes_carried_their_own_items()
    {
        using var file = new TempFile();
        const string legacySave = """
            {
                "SaveVersion": "1",
                "SavedAtUtc": "2026-05-28T00:00:00+00:00",
                "PlayTimeSeconds": 12,
                "CurrentScreen": "Map",
                "Parties": [],
                "ActiveCombats": []
            }
            """;
        File.WriteAllText(file.Path, legacySave);

        var loaded = new JsonSaveStore(file.Path).TryLoad();

        Assert.Null(loaded);
        Assert.False(File.Exists(file.Path));
    }

    [Fact]
    public void Save_keeps_previous_save_as_backup()
    {
        using var directory = new TempDirectory();
        var store = new JsonSaveStore(directory.SavePath);

        store.Save(CreateSave(playTimeSeconds: 10));
        store.Save(CreateSave(playTimeSeconds: 20));

        Assert.True(File.Exists(store.BackupPath));
        Assert.Contains("\"PlayTimeSeconds\": 10", File.ReadAllText(store.BackupPath));
    }

    [Fact]
    public void TryLoad_falls_back_to_backup_when_main_save_is_corrupt()
    {
        using var directory = new TempDirectory();
        var store = new JsonSaveStore(directory.SavePath);
        store.Save(CreateSave(playTimeSeconds: 10));
        store.Save(CreateSave(playTimeSeconds: 20));
        File.WriteAllText(directory.SavePath, "{ not json");

        var loaded = store.TryLoad();

        Assert.NotNull(loaded);
        Assert.Equal(10, loaded.PlayTimeSeconds);
    }

    [Fact]
    public void TryLoad_moves_corrupt_save_aside_instead_of_throwing()
    {
        using var directory = new TempDirectory();
        File.WriteAllText(directory.SavePath, "{ not json");
        var store = new JsonSaveStore(directory.SavePath);

        var loaded = store.TryLoad();

        Assert.Null(loaded);
        Assert.False(File.Exists(directory.SavePath));
        Assert.Single(Directory.GetFiles(directory.Path, "save-1.json.corrupt-*"));
        Assert.Single(store.LoadWarnings);
    }

    [Fact]
    public void TryLoad_falls_back_to_backup_when_restore_fails()
    {
        using var directory = new TempDirectory();
        var store = new JsonSaveStore(directory.SavePath);
        store.Save(CreateSave(playTimeSeconds: 10));
        store.Save(CreateSave(playTimeSeconds: 20));

        var loaded = store.TryLoad(save => save.PlayTimeSeconds > 15
            ? throw new InvalidOperationException("Unknown content.")
            : save);

        Assert.NotNull(loaded);
        Assert.Equal(10, loaded.PlayTimeSeconds);
    }

    [Fact]
    public void Exists_is_false_without_a_save_and_true_once_one_is_written()
    {
        using var directory = new TempDirectory();
        var store = new JsonSaveStore(directory.SavePath);

        Assert.False(store.Exists());

        store.Save(CreateSave(playTimeSeconds: 10));

        Assert.True(store.Exists());
    }

    [Fact]
    public void Exists_is_true_when_only_the_backup_is_left()
    {
        using var directory = new TempDirectory();
        var store = new JsonSaveStore(directory.SavePath);
        store.Save(CreateSave(playTimeSeconds: 10));
        store.Save(CreateSave(playTimeSeconds: 20));
        File.Delete(directory.SavePath);

        Assert.True(store.Exists());
    }

    [Fact]
    public void Delete_removes_the_save_and_its_backup()
    {
        using var directory = new TempDirectory();
        var store = new JsonSaveStore(directory.SavePath);
        store.Save(CreateSave(playTimeSeconds: 10));
        store.Save(CreateSave(playTimeSeconds: 20));

        store.Delete();

        Assert.False(store.Exists());
        Assert.Null(store.TryLoad());
    }

    [Fact]
    public void Delete_without_a_save_does_nothing()
    {
        using var directory = new TempDirectory();

        new JsonSaveStore(directory.SavePath).Delete();
    }

    [Fact]
    public void Delete_when_the_saves_folder_does_not_exist_does_nothing()
    {
        using var directory = new TempDirectory();
        var missingFolderPath = Path.Combine(directory.Path, "saves", "save-1.json");

        new JsonSaveStore(missingFolderPath).Delete();

        Assert.False(Directory.Exists(Path.Combine(directory.Path, "saves")));
    }

    private static SaveData CreateSave(double playTimeSeconds) => new(
        SaveData.CurrentVersion,
        DateTimeOffset.UnixEpoch,
        playTimeSeconds,
        null,
        nameof(Screen.Map),
        Array.Empty<PartySaveData>(),
        Array.Empty<CombatSaveData>());

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory() => Directory.CreateDirectory(Path);

        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rymora-save-test-{Guid.NewGuid():N}");
        public string SavePath => System.IO.Path.Combine(Path, "save-1.json");

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }

    private sealed class TempFile : IDisposable
    {
        public string Path { get; } = System.IO.Path.GetTempFileName();

        public void Dispose() => File.Delete(Path);
    }
}
