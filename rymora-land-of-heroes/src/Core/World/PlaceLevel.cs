using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Loot;

namespace RymoraLandOfHeroes.Core.World;

/// <summary>
/// One level of a place. Exploring it meets its <see cref="Encounters"/>, whose monsters are <see cref="LevelModifier"/>
/// levels above the place. After enough victories its <see cref="Boss"/> replaces the next encounter, and beating the boss
/// rolls the <see cref="Loot"/> and opens the next level.
/// </summary>
public sealed record PlaceLevel
{
    public PlaceLevel(IReadOnlyList<EncounterTemplate> encounters, int levelModifier = 0, EncounterTemplate? boss = null,
        IReadOnlyList<ItemDrop>? loot = null)
    {
        ArgumentNullException.ThrowIfNull(encounters);
        ArgumentOutOfRangeException.ThrowIfNegative(levelModifier);
        Encounters = encounters;
        LevelModifier = levelModifier;
        Boss = boss;
        Loot = loot ?? [];
    }

    public IReadOnlyList<EncounterTemplate> Encounters { get; }
    public IReadOnlyDictionary<string, double>? EncounterChances { get; init; }
    public int LevelModifier { get; }
    public EncounterTemplate? Boss { get; }
    public IReadOnlyList<ItemDrop> Loot { get; }
}
