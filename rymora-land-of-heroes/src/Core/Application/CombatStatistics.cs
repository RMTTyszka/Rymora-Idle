namespace RymoraLandOfHeroes.Core.Application;

public sealed record CombatCount(string Id, string Name, long Count);

public sealed class CombatStatistics
{
    private readonly Dictionary<string, CombatCount> _encountersFaced = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CombatCount> _monstersKilled = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<CombatCount> EncountersFaced => _encountersFaced.Values;
    public IReadOnlyCollection<CombatCount> MonstersKilled => _monstersKilled.Values;
    public long Revision { get; private set; }

    internal void RecordEncounter(string id, string name) => Increment(_encountersFaced, id, name);

    internal void RecordMonsterKilled(string templateId, string templateName) => Increment(_monstersKilled, templateId, templateName);

    internal void Restore(IEnumerable<CombatCount> encountersFaced, IEnumerable<CombatCount> monstersKilled)
    {
        foreach (var entry in encountersFaced)
        {
            _encountersFaced.Add(entry.Id, entry);
        }
        foreach (var entry in monstersKilled)
        {
            _monstersKilled.Add(entry.Id, entry);
        }
        Revision++;
    }

    private void Increment(Dictionary<string, CombatCount> counts, string id, string name)
    {
        var previous = counts.GetValueOrDefault(id);
        counts[id] = new(id, name, checked((previous?.Count ?? 0) + 1));
        Revision++;
    }
}
