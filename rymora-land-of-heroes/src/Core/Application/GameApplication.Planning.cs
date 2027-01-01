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
        party.Plan = new PartyPlan(origin, [], party.CautiousMode, Mounted: party.MountedMode);
        return true;
    }

    public bool AddPlanStep(string partyId, PartyPlanStep step)
    {
        var party = Parties.Get(partyId);
        if (party.Plan is not { Status: PartyPlanStatus.Draft } plan || !step.IsValid())
        {
            return false;
        }

        if (plan.Steps.Count > 0 && plan.Steps[^1].NeverEnds)
        {
            party.Plan = plan with { Message = "Nothing can follow an action with no duration: it only ends when you stop it." };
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
            PartyPlanAction.Gossip => IsPlannedHeroInParty(party, step.HeroId) && HasGossip(position, step.TargetId!),
            PartyPlanAction.Build => IsPlannedHeroInParty(party, step.HeroId) && CanPlanBuild(position, step.TargetId!),
            PartyPlanAction.Deposit => party.ItemCarriers.Any(carrier => carrier.Id == step.HeroId) && CanPlanDeposit(position, step.TargetId!),
            PartyPlanAction.BuyPermit => World.SellsHousePermits(position) && FindHouseType(step.TargetId)?.PermitPrice is not null,
            PartyPlanAction.UseItem => IsPlannedHeroInParty(party, step.HeroId),
            PartyPlanAction.Loot or PartyPlanAction.EmptyBackpack => true,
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

    public void SetPlanMountedMode(string partyId, bool enabled)
    {
        var party = Parties.Get(partyId);
        if (party.Plan is { Status: PartyPlanStatus.Draft } plan)
        {
            party.Plan = plan with { Mounted = enabled };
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
            SkipPlanStep(party, "it ended before it could finish.");
            return;
        }

        if (!CanStartLocalActivity(party))
        {
            StopPlanAndProgram(party, PartyBusyRefusal);
            return;
        }

        var refusal = StartStep(party, plan.Steps[plan.CompletedSteps]);
        party.Plan = plan with { IsWorking = true };
        if (refusal is not null)
        {
            SkipPlanStep(party, refusal);
        }
        else if (party.ActionQueue.IsIdle)
        {
            CompletePlanStep(party);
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

    /// <summary>Passes over the step the plan is at, which can't be done or can't go on, telling why, and goes on with the next one.</summary>
    private static void SkipPlanStep(GameParty party, string reason)
    {
        if (party.Plan is { Status: PartyPlanStatus.Running, IsWorking: true } plan)
        {
            party.Plan = plan with
            {
                SkippedSteps = [.. plan.SkippedSteps ?? [], plan.CompletedSteps],
                Message = $"Step {plan.CompletedSteps + 1} skipped: {reason}"
            };
            CompletePlanStep(party);
        }
    }

    private static float LimitToActionTime(PartyActionState action, float deltaTime) =>
        action.Request is { EndType: PartyActionEndType.ByTime, EndTime: { } endTime }
        ? (float)Math.Min(deltaTime, Math.Max(0, endTime - action.PassedTime))
        : deltaTime;
}
