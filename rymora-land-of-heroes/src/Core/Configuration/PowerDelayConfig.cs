namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>
/// How long a creature waits at the start of a combat before it can use any power (Ramiro, 2026-12-26). The wait is
/// <see cref="BaseSeconds"/> when the test total of the creature (a die plus its Tactics and Agility points) is
/// <see cref="NoReductionTotal"/> or less, <see cref="MinimumSeconds"/> when it reaches <see cref="FullReductionTotal"/>, and falls
/// in a straight line between the two.
/// </summary>
public sealed record PowerDelayConfig(float BaseSeconds, float MinimumSeconds, float NoReductionTotal, float FullReductionTotal)
{
    public static PowerDelayConfig Default { get; } = new(BaseSeconds: 10, MinimumSeconds: 2, NoReductionTotal: 50, FullReductionTotal: 250);

    /// <summary>The seconds a creature with this test <paramref name="total"/> waits before it can use powers.</summary>
    public float SecondsOf(float total)
    {
        var reduction = Math.Clamp((total - NoReductionTotal) / (FullReductionTotal - NoReductionTotal), 0, 1);
        return BaseSeconds - (BaseSeconds - MinimumSeconds) * reduction;
    }

    public bool IsValid() => float.IsFinite(BaseSeconds) && float.IsFinite(MinimumSeconds) && float.IsFinite(NoReductionTotal)
        && float.IsFinite(FullReductionTotal) && MinimumSeconds >= 0 && BaseSeconds >= MinimumSeconds && FullReductionTotal > NoReductionTotal;
}
