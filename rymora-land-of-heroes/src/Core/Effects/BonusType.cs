using System.Text.Json.Serialization;

namespace RymoraLandOfHeroes.Core.Effects;

/// <summary>
/// Where a bonus comes from. The power (or other source, such as food) that applies an effect decides the type, not the
/// effect. Bonuses of different types add up; within one type only the highest bonus and the worst penalty count, except
/// Innate bonuses, which always add up.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<BonusType>))]
public enum BonusType
{
    Innate,
    Magic,
    Equipment,
    Food,
    Furniture
}
