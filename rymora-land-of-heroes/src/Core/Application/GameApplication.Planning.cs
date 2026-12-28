using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Application;

public sealed partial class GameApplication
{
    public TilePosition GetActivityPosition(string partyId)
    {
        var party = Parties.Get(partyId);
        return party.Plan is { Status: PartyPlanStatus.Draft } plan ? plan.PositionBefore(plan.Steps.Count) : party.Position;
    }

    public bool BeginPlan(string partyId)
    {
        var party = Parties.Get(partyId);
        if (!party.IsAlive || party.Plan?.Status is PartyPlanStatus.Draft or PartyPlanStatus.Running)
        {
            return false;
        }

        var origin = party.ActionQueue.CurrentOrNextRequest is { ActionType: PartyActionType.Travel, Destination: { } destination }
            ? destination : party.Position;
        party.Plan = new PartyPlan(origin, [], party.CautiousMode);
        return true;
    }

    public bool AddPlanStep(string partyId, PartyPlanStep step)
    {
        var party = Parties.Get(partyId);
        if (party.Plan is not { Status: PartyPlanStatus.Draft } plan || !step.IsValid())
        {
            return false;
        }

        if (plan.Steps.Count > 0 && plan.Steps[^1].IsUnlimited)
        {
            party.Plan = plan with { Message = "Nothing can follow an action with no quantity: it only ends when you stop it." };
            return false;
        }

        var position = GetActivityPosition(partyId);
        if (!CanPlanStep(party, step, position))
        {
            party.Plan = plan with { Message = "This action is unavailable at the planned location." };
            return false;
        }

        party.Plan = plan with { Steps = [.. plan.Steps, step], Message = null };
        return true;
    }

    private bool CanPlanStep(GameParty party, PartyPlanStep step, TilePosition position)
    {
        if (!World.IsWalkable(position))
        {
            return false;
        }

        return step.Action switch
        {
            PartyPlanAction.Travel => PlanTravelFrom(position, step.Destination!.Value) is not null,
            PartyPlanAction.Gather => IsPlannedHeroInParty(party, step.HeroId) && CanGatherAt(position, step.Gathering!.Value, null, null),
            PartyPlanAction.Tame => IsPlannedHeroInParty(party, step.HeroId) && CanTameAt(position),
            PartyPlanAction.TrainAnimal => IsPlannedHeroInParty(party, step.HeroId) && CanTrainAt(position),
            PartyPlanAction.Explore => CanExplorePlace(party, position),
            PartyPlanAction.Rest => CanRestAt(party, position),
            PartyPlanAction.Train => FindTechnique(position, step.TargetId!, step.SubjectId!) is not null
                && party.Members.Any(hero => hero.Id == step.HeroId),
            PartyPlanAction.Craft => IsPlannedHeroInParty(party, step.HeroId) && IsKnownOrder(step.Crafting!) && World.HasWorkshop(position, step.Crafting!.Recipe.Workshop),
            PartyPlanAction.Sell => World.HasMerchant(position),
            PartyPlanAction.Gossip => World.GetTaverns(position).Any(tavern => tavern.Id == step.TargetId && tavern.Gossips is { Count: > 0 }),
            PartyPlanAction.Loot => true,
            PartyPlanAction.Revive => World.HasChurch(position),
            _ => false
        };
    }

    /// <summary>A step that names no hero comes from a plan saved before heroes were chosen and belongs to the leader.</summary>
    private static bool IsPlannedHeroInParty(GameParty party, string? heroId) =>
        heroId is null || party.Members.Any(hero => hero.Id == heroId);

    public void SetPlanCautiousMode(string partyId, bool enabled)
    {
        var party = Parties.Get(partyId);
        if (party.Plan is { Status: PartyPlanStatus.Draft } plan)
        {
            party.Plan = plan with { Cautious = enabled };
        }
    }

    public void UndoPlanStep(string partyId)
    {
        var party = Parties.Get(partyId);
        if (party.Plan is { Status: PartyPlanStatus.Draft, Steps.Count: > 0 } plan)
        {
            party.Plan = plan with { Steps = plan.Steps.Take(plan.Steps.Count - 1).ToArray(), Message = null };
        }
    }

    public void DiscardPlan(string partyId)
    {
        var party = Parties.Get(partyId);
        if (party.Plan?.Status != PartyPlanStatus.Running)
        {
            party.Plan = null;
        }
    }

    public bool CanExecutePlan(string partyId)
    {
        var party = Parties.Get(partyId);
        return party.Plan is { Status: PartyPlanStatus.Draft, Steps.Count: > 0 } plan && party.Position == plan.Origin
            && CanStartLocalActivity(party) && party.Automation.Recording is null
            && party.Automation.Runner.State is ProgramRunnerState.Idle or ProgramRunnerState.Error;
    }

    public bool ExecutePlan(string partyId)
    {
        var party = Parties.Get(partyId);
        if (!CanExecutePlan(partyId) || party.Plan is not { } plan)
        {
            return false;
        }

        ClearActionQueueForManualAction(partyId);
        party.Plan = plan with { Status = PartyPlanStatus.Running, Message = null };
        return true;
    }

    public void StopPlan(string partyId)
    {
        var party = Parties.Get(partyId);
        if (party.Plan?.Status != PartyPlanStatus.Running)
        {
            return;
        }

        StopRunningPlan(party, "Plan stopped.");
        if (party.IsInCombat)
        {
            party.ActionQueue.Clear();
        }
        else if (!party.IsTraining)
        {
            StopActivity(partyId);
        }
    }

    private static void StopRunningPlan(GameParty party, string message)
    {
        if (party.Plan is { Status: PartyPlanStatus.Running } plan)
        {
            party.Plan = plan with { Status = PartyPlanStatus.Stopped, IsWorking = false, Message = message };
        }
    }

    private void StartNextPlanStep(GameParty party)
    {
        if (party.Plan is not { Status: PartyPlanStatus.Running } plan)
        {
            return;
        }

        if (plan.IsWorking)
        {
            StopRunningPlan(party, $"Step {plan.CompletedSteps + 1} ended before it could finish. Check History for details.");
            return;
        }

        var step = plan.Steps[plan.CompletedSteps];
        if (!CanStartLocalActivity(party) || party.Position != plan.PositionBefore(plan.CompletedSteps)
            || (step.Action != PartyPlanAction.Travel && !CanPlanStep(party, step, party.Position)) || !StartPlanStep(party, step))
        {
            StopRunningPlan(party, $"Step {plan.CompletedSteps + 1} is no longer available.");
            return;
        }

        party.Plan = plan with { IsWorking = true };
        if (party.ActionQueue.IsIdle)
        {
            CompletePlanStep(party);
        }
    }

    private bool StartPlanStep(GameParty party, PartyPlanStep step)
    {
        switch (step.Action)
        {
            case PartyPlanAction.Travel:
                if (IsOverloaded(party.Id) || PlanTravelFrom(party.Position, step.Destination!.Value) is not { } travel)
                {
                    return false;
                }
                party.ActionQueue.Enqueue(travel with { Cautious = step.Cautious });
                return true;
            case PartyPlanAction.Gather:
                var gathering = step.Gathering!.Value;
                if (FindLivingMember(party, HeroIdOrLeader(party, step.HeroId)) is not { } gatherer)
                {
                    return false;
                }

                party.ActionQueue.Enqueue(new PartyActionRequest(gathering,
                    step.IsUnlimited ? PartyActionEndType.UntilStopped : PartyActionEndType.ByCount,
                    Config.Collection.GetGatheringActionTime(gathering), LimitCount: step.IsUnlimited ? null : step.Amount,
                    IsDirectGathering: true, Cautious: step.Cautious, HeroId: gatherer.Id));
                return true;
            case PartyPlanAction.Tame:
                if (!CanTame(party.Id, step.HeroId!))
                {
                    return false;
                }

                party.ActionQueue.Enqueue(CreateAnimalRequest(party, PartyActionType.Tame, step.HeroId!, step.Cautious));
                return true;
            case PartyPlanAction.TrainAnimal:
                if (!CanTrainAnimal(party.Id, step.HeroId!))
                {
                    return false;
                }

                party.ActionQueue.Enqueue(CreateAnimalRequest(party, PartyActionType.TrainAnimal, step.HeroId!, points: step.Amount, focusId: step.TargetId));
                return true;
            case PartyPlanAction.Explore:
                if (IsOverloaded(party.Id))
                {
                    return false;
                }
                party.ActionQueue.Enqueue(new PartyActionRequest(PartyActionType.Explore,
                    step.IsUnlimited ? PartyActionEndType.UntilStopped : PartyActionEndType.ByTime,
                    Config.EncounterInterval, EndTime: step.IsUnlimited ? null : step.Amount));
                return true;
            case PartyPlanAction.Rest:
                party.ActionQueue.Enqueue(new PartyActionRequest(PartyActionType.Rest,
                    step.IsUnlimited ? PartyActionEndType.UntilStopped : PartyActionEndType.ByTime,
                    Config.Recovery.RestSpirit.IntervalSeconds, EndTime: step.IsUnlimited ? null : step.Amount));
                return true;
            case PartyPlanAction.Train:
                return StartTraining(party.Id, step.HeroId!, step.TargetId!, step.SubjectId!, fromPlan: true);
            case PartyPlanAction.Craft:
                return HeroIdOrLeader(party, step.HeroId) is { } crafterId && StartCrafting(party.Id, crafterId, step.Crafting!, step.Amount, fromPlan: true);
            case PartyPlanAction.Sell:
                return party.Members.FirstOrDefault(hero => hero.Id == step.TargetId) is { } seller
                    && (seller.Inventory.GetItem(step.SubjectId!, step.ItemLevel) is { Locked: true }
                        || SellItem(party.Id, seller, step.SubjectId!, step.ItemLevel, step.Amount));
            case PartyPlanAction.Gossip:
                var gossip = Gossip(party.Id, step.TargetId!);
                RecordActivity(party, ActivityEventKind.Gossip, subject: gossip ?? "No information obtained.");
                return true;
            case PartyPlanAction.Loot:
                return CollectGroundLoot(party.Id);
            case PartyPlanAction.Revive:
                return ReviveHero(party.Id);
            default:
                return false;
        }
    }

    private static void CompletePlanStep(GameParty party)
    {
        if (party.Plan is { Status: PartyPlanStatus.Running, IsWorking: true } plan)
        {
            var completed = plan.CompletedSteps + 1;
            party.Plan = plan with
            {
                CompletedSteps = completed,
                IsWorking = false,
                Status = completed == plan.Steps.Count ? PartyPlanStatus.Completed : PartyPlanStatus.Running
            };
        }
    }

    private static PartyActionState? CompleteCurrentActionIfFinished(GameParty party, int currentItemQuantity = 0)
    {
        var completed = party.ActionQueue.CompleteCurrentIfFinished(currentItemQuantity);
        if (completed is not null)
        {
            CompletePlanStep(party);
        }
        return completed;
    }

    private static float LimitToActionTime(PartyActionState action, float deltaTime) =>
        action.Request is { EndType: PartyActionEndType.ByTime, EndTime: { } endTime }
        ? (float)Math.Min(deltaTime, Math.Max(0, endTime - action.PassedTime))
        : deltaTime;
}
