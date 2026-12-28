using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>
/// Gossip (Ramiro, 2026-12-28): each gossip of a tavern has a total to fill, as a training does. Every test draws one of the
/// tavern's gossips and adds to it how far the hero's total went past the difficulty; a complete gossip gives its text and places.
/// Heroes in one party share the progress, as they share the places they know.
/// </summary>
public sealed partial class GameApplication
{
    /// <summary>The player has <paramref name="heroId"/> listen to a tavern's gossip now, in place of whatever the party was doing.</summary>
    public bool StartGossip(string partyId, string heroId, string tavernId)
    {
        var party = Parties.Get(partyId);
        return StartManually(party, () => StartOfGossip(party, heroId, tavernId, tests: 1));
    }

    public bool CanListenToGossip(string partyId, string heroId, string tavernId)
    {
        var party = Parties.Get(partyId);
        return CanStartLocalActivity(party) && StartOfGossip(party, heroId, tavernId, tests: 1).Refusal is null;
    }

    /// <summary>Whether a Gossip step can be planned for the place the plan has reached.</summary>
    public bool CanPlanGossip(string partyId, string tavernId) => HasGossip(GetActivityPosition(partyId), tavernId);

    /// <summary>The gossips of a tavern where the party stands, or where its plan has reached, with the party's progress on each.</summary>
    public IReadOnlyList<GossipStatus> GetGossips(string partyId, string tavernId)
    {
        var party = Parties.Get(partyId);
        return FindTavern(GetActivityPosition(partyId), tavernId)?.Gossips?.Select(gossip => new GossipStatus(gossip, ProgressOnGossip(party, gossip))).ToArray() ?? [];
    }

    private bool HasGossip(TilePosition position, string tavernId) => FindTavern(position, tavernId) is { Gossips.Count: > 0 };

    private TavernDefinition? FindTavern(TilePosition position, string tavernId) => World.GetTaverns(position)
        .FirstOrDefault(tavern => string.Equals(tavern.Id, tavernId, StringComparison.OrdinalIgnoreCase));

    /// <summary>The most any hero of the party got on <paramref name="gossip"/>, which is what the whole party knows.</summary>
    private static int ProgressOnGossip(GameParty party, GossipDefinition gossip) =>
        party.Members.Select(hero => hero.ProgressOnGossip(gossip.Id)).DefaultIfEmpty(0).Max();

    private void AdvanceGossip(GameParty party, PartyActionState state, float deltaTime)
    {
        if (ActingHero(party, state.Request) is not { IsAlive: true } listener
            || FindTavern(party.Position, state.Request.ItemId ?? string.Empty) is not { Gossips.Count: > 0 } tavern)
        {
            GiveUpCurrentAction(party, "The hero can no longer listen to gossip here.");
            return;
        }

        while (true)
        {
            var remaining = Math.Max(0, state.CurrentDuration - state.CurrentTime);
            if (deltaTime < remaining)
            {
                state.AddProgress(deltaTime);
                return;
            }

            state.AddProgress(remaining);
            deltaTime -= remaining;
            state.MarkExecuted();
            HearGossip(party, listener, tavern);
            GetRecordingForAction(party, state.Request)?.RecordCycles(party.Position,
                new PartyPlanStep(PartyPlanAction.Gossip, Amount: 1, TargetId: tavern.Id, HeroId: listener.Id), cycles: 1);
            if (CompleteCurrentActionIfFinished(party) is not null)
            {
                return;
            }
        }
    }

    /// <summary>Draws one gossip of the tavern and takes the test for it.</summary>
    private void HearGossip(GameParty party, Creature listener, TavernDefinition tavern)
    {
        var gossips = tavern.Gossips!;
        var gossip = gossips[_randomSource.NextInclusive(0, gossips.Count - 1)];
        var test = _skillTests.Roll(listener, SkillType.Persuasion, TrainingConfig.TestLevel, RollKind.Gossip,
            CreateRollRecorder(party), tavern.Name, Config.Training.ProgressionLevel);
        var progress = Math.Min(gossip.RequiredProgress, ProgressOnGossip(party, gossip) + test.Progress);
        var status = new GossipStatus(gossip, progress);
        foreach (var member in party.Members)
        {
            member.RaiseGossipProgress(gossip.Id, progress);
            if (status.IsComplete)
            {
                member.LearnPlaces(gossip.PlaceIds ?? []);
            }
        }

        RecordActivity(party, ActivityEventKind.Gossip, actor: listener,
            subject: status.IsComplete ? gossip.Text : $"??? · {progress} / {gossip.RequiredProgress}");
    }
}
