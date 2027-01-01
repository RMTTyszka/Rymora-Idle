using System;
using System.Collections.Generic;
using System.Linq;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>How the player reads the steps of plans and macros, which are the same.</summary>
internal sealed class StepLabels(GameApplication application, Func<TilePosition, string> locationName)
{
    /// <summary>A step of a plan, done at <paramref name="position"/>.</summary>
    public string Describe(GameParty party, PartyPlanStep step, TilePosition position) => Describe(party, step, position, AmountOf(step));

    /// <summary>An action of a macro, done at <paramref name="position"/>.</summary>
    public string Describe(GameParty party, MacroAction action, TilePosition position) => Describe(party, action.Step, position,
        action.RepeatModes.Count > 1 ? RepeatPolicyUi.Describe(action.Repeat) : string.Empty);

    /// <summary>The actions of a macro in order, each at the place the travels before it lead to.</summary>
    public IEnumerable<string> DescribeAll(GameParty party, IEnumerable<MacroAction> actions)
    {
        var position = party.Position;
        foreach (var action in actions)
        {
            position = action.Step.Destination ?? position;
            yield return Describe(party, action, position);
        }
    }

    private static string AmountOf(PartyPlanStep step) => step switch
    {
        { NeverEnds: true } => "until stopped",
        { IsUnlimited: true } => "until it can't go on",
        { RunsForTime: true } => $"{step.Amount} s",
        { Action: PartyPlanAction.Gather } => $"{step.Amount} cycles",
        { Action: PartyPlanAction.TrainAnimal } => $"{step.Amount} points",
        { Action: PartyPlanAction.Craft } => step.Amount == int.MaxValue ? "as many as possible" : $"{step.Amount} times",
        { Action: PartyPlanAction.Gossip, Amount: > 1 } => $"{step.Amount} times",
        { Action: PartyPlanAction.Build } => $"{step.Amount} tests",
        _ => string.Empty
    };

    private string Describe(GameParty party, PartyPlanStep step, TilePosition position, string amount) => string.Join(" · ", new[]
    {
        Title(step, position), amount, step.Cautious ? "cautious" : string.Empty,
        step is { Action: PartyPlanAction.Travel, Mounted: true } ? "mounted" : string.Empty, HeroOf(party, step)
    }.Where(part => part.Length > 0));

    private string Title(PartyPlanStep step, TilePosition position) => step.Action switch
    {
        PartyPlanAction.Travel => $"Travel to {locationName(step.Destination!.Value)}",
        PartyPlanAction.Gather when step.Material is { } material => $"{EnumLabels.Words(step.Gathering!.Value)} · {HeroDashboardPresenter.MaterialName(material.Name, material.Kind)}",
        PartyPlanAction.Gather => EnumLabels.Words(step.Gathering!.Value),
        PartyPlanAction.Tame => $"Tame an animal at {locationName(position)}",
        PartyPlanAction.TrainAnimal => $"Train the animal's {EnumLabels.Words(step.TargetId ?? "focus").ToLowerInvariant()}",
        PartyPlanAction.Explore => $"Explore {locationName(position)}",
        PartyPlanAction.Rest => $"Rest at {locationName(position)}",
        PartyPlanAction.Train => DescribeTraining(step, position),
        PartyPlanAction.Craft => $"Craft {HeroDashboardPresenter.CraftedName(step.Crafting!)}",
        PartyPlanAction.Sell => DescribeSale(step),
        PartyPlanAction.UseItem => $"Use {ItemOf(step)}",
        PartyPlanAction.EmptyBackpack => $"Empty backpack · {BackpackLabels.Describe(step.Discards!)}",
        PartyPlanAction.Gossip => $"Gossip at {application.World.GetTaverns(position).FirstOrDefault(tavern => tavern.Id == step.TargetId)?.Name ?? locationName(position)}",
        PartyPlanAction.Build => $"Build {DescribePart(step)} at {locationName(position)}",
        PartyPlanAction.Deposit => DescribeDeposit(step),
        PartyPlanAction.BuyPermit => $"Buy the Building Charter for {application.FindHouseType(step.TargetId)?.Name ?? "a house size"}",
        PartyPlanAction.Loot => $"Collect ground loot at {locationName(position)}",
        PartyPlanAction.Revive => $"Revive at the church in {locationName(position)}",
        _ => EnumLabels.Words(step.Action)
    };

    private string DescribeSale(PartyPlanStep step) => step.Sale switch
    {
        SaleMode.All => $"Sell all {ItemOf(step)}",
        SaleMode.KeepUnits => $"Sell {ItemOf(step)} · keep {step.Amount:N0}",
        _ => $"Sell {step.Amount:N0} × {ItemOf(step)}"
    };

    private static string DescribePart(PartyPlanStep step) =>
        Enum.TryParse<HousePart>(step.TargetId, out var part) ? HouseLabels.Part(part) : "the house";

    private string DescribeDeposit(PartyPlanStep step)
    {
        var destination = string.Equals(step.TargetId, GameApplication.StorageDestination, StringComparison.OrdinalIgnoreCase) ? "the house storage"
            : string.Equals(step.TargetId, GameApplication.FurnitureDestination, StringComparison.OrdinalIgnoreCase) ? "the house furniture"
            : string.Equals(step.TargetId, GameApplication.GardenDestination, StringComparison.OrdinalIgnoreCase) ? "the house garden"
            : $"the house · {DescribePart(step)}";
        return step.Sale switch
        {
            SaleMode.All => $"Deposit all {ItemOf(step)} in {destination}",
            SaleMode.KeepUnits => $"Deposit {ItemOf(step)} in {destination} · keep {step.Amount:N0}",
            _ => $"Deposit {step.Amount:N0} × {ItemOf(step)} in {destination}"
        };
    }

    private string DescribeTraining(PartyPlanStep step, TilePosition position)
    {
        var master = application.World.GetMasters(position).FirstOrDefault(entry => entry.Id == step.TargetId);
        return master?.FindTechnique(step.SubjectId!) is { } technique
            ? $"Train {TrainingLabels.Subject(technique, application.Powers, application.CombatValues)} with {master.Name}"
            : $"Train at {locationName(position)}";
    }

    private string ItemOf(PartyPlanStep step)
    {
        var name = application.FindItem(step.SubjectId!, step.ItemLevel) is { } item ? HeroDashboardPresenter.ItemName(item) : step.SubjectId!;
        return $"{name} (level {step.ItemLevel})";
    }

    /// <summary>The hero of the step. A Sell step names its seller as the target, and one saved without a seller sells from every hero.</summary>
    private static string HeroOf(GameParty party, PartyPlanStep step)
    {
        if (step is { Action: PartyPlanAction.Sell, TargetId: null })
        {
            return "every hero";
        }

        var heroId = step.Action == PartyPlanAction.Sell ? step.TargetId : step.HeroId;
        return party.ItemCarriers.FirstOrDefault(carrier => carrier.Id == heroId)?.Name ?? string.Empty;
    }
}
