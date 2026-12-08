using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.Common;

namespace RymoraLandOfHeroes.Core.Effects;

[JsonConverter(typeof(JsonStringEnumConverter<EffectNature>))]
public enum EffectNature
{
    Beneficial,
    Harmful
}

/// <summary>One tier of an effect: how long it lasts at reference and what it does meanwhile.</summary>
public sealed record EffectTier(float Duration, IReadOnlyList<EffectPart> Parts)
{
    public bool IsValid() => float.IsFinite(Duration) && Duration > 0 && Parts is not null
        && Parts.All(part => part is not null && part.IsValid());
}

/// <summary>An effect in the catalog. Tier I is the first entry of <see cref="Tiers"/>.</summary>
public sealed record EffectDefinition(string Id, string Name, EffectNature Nature, IReadOnlyList<EffectTier> Tiers)
{
    public const int MaxTiers = 4;

    public bool IsValid() => !string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(Name)
        && Enum.IsDefined(Nature) && Tiers is { Count: > 0 and <= MaxTiers } && Tiers.All(tier => tier is not null && tier.IsValid());

    public bool HasTier(int tier) => tier >= 1 && tier <= Tiers.Count;

    /// <param name="tier">The tier number, starting at 1 for tier I.</param>
    public EffectTier GetTier(int tier) => HasTier(tier)
        ? Tiers[tier - 1]
        : throw new ArgumentOutOfRangeException(nameof(tier), $"Effect {Name} has no tier {tier}.");

    public string Label(int tier) => Label(Name, tier);

    /// <summary>The effect name with its tier as a roman numeral, such as "Slow II".</summary>
    public static string Label(string name, int tier) => $"{name} {RomanNumeral.Of(tier)}";
}
