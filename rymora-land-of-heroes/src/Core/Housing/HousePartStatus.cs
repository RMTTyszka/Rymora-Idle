namespace RymoraLandOfHeroes.Core.Housing;

/// <summary>How far one part of a house site has come, for showing it and for deciding what the player can still do.</summary>
public sealed record HousePartStatus(HousePartRequirement Requirement, int Progress, int DepositedUnits, int UnitsStillNeeded, bool CanAdvance)
{
    public HousePart Part => Requirement.Part;

    public bool IsComplete => Progress >= Requirement.Total;
}
