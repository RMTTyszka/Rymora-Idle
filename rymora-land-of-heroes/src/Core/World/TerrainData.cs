namespace RymoraLandOfHeroes.Core.World;

public sealed record TerrainData(
    TerrainType Type,
    bool IsWalkable,
    float MoveSpeed,
    int Quality,
    int EncounterRateModifier,
    bool AllowsMining,
    bool AllowsWoodcutting,
    bool IsPlace,
    bool AllowsHunting = false,
    bool AllowsFishing = false,
    bool AllowsProspecting = false,
    IReadOnlyList<string>? TamableCreatureIds = null,
    IReadOnlyDictionary<string, double>? TamableChances = null)
{
    /// <summary>The ids of the creatures a hero can tame here; one is drawn at every attempt.</summary>
    public IReadOnlyList<string> TamableCreatures => TamableCreatureIds ?? [];

    /// <summary>The animals of the terrain with their chances.</summary>
    public TamableAnimals Tamables => new(TamableCreatures, TamableChances);

}
