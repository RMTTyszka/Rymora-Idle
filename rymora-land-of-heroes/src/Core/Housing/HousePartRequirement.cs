using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Housing;

/// <summary>
/// What one part of a house type asks for: the total progress to fill and, when it needs a material, the lowest level of that
/// material and how much progress each unit is worth (<c>houses.unitWorth</c> in game_config.json).
/// </summary>
public sealed record HousePartRequirement(HousePart Part, int Total, int MinimumLevel, float UnitWorth)
{
    private const double Tolerance = 0.000001;

    public MaterialKind? Material => Part.Material();

    /// <summary>How many units of material fill the whole part; 0 for a part with no material.</summary>
    public int UnitsNeeded => Material is null ? 0 : (int)Math.Ceiling(Total / (double)UnitWorth - Tolerance);

    /// <summary>The most progress <paramref name="units"/> units of material can give, never above the total.</summary>
    public int ProgressOf(int units) => (int)Math.Min(Total, Math.Floor(units * (double)UnitWorth + Tolerance));

    /// <summary>The units of material a part at <paramref name="progress"/> has used up: a unit is used as soon as progress enters it.</summary>
    public int UnitsUsedAt(int progress) => Material is null || UnitWorth <= 0 ? 0 : (int)Math.Ceiling(progress / (double)UnitWorth - Tolerance);

    /// <summary>Whether a stack of <paramref name="item"/> can go into the part: the right kind of material, at the type's minimum level.</summary>
    public bool Accepts(Item item) => Material is { } kind && item.Kind == kind && item.Level >= MinimumLevel;
}
