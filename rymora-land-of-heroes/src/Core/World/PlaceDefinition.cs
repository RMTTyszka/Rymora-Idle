using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Training;

namespace RymoraLandOfHeroes.Core.World;

/// <summary>
/// A place on the map. <c>Sprite</c> is the image the map draws for it, or null. <c>SellsHousePermits</c> is where the kingdom sells the
/// permission to build a house (Ramiro, 2027-01-01; later only in capitals).
/// </summary>
public sealed record PlaceDefinition(
    string Id,
    string Name,
    TilePosition Position,
    IReadOnlyList<PlaceLevel>? Levels = null,
    bool IsSafe = false,
    bool IsStart = false,
    IReadOnlyList<MasterDefinition>? Masters = null,
    IReadOnlyList<MerchantDefinition>? Merchants = null,
    IReadOnlyList<ChurchDefinition>? Churches = null,
    IReadOnlyList<WorkshopDefinition>? Workshops = null,
    IReadOnlyList<TavernDefinition>? Taverns = null,
    SpriteDefinition? Sprite = null,
    bool SellsHousePermits = false)
{
    public IReadOnlyList<PlaceLevel> Levels { get; init; } = Levels ?? [];

    /// <summary>The first level's encounters: the ones met when traveling or gathering on the place's tile.</summary>
    public IReadOnlyList<EncounterTemplate> Encounters => Levels.Count > 0 ? Levels[0].Encounters : [];

    public IReadOnlyDictionary<string, double>? EncounterChances => Levels.Count > 0 ? Levels[0].EncounterChances : null;

    /// <summary>Whether exploring the place goes through levels: it has a boss or more than one level.</summary>
    public bool HasLevels => Levels.Count > 1 || Levels.Any(level => level.Boss is not null);

    /// <summary>
    /// The level at <paramref name="index"/>, counted from 0. An index past the last level, as after the content lost levels,
    /// reads the last one.
    /// </summary>
    public PlaceLevel? GetLevel(int index) => Levels.Count == 0 ? null : Levels[Math.Clamp(index, 0, Levels.Count - 1)];
}
