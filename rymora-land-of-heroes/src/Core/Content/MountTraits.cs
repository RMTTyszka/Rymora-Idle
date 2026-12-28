namespace RymoraLandOfHeroes.Core.Content;

/// <summary>
/// What a creature gives when a hero rides it: travel goes <see cref="SpeedPercent"/>% faster. A mount that only carries
/// cargo gives no speed.
/// </summary>
public sealed record MountTraits(float SpeedPercent)
{
    public bool IsValid => float.IsFinite(SpeedPercent) && SpeedPercent >= 0;

    /// <summary>The multiplier riding gives to the travel speed.</summary>
    public float SpeedMultiplier => 1 + SpeedPercent / 100;
}
