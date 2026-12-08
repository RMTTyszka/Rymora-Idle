using RymoraLandOfHeroes.Core.Common;

namespace RymoraLandOfHeroes.Core.Tests;

/// <summary>Always rolls the same value, for tests that care about what happens and not about the dice.</summary>
internal sealed class FixedRandomSource(int value) : IRandomSource
{
    public int NextInclusive(int min, int max) => Math.Clamp(value, min, max);
}
