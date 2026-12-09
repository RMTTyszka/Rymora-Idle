using System.Text.Json.Serialization;

namespace RymoraLandOfHeroes.Core.Effects;

[JsonConverter(typeof(JsonStringEnumConverter<EffectNature>))]
public enum EffectNature
{
    Beneficial,
    Harmful
}

/// <summary>
/// An effect in the catalog: the shortest time it lasts and what it does meanwhile. How strong its scaling parts are is
/// decided each time a power applies it, not here.
/// </summary>
public sealed record EffectDefinition(string Id, string Name, EffectNature Nature, float MinimumDuration, IReadOnlyList<EffectPart> Parts)
{
    public bool IsValid() => !string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(Name) && Enum.IsDefined(Nature)
        && float.IsFinite(MinimumDuration) && MinimumDuration > 0
        && Parts is not null && Parts.All(part => part is not null && part.IsValid());
}
