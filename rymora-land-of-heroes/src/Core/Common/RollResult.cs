using System.Text.Json.Serialization;

namespace RymoraLandOfHeroes.Core.Common;

[JsonConverter(typeof(JsonStringEnumConverter<RollKind>))]
public enum RollKind
{
    Collection,
    Hit,
    Evade,
    Critical,
    Counter,
    SkillProgression,
    AttributeProgression,
    EncounterCheck,
    EncounterSelection,
    PowerAmount,
    Initiative,
    Cautious,
    OreSelection,
    EncounterSource,
    Training,
    Crafting,
    MaterialSelection
}

public readonly record struct RollResult(
    RollKind Kind,
    int Value,
    int Min,
    int Max,
    float? Total = null,
    float? Threshold = null,
    bool? Success = null,
    string? Actor = null,
    string? Target = null,
    string? Subject = null);
