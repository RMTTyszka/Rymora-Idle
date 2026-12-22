using System.Text.Json.Serialization;

namespace RymoraLandOfHeroes.Core.Effects;

/// <summary>
/// An effect in the catalog: the shortest time it lasts and what it does meanwhile. How strong its scaling parts are is
/// decided each time a power applies it, not here.
/// </summary>
public sealed record EffectDefinition(string Id, string Name, float MinimumDuration, IReadOnlyList<EffectPart> Parts)
{
    /// <summary>
    /// The minimum duration an innate effect written inline carries. An innate effect never expires, so the number is
    /// never read; the definition only needs one to be valid.
    /// </summary>
    public const float UnusedMinimumDuration = 1;

    public bool IsValid() => !string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(Name)
        && float.IsFinite(MinimumDuration) && MinimumDuration > 0
        && Parts is not null && Parts.All(part => part is not null && part.IsValid());

    /// <summary>What the effect does to its bearer as a whole, for how it is shown: the tone its parts agree on, neutral when they differ.</summary>
    [JsonIgnore]
    public EffectTone Tone => Parts.Select(part => part.Tone()).Distinct().ToArray() is [var only] ? only : EffectTone.Neutral;
}
