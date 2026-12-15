using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;

namespace RymoraLandOfHeroes.Core.Journal;

/// <summary>
/// Appends every roll to a file of one JSON object per line (JSON Lines), which analysis tools such as pandas read directly.
/// Each run of the game writes its own file. The lines are written by a background task, so the game never waits for the disk,
/// and a failure of the disk stops the journal without touching the game.
/// </summary>
public sealed class JsonlRollJournal : IRollJournal, IDisposable
{
    public const string FileExtension = ".jsonl";
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(5);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly string _filePath;
    private readonly string _session;
    private readonly Channel<RollJournalEntry> _pending = Channel.CreateUnbounded<RollJournalEntry>(
        new UnboundedChannelOptions { SingleReader = true });
    private readonly Task _writer;
    private long _sequence;

    /// <param name="directory">Where the file of this run is created, when its first roll arrives.</param>
    /// <param name="startedUtc">The start of the run, which names the file.</param>
    public JsonlRollJournal(string directory, DateTime startedUtc)
    {
        _session = $"{startedUtc:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}";
        _filePath = Path.Combine(directory, $"rolls-{_session}{FileExtension}");
        _writer = Task.Run(WriteAsync);
    }

    public string FilePath => _filePath;

    /// <summary>Removes the journals of every earlier run in <paramref name="directory"/>, as a new game starts its records over.</summary>
    public static void DeleteAll(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(directory, "*" + FileExtension))
        {
            File.Delete(file);
        }
    }

    /// <summary>The error that stopped the journal, if one did.</summary>
    public Exception? Failure { get; private set; }

    public void Record(RollJournalEntry entry) =>
        _pending.Writer.TryWrite(entry with { Sequence = Interlocked.Increment(ref _sequence), Session = _session });

    /// <summary>Writes what is still waiting and closes the file.</summary>
    public void Dispose()
    {
        _pending.Writer.TryComplete();
        _writer.Wait(CloseTimeout);
    }

    private async Task WriteAsync()
    {
        StreamWriter? file = null;
        try
        {
            var reader = _pending.Reader;
            while (await reader.WaitToReadAsync())
            {
                file ??= Open();
                while (reader.TryRead(out var entry))
                {
                    await file.WriteLineAsync(JsonSerializer.Serialize(entry, Options));
                }

                await file.FlushAsync();
            }
        }
        catch (Exception exception)
        {
            Failure = exception;
            _pending.Writer.TryComplete();
        }
        finally
        {
            file?.Dispose();
        }
    }

    private StreamWriter Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        return new StreamWriter(new FileStream(_filePath, FileMode.Append, FileAccess.Write, FileShare.Read), new System.Text.UTF8Encoding(false));
    }
}
