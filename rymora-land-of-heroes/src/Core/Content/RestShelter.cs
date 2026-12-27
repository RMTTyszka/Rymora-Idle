using System.Text.Json.Serialization;

namespace RymoraLandOfHeroes.Core.Content;

/// <summary>How many units of a shelter a party needs to rest outside a Safe place.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ShelterCoverage>))]
public enum ShelterCoverage
{
    /// <summary>Each living hero needs one unit, such as a sleeping bag.</summary>
    Hero,

    /// <summary>One unit covers the whole party, such as a tent.</summary>
    Party
}

/// <summary>
/// What lets a party rest outside a Safe place (Ramiro, 2026-12-27): the item is used up when the Rest starts and the party can
/// still be ambushed, with the encounter chance of an Explore reduced by a percentage that grows with the item's level. The
/// reduction is linear from <see cref="ReductionAtLevel1"/> to <see cref="ReductionAtTopLevel"/>, which are the only values
/// stored; the levels in between are worked out.
/// </summary>
public sealed record RestShelter(ShelterCoverage Coverage, int ReductionAtLevel1, int ReductionAtTopLevel)
{
    /// <summary>The highest material level, the level of the hazard 20 leather.</summary>
    public const int TopLevel = 20;

    public bool IsValid() => Enum.IsDefined(Coverage) && IsPercentage(ReductionAtLevel1) && IsPercentage(ReductionAtTopLevel)
        && ReductionAtTopLevel >= ReductionAtLevel1;

    /// <summary>The percentage of the encounter chance a shelter of <paramref name="level"/> takes away. Levels past the top count as the top.</summary>
    public float ReductionAt(int level)
    {
        var step = Math.Clamp(level, 1, TopLevel) - 1;
        return ReductionAtLevel1 + (ReductionAtTopLevel - ReductionAtLevel1) * (float)step / (TopLevel - 1);
    }

    private static bool IsPercentage(int value) => value is >= 0 and <= 100;
}
