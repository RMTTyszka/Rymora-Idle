using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Training;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>
/// The one way an action starts and ends, whoever asks for it: the player, a step of a plan or a step of a macro (Ramiro,
/// 2026-12-28: running an action by a plan or by a macro has to be the same thing in the end). Each action has one method that
/// checks it where the party stands and starts it; plans and macros share the same steps and only say which one comes next.
/// </summary>
public sealed partial class GameApplication
{
    private const string PartyBusyRefusal = "Party cannot run map actions.";
    private const string OverloadedRefusal = "A hero in the party is carrying too much weight to move.";

    /// <summary>
    /// What came out of asking for an action: the <see cref="Request"/> that takes time to run, nothing when it was done at once, or
    /// the <see cref="Refusal"/> that tells why it can't be done. <see cref="Accepted"/> runs when the request enters the queue.
    /// </summary>
    private readonly record struct ActionStart(PartyActionRequest? Request = null, string? Refusal = null, Action? Accepted = null)
    {
        public static ActionStart Done => default;

        public static ActionStart Refused(string reason) => new(Refusal: reason);
    }

    /// <summary>
    /// Starts the next <paramref name="step"/> of a plan or, when it has an <paramref name="automationActionId"/>, of a macro. Returns
    /// why it can't be done, or null when it started. An action done at once leaves the queue idle.
    /// </summary>
    private string? StartStep(GameParty party, PartyPlanStep step, string? automationActionId = null)
    {
        var started = StartOf(party, step);
        if (started.Request is { } request)
        {
            Queue(party, started, request with { AutomationActionId = automationActionId });
        }

        return started.Refusal;
    }

    /// <summary>Starts an action the player asks for now, in place of whatever the party was doing. Returns whether it started.</summary>
    private bool StartManually(GameParty party, Func<ActionStart> start)
    {
        if (!CanStartLocalActivity(party))
        {
            return false;
        }

        var started = start();
        if (started.Request is not { } request)
        {
            return false;
        }

        ClearActionQueueForManualAction(party.Id);
        Queue(party, started, request with { RecordingId = party.Automation.Recording?.Id });
        return true;
    }

    private static void Queue(GameParty party, ActionStart started, PartyActionRequest request)
    {
        started.Accepted?.Invoke();
        party.ActionQueue.Enqueue(request);
    }

    /// <summary>Tells the plan or the macro that asked for <paramref name="completed"/> that it is over.</summary>
    private static PartyActionState? NotifyCompleted(GameParty party, PartyActionState? completed)
    {
        if (completed is null)
        {
            return null;
        }

        CompletePlanStep(party);
        if (completed.Request.AutomationActionId is { } executionId)
        {
            party.Automation.Runner.CompleteAction(executionId, completed.PassedTime);
        }

        return completed;
    }

    private static PartyActionState? CompleteCurrentActionIfFinished(GameParty party, int currentItemQuantity = 0) =>
        NotifyCompleted(party, party.ActionQueue.CompleteCurrentIfFinished(currentItemQuantity));

    /// <summary>Ends the current action whatever its end rule says, as when it has what it came for.</summary>
    private static void FinishCurrentAction(GameParty party) => NotifyCompleted(party, party.ActionQueue.CompleteCurrent());

    /// <summary>
    /// Gives up the current action, which can no longer be done. The plan or the program it belongs to passes over it and goes on:
    /// an action that doesn't work out never blocks the next ones (Ramiro, 2026-12-28).
    /// </summary>
    private static void GiveUpCurrentAction(GameParty party, string reason)
    {
        var current = party.ActionQueue.Current;
        party.ActionQueue.Clear();
        SkipPlanStep(party, reason);
        if (current?.Request.AutomationActionId is not null)
        {
            party.Automation.Runner.SkipAction(reason, current.PassedTime);
        }
    }

    /// <summary>Stops the plan and the program of a party that can't act at all, such as a defeated one.</summary>
    private static void StopPlanAndProgram(GameParty party, string reason)
    {
        party.ActionQueue.Clear();
        StopRunningPlan(party, reason);
        if (party.Automation.Runner.State is not (ProgramRunnerState.Idle or ProgramRunnerState.Error))
        {
            party.Automation.Runner.Fail(reason);
        }
    }

    /// <summary>Exploring and resting have no cycle to finish, so they end as soon as the program wants to pause or stop.</summary>
    private static bool EndsForProgram(GameParty party, PartyActionRequest request) =>
        party.Automation.Runner.IsEnding && request is
        {
            AutomationActionId: not null,
            EndType: PartyActionEndType.ByTime or PartyActionEndType.UntilStopped
        };

    private ActionStart StartOf(GameParty party, PartyPlanStep step) => step.Action switch
    {
        PartyPlanAction.Travel => StartOfTravel(party, step.Destination!.Value, step.Cautious, step.Mounted),
        PartyPlanAction.Gather => StartOfGathering(party, step.Gathering!.Value, step.HeroId, step.Material, step.Amount, step.Cautious),
        PartyPlanAction.Tame => StartOfTaming(party, step.HeroId, step.Cautious),
        PartyPlanAction.TrainAnimal => StartOfAnimalTraining(party, step.HeroId, step.TargetId, step.Amount),
        PartyPlanAction.Explore => StartOfExploration(party, step.Amount),
        PartyPlanAction.Rest => StartOfRest(party, step.Amount),
        PartyPlanAction.Train => StartOfTraining(party, step.HeroId!, step.TargetId!, step.SubjectId!),
        PartyPlanAction.Craft => StartOfCrafting(party, step.HeroId, step.Crafting!, step.Amount),
        PartyPlanAction.Sell => Sell(party, step),
        PartyPlanAction.Gossip => StartOfGossip(party, step.HeroId, step.TargetId!, step.Amount),
        PartyPlanAction.Build => StartOfBuilding(party, step.HeroId, step.TargetId!, step.Amount),
        PartyPlanAction.Deposit => Deposit(party, step),
        PartyPlanAction.BuyPermit => BuyPermit(party, step.TargetId!),
        PartyPlanAction.Loot => CollectGroundLoot(party) ? ActionStart.Done : ActionStart.Refused("There is no loot here the party can carry."),
        PartyPlanAction.Revive => ReviveHero(party) ? ActionStart.Done : ActionStart.Refused("There is no hero to revive here."),
        PartyPlanAction.UseItem => UseItem(party, step.HeroId, step.SubjectId!, step.ItemLevel),
        PartyPlanAction.EmptyBackpack => EmptyBackpacks(party, step.Discards!),
        _ => throw new ArgumentOutOfRangeException(nameof(step), step.Action, "Unknown action.")
    };

    private ActionStart StartOfTravel(GameParty party, TilePosition destination, bool cautious, bool mounted)
    {
        if (destination == party.Position)
        {
            return ActionStart.Done;
        }

        if (IsImmobile(party, mounted))
        {
            return ActionStart.Refused(OverloadedRefusal);
        }

        return PlanTravelFrom(party.Position, destination) is { } travel
            ? new ActionStart(travel with { Cautious = cautious, Mounted = mounted })
            : ActionStart.Refused($"No path to destination ({destination.X}, {destination.Y}).");
    }

    /// <param name="material">The material to gather, or null where the tile decides it.</param>
    /// <param name="cycles">How many cycles to gather for, or 0 to gather until stopped.</param>
    private ActionStart StartOfGathering(GameParty party, PartyActionType action, string? heroId, MaterialItem? material, int cycles, bool cautious)
    {
        var verb = GatheringAction.For(action).Verb;
        if (!CanGatherAt(party.Position, action, material is null ? null : ContentKey.Of(material), material?.Level))
        {
            return ActionStart.Refused($"Party cannot {verb} at ({party.Position.X}, {party.Position.Y}).");
        }

        if (FindLivingMember(party, HeroIdOrLeader(party, heroId)) is not { } gatherer)
        {
            return ActionStart.Refused($"The hero who should {verb} is not in the party or cannot act.");
        }

        if (material is null ? !CanCarryGathered(gatherer, party.Position, action) : !CanReceive(gatherer, material.Weight))
        {
            return ActionStart.Refused(FullBackpackRefusal(gatherer));
        }

        return new ActionStart(new PartyActionRequest(action, EndTypeOf(cycles, PartyActionEndType.ByCount),
            Config.Collection.GetGatheringActionTime(action), LimitCount: LimitOf(cycles),
            ItemName: material?.Name, ItemLevel: material?.Level, ItemWeight: material?.Weight, ItemId: material?.Id,
            IsDirectGathering: true, Cautious: cautious, HeroId: gatherer.Id));
    }

    private ActionStart StartOfTaming(GameParty party, string? heroId, bool cautious) =>
        FindLivingMember(party, HeroIdOrLeader(party, heroId)) is { } tamer && CanTameAt(party.Position)
            ? new ActionStart(new PartyActionRequest(PartyActionType.Tame, PartyActionEndType.ByCount, Config.Animals.TamingActionTime,
                LimitCount: 1, Cautious: cautious, HeroId: tamer.Id))
            : ActionStart.Refused("There is no animal to tame here.");

    /// <param name="points">How many points to give the animal, or 0 to train until stopped.</param>
    private ActionStart StartOfAnimalTraining(GameParty party, string? heroId, string? focusId, int points) =>
        FindLivingMember(party, HeroIdOrLeader(party, heroId)) is { Companion: { } animal } trainer && !IsAtHighestLevel(animal)
            && AnimalFocus.TryParse(focusId, out _) && CanTrainAt(party.Position)
            ? new ActionStart(new PartyActionRequest(PartyActionType.TrainAnimal, EndTypeOf(points, PartyActionEndType.ByCount),
                Config.Animals.TrainingActionTime, LimitCount: LimitOf(points), ItemId: focusId, HeroId: trainer.Id))
            : ActionStart.Refused("The hero can't train an animal here: there is none, it is at the highest level, the skill or attribute to train is unknown, or the house has no stable here.");

    /// <param name="seconds">How long to explore for, or 0 to explore until stopped.</param>
    private ActionStart StartOfExploration(GameParty party, int seconds)
    {
        if (!CanExploreCurrentPlace(party))
        {
            return ActionStart.Refused("There is nothing to explore here.");
        }

        return IsImmobile(party, mounted: false)
            ? ActionStart.Refused(OverloadedRefusal)
            : new ActionStart(new PartyActionRequest(PartyActionType.Explore, EndTypeOf(seconds, PartyActionEndType.ByTime),
                Config.EncounterInterval, EndTime: LimitOf(seconds)));
    }

    /// <param name="seconds">How long to rest for, or 0 to rest until stopped.</param>
    private ActionStart StartOfRest(GameParty party, int seconds) => CanRestAt(party, party.Position)
        ? new ActionStart(new PartyActionRequest(PartyActionType.Rest, EndTypeOf(seconds, PartyActionEndType.ByTime),
            Config.Recovery.RestSpirit.IntervalSeconds, EndTime: LimitOf(seconds)))
        : ActionStart.Refused("The party can't rest here.");

    /// <summary>The lesson is paid when it is accepted.</summary>
    private ActionStart StartOfTraining(GameParty party, string heroId, string masterId, string techniqueId)
    {
        if (GetTrainingAvailability(party.Id, heroId, masterId, techniqueId) != TrainingAvailability.Available
            || FindTechnique(party.Position, masterId, techniqueId) is not { Master: var master, Technique: var technique })
        {
            return ActionStart.Refused("This training is not available.");
        }

        var trainee = FindTrainee(party, heroId)!;
        return new ActionStart(new PartyActionRequest(
                PartyActionType.Train, PartyActionEndType.ByCount, Config.Training.GetTestSeconds(technique.TrainingSeconds),
                LimitCount: Config.Training.RequiredProgress, Lesson: new TrainingLesson(master.Id, master.Name, technique, trainee.Id)),
            Accepted: () =>
            {
                party.TrySpendCoins(technique.Price);
                RecordActivity(party, ActivityEventKind.TrainingStarted, subject: master.Name, coins: technique.Price, actor: trainee);
            });
    }

    private ActionStart StartOfCrafting(GameParty party, string? heroId, CraftingOrder order, int quantity)
    {
        if (quantity <= 0 || HeroIdOrLeader(party, heroId) is not { } crafterId
            || GetCraftingAvailability(party.Id, crafterId, order) != CraftingAvailability.Available)
        {
            return ActionStart.Refused("This can't be crafted now.");
        }

        var crafter = FindLivingMember(party, crafterId)!;
        return new ActionStart(new PartyActionRequest(
                PartyActionType.Craft, PartyActionEndType.ByCount, Config.Crafting.AttemptSeconds,
                LimitCount: Math.Min(quantity, order.CountCraftable(MaterialSourcesOf(crafter))), Crafting: order, HeroId: crafter.Id));
    }

    /// <summary>
    /// The hero listens to the tavern's gossip for the time of one Gossip test, then takes it (Ramiro, 2026-12-28).
    /// </summary>
    /// <param name="tests">How many tests to take; a step that names none takes one.</param>
    private ActionStart StartOfGossip(GameParty party, string? heroId, string tavernId, int tests)
    {
        if (!HasGossip(party.Position, tavernId))
        {
            return ActionStart.Refused("There is no gossip to hear here.");
        }

        return FindLivingMember(party, HeroIdOrLeader(party, heroId)) is { } listener
            ? new ActionStart(new PartyActionRequest(PartyActionType.Gossip, PartyActionEndType.ByCount, Config.Gossip.TestSeconds,
                LimitCount: Math.Max(1, tests), ItemId: tavernId, HeroId: listener.Id))
            : ActionStart.Refused("The hero who should listen is not in the party or cannot act.");
    }

    /// <summary>
    /// The hero or mount the step names sells from its backpack; a step with no seller comes from a macro saved before the choice
    /// existed and sells from every hero and mount of the party.
    /// </summary>
    private ActionStart Sell(GameParty party, PartyPlanStep sale)
    {
        var refusal = "The hero who should sell is not in the party.";
        var sold = false;
        foreach (var seller in party.ItemCarriers.Where(carrier => sale.TargetId is null || carrier.Id == sale.TargetId))
        {
            if (SellFrom(party, seller, sale) is { } reason)
            {
                refusal = reason;
            }
            else
            {
                sold = true;
            }
        }

        return sold ? ActionStart.Done : ActionStart.Refused(refusal);
    }

    /// <summary>Sells what the step takes from the backpack of <paramref name="seller"/>. Returns why nothing was sold, or null.</summary>
    private string? SellFrom(GameParty party, Creature seller, PartyPlanStep sale)
    {
        if (seller.Inventory.GetItem(sale.SubjectId!, sale.ItemLevel) is not { } item)
        {
            return $"{seller.Name} doesn't carry the item to sell.";
        }

        if (item.Locked)
        {
            return $"{item.Name} is locked.";
        }

        var units = sale.UnitsToSell(item.Quantity);
        if (units == 0)
        {
            return $"{seller.Name} has no {item.Name} above the units to keep.";
        }

        if (FindBuyer(party.Position, item) is null)
        {
            return $"No merchant here buys {item.Name}.";
        }

        var coins = Pricing.GetPrice(item, units);
        if (!party.ExchangeItemsForCoins(seller, sale.SubjectId!, sale.ItemLevel, units, coins))
        {
            return $"Couldn't sell {item.Name}.";
        }

        RecordItem(party, ActivityEventKind.ItemSold, item, units, party.Members.FirstOrDefault(hero => hero.Mount == seller) ?? seller, coins);
        return null;
    }

    private static PartyActionEndType EndTypeOf(int limit, PartyActionEndType limited) => limit > 0 ? limited : PartyActionEndType.UntilStopped;

    private static int? LimitOf(int limit) => limit > 0 ? limit : null;

    private static string FullBackpackRefusal(Creature hero) => $"{hero.Name} can't carry anything else.";
}
