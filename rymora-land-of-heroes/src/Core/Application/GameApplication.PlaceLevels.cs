using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>
/// Exploring a place with levels: every victory counts toward the level's boss, the boss replaces the next encounter once the
/// count is reached, and beating it rolls the level's loot and opens the next level.
/// </summary>
public sealed partial class GameApplication
{
    /// <summary>The level a party is exploring, counted from 1; empty when it isn't exploring a place that has levels.</summary>
    public int? GetExplorationLevel(string partyId)
    {
        var party = Parties.Get(partyId);
        return FindExploredLevel(party) is { Place.HasLevels: true } explored ? explored.Index + 1 : null;
    }

    private bool TryStartExplorationEncounter(GameParty party, PartyActionState exploration, float baseChance)
    {
        var recordRoll = CreateRollRecorder(party);
        if (exploration.Exploration is not { } progress || FindExploredLevel(party) is not { } explored
            || !World.ShouldTriggerEncounter(party.Position, baseChance, Config.EncounterPolicy, recordRoll, EncounterContext.Exploration))
        {
            return false;
        }

        var level = explored.Level;
        progress.StartCountdown(level, () => Config.PlaceLevels.DrawVictoriesBeforeBoss(_randomSource, recordRoll));
        var bossDue = progress.IsBossDue(level);
        var encounter = bossDue ? level.Boss! : World.SelectExplorationEncounter(level, recordRoll);
        if (bossDue)
        {
            RecordActivity(party, ActivityEventKind.BossAppeared, subject: encounter.Name);
        }

        StartCombat(party.Id, encounter, EncounterContext.Exploration, level.LevelModifier);
        return true;
    }

    /// <summary>Counts a won fight of an Explore run; when it was the boss, hands out the level's loot and moves on.</summary>
    private void RecordExplorationVictory(GameParty party)
    {
        if (party.ActionQueue.Current?.Exploration is not { } progress || FindExploredLevel(party) is not { } explored)
        {
            return;
        }

        if (!progress.IsBossDue(explored.Level))
        {
            progress.RecordVictory();
            return;
        }

        HandOutLoot(party, _lootRoller.Roll([(Monster: null, Drops: explored.Level.Loot)], CreateRollRecorder(party)));
        progress.CompleteLevel(explored.Place);
        if (progress.LevelIndex > explored.Index)
        {
            RecordActivity(party, ActivityEventKind.PlaceLevelReached, level: progress.LevelIndex + 1);
        }
    }

    /// <summary>The place a party explores and the level it is on, read from the current content.</summary>
    private ExploredLevel? FindExploredLevel(GameParty party)
    {
        if (party.ActionQueue.Current?.Exploration is not { } progress || World.FindPlace(party.Position) is not { } place
            || place.GetLevel(progress.LevelIndex) is not { } level)
        {
            return null;
        }

        return new ExploredLevel(place, level, Math.Min(progress.LevelIndex, place.Levels.Count - 1));
    }

    private sealed record ExploredLevel(PlaceDefinition Place, PlaceLevel Level, int Index);
}
