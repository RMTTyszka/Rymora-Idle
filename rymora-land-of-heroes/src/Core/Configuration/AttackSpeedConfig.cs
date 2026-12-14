namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>
/// How attack speed is counted (Ramiro, 2026-12-14). AttackSpeed is measured in points and each point speeds up the attacks by
/// <see cref="PercentPerPoint"/> percent (2 is 2%). Each level of Agility gives <see cref="PointsPerAgilityLevel"/> points to every weapon.
/// </summary>
public sealed record AttackSpeedConfig(float PercentPerPoint, float PointsPerAgilityLevel)
{
    public static AttackSpeedConfig Default { get; } = new(PercentPerPoint: 2, PointsPerAgilityLevel: 1);

    /// <summary>The attack speed bonus, as a fraction, that <paramref name="points"/> give.</summary>
    public float BonusOf(float points) => points * PercentPerPoint / 100;

    public bool IsValid() => float.IsFinite(PercentPerPoint) && PercentPerPoint >= 0
        && float.IsFinite(PointsPerAgilityLevel) && PointsPerAgilityLevel >= 0;
}
