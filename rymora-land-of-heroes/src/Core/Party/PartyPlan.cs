using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Housing;

namespace RymoraLandOfHeroes.Core.Party;

public enum PartyPlanStatus { Draft, Running, Completed, Stopped }

public enum PartyPlanAction { Travel, Gather, Explore, Rest, Train, Craft, Sell, Gossip, Loot, Revive, Tame, TrainAnimal, UseItem, EmptyBackpack, Build, Deposit, BuyPermit }

/// <summary>How much of a stack a Sell step sells (Ramiro, 2026-12-28).</summary>
public enum SaleMode
{
    /// <summary>The step's amount, or what there is when the hero carries less.</summary>
    Units,
    All,

    /// <summary>Whatever goes above the step's amount, which stays in the backpack.</summary>
    KeepUnits
}

/// <summary>
/// One action of a plan or of a macro, which offer the same actions (Ramiro, 2026-12-28). Which fields it uses depends on
/// the <paramref name="Action"/>. A step that names no hero comes from a save made before heroes were chosen.
/// </summary>
public sealed record PartyPlanStep(
    PartyPlanAction Action,
    TilePosition? Destination = null,
    PartyActionType? Gathering = null,
    int Amount = 0,
    bool Cautious = false,
    string? TargetId = null,
    string? SubjectId = null,
    int ItemLevel = 0,
    CraftingOrder? Crafting = null,
    string? HeroId = null,
    SaleMode Sale = SaleMode.Units,
    IReadOnlyList<BackpackCondition>? Discards = null,
    MaterialItem? Material = null,
    bool Mounted = false)
{
    internal bool IsValid() => Action switch
    {
        PartyPlanAction.Travel => Destination is not null,
        PartyPlanAction.Gather => Gathering is { } type && GatheringAction.IsGathering(type) && Amount >= 0,
        PartyPlanAction.Explore or PartyPlanAction.Rest => Amount >= 0,
        PartyPlanAction.TrainAnimal => AnimalFocus.TryParse(TargetId, out _) && Amount >= 0,
        PartyPlanAction.Train => HasTarget && !string.IsNullOrWhiteSpace(SubjectId) && !string.IsNullOrWhiteSpace(HeroId),
        PartyPlanAction.Craft => Crafting?.IsValid() == true && Amount > 0,
        PartyPlanAction.Sell => HasItem && Enum.IsDefined(Sale) && (Sale == SaleMode.All || Amount > 0),
        PartyPlanAction.UseItem => HasItem,
        PartyPlanAction.EmptyBackpack => BackpackEmptying.AreValid(Discards),
        PartyPlanAction.Gossip => HasTarget,
        PartyPlanAction.Build => Enum.TryParse<HousePart>(TargetId, out _) && Amount >= 0 && !string.IsNullOrWhiteSpace(HeroId),
        PartyPlanAction.Deposit => HasItem && HasTarget && !string.IsNullOrWhiteSpace(HeroId) && Enum.IsDefined(Sale) && (Sale == SaleMode.All || Amount > 0),
        PartyPlanAction.BuyPermit => HasTarget,
        PartyPlanAction.Loot or PartyPlanAction.Revive or PartyPlanAction.Tame => true,
        _ => false
    };

    /// <summary>Whether the action repeats a cycle, such as gathering or one Gossip test, and its <see cref="Amount"/> counts how many.</summary>
    [JsonIgnore]
    public bool RunsInCycles => Action is PartyPlanAction.Gather or PartyPlanAction.Tame or PartyPlanAction.TrainAnimal or PartyPlanAction.Craft
        or PartyPlanAction.Gossip or PartyPlanAction.Build;

    /// <summary>Whether the action goes on for a time and its <see cref="Amount"/> counts the seconds.</summary>
    [JsonIgnore]
    public bool RunsForTime => Action is PartyPlanAction.Explore or PartyPlanAction.Rest;

    /// <summary>
    /// Gathering, training the animal, exploring and resting take an optional <see cref="Amount"/>. Without one (0) the step goes on
    /// until the player stops it, like the same action started outside a plan, or until it can't go on.
    /// </summary>
    [JsonIgnore]
    public bool IsUnlimited => (RunsForTime || Action is PartyPlanAction.Gather or PartyPlanAction.TrainAnimal or PartyPlanAction.Build) && Amount == 0;

    /// <summary>Whether only the player ends the step, so nothing can follow it. Gathering ends by itself, such as with a full backpack.</summary>
    [JsonIgnore]
    public bool NeverEnds => RunsForTime && IsUnlimited;

    /// <summary>How many of the <paramref name="carried"/> units a Sell step sells.</summary>
    public int UnitsToSell(int carried) => Sale switch
    {
        SaleMode.All => carried,
        SaleMode.KeepUnits => Math.Max(0, carried - Amount),
        _ => Math.Min(Amount, carried)
    };

    private bool HasItem => !string.IsNullOrWhiteSpace(SubjectId) && ItemLevel > 0;

    private bool HasTarget => !string.IsNullOrWhiteSpace(TargetId);
}

public sealed record PartyPlan(
    TilePosition Origin,
    IReadOnlyList<PartyPlanStep> Steps,
    bool Cautious,
    PartyPlanStatus Status = PartyPlanStatus.Draft,
    int CompletedSteps = 0,
    bool IsWorking = false,
    string? Message = null,
    IReadOnlyList<int>? SkippedSteps = null,
    bool Mounted = false)
{
    /// <summary>Whether the step was passed over because it couldn't be done.</summary>
    public bool WasSkipped(int stepIndex) => SkippedSteps?.Contains(stepIndex) == true;

    public TilePosition PositionBefore(int stepIndex)
    {
        for (var index = stepIndex - 1; index >= 0; index--)
        {
            if (Steps[index] is { Action: PartyPlanAction.Travel, Destination: { } destination })
            {
                return destination;
            }
        }

        return Origin;
    }
}
