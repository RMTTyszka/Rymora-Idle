using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Party;

public enum PartyPlanStatus { Draft, Running, Completed, Stopped }

public enum PartyPlanAction { Travel, Gather, Explore, Rest, Train, Craft, Sell, Gossip, Loot, Revive, Tame, TrainAnimal }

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
    string? HeroId = null)
{
    internal bool IsValid() => Action switch
    {
        PartyPlanAction.Travel => Destination is not null,
        PartyPlanAction.Gather => Gathering is { } type && GatheringAction.IsGathering(type) && Amount >= 0,
        PartyPlanAction.Explore or PartyPlanAction.Rest => Amount >= 0,
        PartyPlanAction.Tame => !string.IsNullOrWhiteSpace(HeroId),
        PartyPlanAction.TrainAnimal => !string.IsNullOrWhiteSpace(HeroId) && AnimalFocus.TryParse(TargetId, out _) && Amount >= 0,
        PartyPlanAction.Train => HasTarget && !string.IsNullOrWhiteSpace(SubjectId) && !string.IsNullOrWhiteSpace(HeroId),
        PartyPlanAction.Craft => Crafting?.IsValid() == true && Amount > 0,
        PartyPlanAction.Sell => HasTarget && !string.IsNullOrWhiteSpace(SubjectId) && ItemLevel > 0 && Amount > 0,
        PartyPlanAction.Gossip => HasTarget,
        PartyPlanAction.Loot or PartyPlanAction.Revive => true,
        _ => false
    };

    /// <summary>
    /// Gathering, exploring and resting take an optional <see cref="Amount"/> (cycles or seconds). Without one (0) the
    /// step goes on until the player stops it, like the same action started outside a plan, so nothing can follow it.
    /// </summary>
    public bool IsUnlimited => Action is PartyPlanAction.Gather or PartyPlanAction.Explore or PartyPlanAction.Rest or PartyPlanAction.TrainAnimal && Amount == 0;

    private bool HasTarget => !string.IsNullOrWhiteSpace(TargetId);
}

public sealed record PartyPlan(
    TilePosition Origin,
    IReadOnlyList<PartyPlanStep> Steps,
    bool Cautious,
    PartyPlanStatus Status = PartyPlanStatus.Draft,
    int CompletedSteps = 0,
    bool IsWorking = false,
    string? Message = null)
{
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
