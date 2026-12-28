namespace RymoraLandOfHeroes.Core.World;

/// <summary>
/// The creatures a hero can tame somewhere, with the chance each one has to be drawn: the same rule as an encounter list, where
/// a creature without a chance shares what the others leave. A terrain and a region each have one.
/// </summary>
public sealed record TamableAnimals(IReadOnlyList<string> CreatureIds, IReadOnlyDictionary<string, double>? Chances)
{
    public static TamableAnimals None { get; } = new([], null);

    public bool IsEmpty => CreatureIds.Count == 0;
}
