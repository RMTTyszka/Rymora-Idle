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

    /// <summary>Taming is allowed wherever the terrain lists at least one tamable creature.</summary>
    public bool AllowsTaming => TamableCreatures.Count > 0;
}
