using RymoraLandOfHeroes.Core.Configuration;

namespace RymoraLandOfHeroes.Core.Discovery;

/// <summary>What the player has learned about one kind of monster. <see cref="Progress"/> never decreases and has no cap.</summary>
public sealed record BestiaryEntry(string MonsterId, string Name, long Progress);

/// <summary>
/// The knowledge gathered about every monster the heroes have killed. It belongs to the game, not to a hero or a party,
/// and counts per monster, never per race.
/// </summary>
public sealed class Bestiary
{
    private readonly Dictionary<string, BestiaryEntry> _entries = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<BestiaryEntry> Entries => _entries.Values;
    public long Revision { get; private set; }

    public BestiaryEntry? Find(string monsterId) => _entries.GetValueOrDefault(monsterId);

    public long GetProgress(string monsterId) => Find(monsterId)?.Progress ?? 0;

    public bool IsRevealed(string monsterId, BestiaryTier tier, BestiaryConfig config) =>
        GetProgress(monsterId) >= config.GetThreshold(tier);

    /// <summary>Adds the progress of a kill; a monster met for the first time gets its entry even when nothing was learned.</summary>
    internal void Record(string monsterId, string name, long progress)
    {
        if (progress < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(progress), progress, "Progress cannot be negative.");
        }

        var previous = _entries.GetValueOrDefault(monsterId);
        if (previous is not null && progress == 0)
        {
            return;
        }

        _entries[monsterId] = new BestiaryEntry(monsterId, name, checked((previous?.Progress ?? 0) + progress));
        Revision++;
    }

    internal void Restore(IEnumerable<BestiaryEntry> entries)
    {
        foreach (var entry in entries)
        {
            _entries.Add(entry.MonsterId, entry);
        }

        Revision++;
    }
}
