namespace RymoraLandOfHeroes.Core.Journal;

/// <summary>Keeps a line for every roll the game makes, for balance analysis outside the game.</summary>
public interface IRollJournal
{
    /// <summary>Notes one roll. Never blocks and never fails: the journal must not disturb the game.</summary>
    void Record(RollJournalEntry entry);
}

/// <summary>The journal of a game that does not keep one, such as the tests.</summary>
public sealed class NullRollJournal : IRollJournal
{
    public static NullRollJournal Instance { get; } = new();

    private NullRollJournal()
    {
    }

    public void Record(RollJournalEntry entry)
    {
    }
}
