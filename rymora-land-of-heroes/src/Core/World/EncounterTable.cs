using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

public enum EncounterContext
{
    Travel,
    Exploration
}

public sealed record EncounterTable(IReadOnlyList<EncounterTemplate> Travel, IReadOnlyList<EncounterTemplate> Exploration)
{
    public IReadOnlyDictionary<string, double>? TravelChances { get; init; }
    public IReadOnlyDictionary<string, double>? ExplorationChances { get; init; }
    public IReadOnlyList<EncounterTemplate> GetEncounters(EncounterContext context) => context switch
    {
        EncounterContext.Travel => Travel,
        EncounterContext.Exploration => Exploration,
        _ => throw new ArgumentOutOfRangeException(nameof(context))
    };
}
