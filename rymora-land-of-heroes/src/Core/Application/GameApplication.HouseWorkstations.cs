using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Housing;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>
/// Workstations in the house (Ramiro, 2027-01-01): the same workshops a place has (forge, tannery, sawmill, jeweler, tailor,
/// apothecary), with the same function, as many as the finished house type allows. Installing one is built like a house part
/// (Claude's reading of the construction base, open to Ramiro's answer): a site with a Carpentry and a Blacksmithing part that each
/// need <c>houses.workstationTotal</c>, with planks and ingots put in and tests taken like any other part.
/// </summary>
public sealed partial class GameApplication
{
    /// <summary>The workshops installed in the house.</summary>
    public IReadOnlyList<Workshop> InstalledWorkstations => House?.Workstations ?? [];

    /// <summary>How many workstations the finished house type allows.</summary>
    public int WorkstationLimit => BuiltHouseType?.Workstations ?? 0;

    /// <summary>The parts of the workstation being installed: the minimum level is the finished type's.</summary>
    private IReadOnlyList<HousePartRequirement> WorkstationRequirements() => BuiltHouseType is { } type
        ? HouseSite.WorkstationParts.Select(part => type.RequirementOf(part, Config.Houses) with { Total = Config.Houses.WorkstationTotal }).ToArray()
        : [];

    /// <summary>Why the party can't start installing <paramref name="workshop"/> here, or null when it can.</summary>
    public string? WhyCannotInstallWorkstation(string partyId, Workshop workshop)
    {
        var party = Parties.Get(partyId);
        if (!CanStartLocalActivity(party) || !party.IsAlive)
        {
            return "The party can't build right now.";
        }

        return House is not { IsBuilt: true } house ? "The house has to be finished before it takes workstations."
            : party.Position != house.Position ? NotAtHouseRefusal
            : house.Site is not null ? "The house is already being built."
            : house.Workstations.Contains(workshop) ? $"The house already has a {workshop}."
            : house.Workstations.Count >= WorkstationLimit ? $"The {BuiltHouseType!.Name} holds {WorkstationLimit:N0} workstations and has them all."
            : null;
    }

    /// <summary>Starts installing <paramref name="workshop"/> in the house. Returns false when <see cref="WhyCannotInstallWorkstation"/> refuses.</summary>
    public bool StartWorkstation(string partyId, Workshop workshop)
    {
        if (WhyCannotInstallWorkstation(partyId, workshop) is not null)
        {
            return false;
        }

        House!.BeginWorkstationSite(workshop);
        RecordActivity(Parties.Get(partyId), ActivityEventKind.WorkstationStarted, subject: workshop.ToString());
        return true;
    }
}
