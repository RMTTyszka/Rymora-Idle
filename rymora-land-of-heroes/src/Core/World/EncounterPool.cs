using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

/// <summary>Where an encounter happens: walking or gathering on a tile, or exploring a place.</summary>
public enum EncounterContext
{
    Travel,
    Exploration
}

/// <summary>
/// A list of encounters with the chance each one has to be picked; encounters without a chance share the rest.
/// <paramref name="Source"/> names what owns the list (Place, Region or Terrain).
/// </summary>
public sealed record EncounterPool(string Source, IReadOnlyList<EncounterTemplate> Encounters, IReadOnlyDictionary<string, double>? Chances)
{
    public bool IsEmpty => Encounters.Count == 0;

    public bool SameAs(EncounterPool other) =>
        Encounters.SequenceEqual(other.Encounters) && ChancesEqual(Chances, other.Chances);

    private static bool ChancesEqual(IReadOnlyDictionary<string, double>? first, IReadOnlyDictionary<string, double>? second)
    {
        if (first is null || first.Count == 0) return second is null || second.Count == 0;
        if (second is null || first.Count != second.Count) return false;
        return first.All(entry => second.TryGetValue(entry.Key, out var value) && value == entry.Value);
    }
}
