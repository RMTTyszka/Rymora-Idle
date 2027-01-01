using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>
/// Rest outside a Safe place (Ramiro, 2026-12-27). A party rests at a Safe place as always; anywhere else it needs a shelter
/// (<see cref="RestShelters"/>), which the Rest uses up when it starts. A sheltered Rest can be ambushed: it rolls an encounter
/// every <c>EncounterInterval</c> with the chance of an Explore, reduced by the shelter. On a place the encounter is the one of
/// exploring its first level, without the boss; elsewhere it is the one of traveling.
/// </summary>
public sealed partial class GameApplication
{
    private const double EncounterCycleTolerance = 0.000001;

    /// <summary>Whether the party can rest at <paramref name="position"/>: it is a Safe place, or the party carries a shelter.</summary>
    public bool CanRestAt(string partyId, TilePosition position) => CanRestAt(Parties.Get(partyId), position);

    private bool CanRestAt(GameParty party, TilePosition position) => World.IsSafe(position) || FindRestShelter(party) is not null;

    /// <summary>The shelter the party would use up to rest outside a Safe place, or null when it carries none that covers it.</summary>
    public RestShelterPlan? FindRestShelter(string partyId) => FindRestShelter(Parties.Get(partyId));

    private RestShelterPlan? FindRestShelter(GameParty party) => RestShelters.Plan(party, _items);

    /// <summary>The items of the catalog that let a party rest outside a Safe place.</summary>
    public IEnumerable<ItemTemplate> ShelterItems => _items.All.Where(item => item.Shelter is not null);

    /// <summary>Whether the party is recovering by Rest now, which takes the place of passive recovery.</summary>
    private bool IsResting(GameParty party) => !party.IsInCombat
        && party.ActionQueue.CurrentOrNextRequest?.ActionType == PartyActionType.Rest
        && (World.IsSafe(party.Position) || party.ActionQueue.Current?.Shelter is not null);

    /// <summary>
    /// Sets the Rest up when it starts: outside a Safe place it uses up the shelter the Rest runs under. Returns false when the
    /// party cannot rest here, so the Rest ends.
    /// </summary>
    private bool PrepareRest(GameParty party, PartyActionState rest)
    {
        if (rest.PassedTime <= 0)
        {
            RenewFurnitureBonuses(party);
        }

        if (World.IsSafe(party.Position) || rest.Shelter is not null)
        {
            return true;
        }

        if (FindRestShelter(party) is not { } shelter)
        {
            return false;
        }

        shelter.Consume();
        rest.Shelter = shelter.Cover;
        return true;
    }

    private void AdvanceRest(GameParty party, PartyActionState rest, float deltaTime)
    {
        deltaTime = LimitToActionTime(rest, deltaTime);
        var secondsBefore = rest.PassedTime;
        while (deltaTime > 0 && !party.IsInCombat)
        {
            var untilCheck = SecondsUntilEncounterCheck(rest);
            var step = rest.Shelter is null ? deltaTime : Math.Min(deltaTime, untilCheck);
            rest.AdvanceFixedCycles((float)step);
            foreach (var fighter in party.Fighters)
            {
                fighter.AdvanceRestRecovery((float)step, Config.Recovery);
            }

            deltaTime -= (float)step;
            if (rest.Shelter is not null && step >= untilCheck && TryStartRestEncounter(party, rest))
            {
                break;
            }
        }

        RecordTimeSpent(party, rest, PartyPlanAction.Rest, secondsBefore);
        CompleteCurrentActionIfFinished(party);
    }

    private double SecondsUntilEncounterCheck(PartyActionState rest)
    {
        var untilCheck = Config.EncounterInterval - rest.PassedTime % Config.EncounterInterval;
        return untilCheck <= EncounterCycleTolerance ? untilCheck + Config.EncounterInterval : untilCheck;
    }

    private bool TryStartRestEncounter(GameParty party, PartyActionState rest)
    {
        rest.AddEncounterSeconds(Config.EncounterInterval);
        var baseChance = GetEncounterBaseChance((float)rest.EncounterSecondsSinceReset);
        var chanceMultiplier = RestShelters.ChanceMultiplier(RestShelters.ReductionOf(rest.Shelter!, _items));
        var started = World.FindPlace(party.Position)?.GetLevel(0) is { } level
            ? TryStartPlaceEncounter(party, level, baseChance, chanceMultiplier)
            : TryStartEncounter(party, baseChance, EncounterContext.Travel, chanceMultiplier);
        if (started)
        {
            rest.ResetEncounterSeconds();
        }

        return started;
    }

    /// <summary>Rolls the encounter of exploring <paramref name="level"/> of the place the party stands on, boss and countdown aside.</summary>
    private bool TryStartPlaceEncounter(GameParty party, PlaceLevel level, float baseChance, float chanceMultiplier)
    {
        var recordRoll = CreateRollRecorder(party);
        if (!World.ShouldTriggerEncounter(party.Position, baseChance, Config.EncounterPolicy, recordRoll, EncounterContext.Exploration, chanceMultiplier))
        {
            return false;
        }

        StartCombat(party.Id, World.SelectExplorationEncounter(level, recordRoll), EncounterContext.Exploration, level.LevelModifier);
        return true;
    }
}
