using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using RymoraLandOfHeroes.Core.Data;

namespace RymoraLandOfHeroes.GodotAdapter.Data;

public sealed class JsonSaveStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly string _path;
    private readonly List<string> _loadWarnings = new();

    public JsonSaveStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
    }

    public string BackupPath => $"{_path}.bak";

    /// <summary>
    /// Problems found by the last <see cref="TryLoad{T}"/> call, such as a corrupt save that was moved aside.
    /// Empty when the main save loaded cleanly.
    /// </summary>
    public IReadOnlyList<string> LoadWarnings => _loadWarnings;

    /// <summary>Whether a save, or the backup that stands in for it, is on disk.</summary>
    public bool Exists() => File.Exists(_path) || File.Exists(BackupPath);

    /// <summary>
    /// Removes the save and its backup, so the next game starts with nothing to continue from. Nothing is
    /// required to exist, not even the folder: a first game has no saves folder yet.
    /// </summary>
    public void Delete()
    {
        if (!Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(_path))))
        {
            return;
        }

        File.Delete(_path);
        File.Delete(BackupPath);
    }

    public SaveData? TryLoad() => TryLoad(save => save);

    /// <summary>
    /// Loads the main save, falling back to the backup. A file that fails to parse, validate or
    /// <paramref name="restore"/> is renamed to "*.corrupt-{timestamp}" so it is kept for inspection
    /// and is never overwritten by the next autosave. Returns null when no usable save exists.
    /// </summary>
    public T? TryLoad<T>(Func<SaveData, T> restore) where T : class
    {
        ArgumentNullException.ThrowIfNull(restore);
        _loadWarnings.Clear();

        foreach (var candidate in new[] { _path, BackupPath })
        {
            if (!File.Exists(candidate))
            {
                continue;
            }

            var json = File.ReadAllText(candidate);
            try
            {
                var result = restore(Parse(json, candidate));
                if (candidate != _path)
                {
                    _loadWarnings.Add($"Loaded backup save: {candidate}.");
                }

                return result;
            }
            catch (Exception exception)
            {
                var quarantinePath = Quarantine(candidate);
                _loadWarnings.Add($"Save {candidate} could not be loaded and was moved to {quarantinePath}: {exception.Message}");
            }
        }

        return null;
    }

    public void Save(SaveData save)
    {
        SaveValidation.Validate(save);
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = $"{_path}.tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(save, Options));
        if (File.Exists(_path))
        {
            // The previous save becomes the backup, so one bad write never loses all progress.
            File.Replace(tempPath, _path, BackupPath);
            return;
        }

        File.Move(tempPath, _path);
    }

    private static SaveData Parse(string json, string path)
    {
        var save = JsonSerializer.Deserialize<SaveData>(json, Options)
            ?? throw new InvalidOperationException($"Save file is empty or invalid: {path}.");
        SaveValidation.Validate(save);
        return save;
    }

    private static string Quarantine(string path)
    {
        var quarantinePath = $"{path}.corrupt-{DateTime.UtcNow:yyyyMMddHHmmssfff}";
        File.Move(path, quarantinePath);
        return quarantinePath;
    }
}
