namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>
/// How casting speed is counted (Ramiro, 2026-12-15). CastingSpeed is measured in points and each point speeds up the casts by
/// <see cref="PercentPerPoint"/> percent (2 is 2%).
/// </summary>
public sealed record CastingSpeedConfig(float PercentPerPoint)
{
    public static CastingSpeedConfig Default { get; } = new(PercentPerPoint: 2);

    /// <summary>The casting speed bonus, as a fraction, that <paramref name="points"/> give.</summary>
    public float BonusOf(float points) => points * PercentPerPoint / 100;

    public bool IsValid() => float.IsFinite(PercentPerPoint) && PercentPerPoint >= 0;
}
