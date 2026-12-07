using RymoraLandOfHeroes.Core.Common;

namespace RymoraLandOfHeroes.Core.Tests.Balance;

/// <summary>
/// Progression dice that always roll the highest value, so no attribute or skill improves while a measurement runs.
/// </summary>
internal sealed class NoImprovementRandomSource : IRandomSource
{
    public static NoImprovementRandomSource Instance { get; } = new();

    public int NextInclusive(int min, int max) => max;
}
