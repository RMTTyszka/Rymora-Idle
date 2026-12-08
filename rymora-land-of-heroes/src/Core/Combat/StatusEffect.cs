using System.Text.Json.Serialization;

namespace RymoraLandOfHeroes.Core.Combat;

[JsonConverter(typeof(JsonStringEnumConverter<StatusEffect>))]
public enum StatusEffect
{
    Stunned,
    Poisoned,
    Frozen,
    Scared
}
