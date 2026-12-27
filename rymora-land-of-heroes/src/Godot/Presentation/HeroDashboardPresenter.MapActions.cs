using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// The menu that opens beside a click on the travel map. Picking an action there plans a trip to the tile followed
/// by the action and runs the plan at once; a party already standing there just starts the action.
/// </summary>
public partial class HeroDashboardPresenter
{
    /// <summary>A plan the map built for a screen (Masters, workshop) that still has to pick the step; it runs once the screen closes.</summary>
    private sealed record PendingMapPlan(string PartyId, int StepsBeforeScreen);

    private MapActionMenu _mapMenu = null!;
    private AcceptDialog _noticeDialog = null!;
    private readonly PickerModal _stackPicker = new();
    private PendingMapPlan? _pendingMapPlan;
    private bool _canChooseActivity;
    private bool _canTravelNow;

    private void ConfigureMapActions()
    {
        _mapMenu = new MapActionMenu();
        _noticeDialog = new AcceptDialog { Title = "Action unavailable", DialogAutowrap = true, Exclusive = true };
        AddChild(_mapMenu);
        AddChild(_noticeDialog);
        AddChild(_stackPicker);
        _travelMap.TileClicked += OpenMapMenu;
    }

    private void OpenMapMenu(TilePosition destination, Vector2I screenPosition)
    {
        if (_application.Parties.Selected is not { } party)
        {
            return;
        }

        var access = _travelMap.AccessTo(destination);
        var choices = access.Kind is TileAccessKind.Blocked or TileAccessKind.NoRoute
            ? []
            : BuildMapChoices(party, destination, access);
        _mapMenu.Open(LocationName(destination), DescribeMapAccess(party, access), choices, screenPosition);
    }

    private string DescribeMapAccess(GameParty party, TileAccess access)
    {
        var drafting = party.Plan?.Status == PartyPlanStatus.Draft;
        return access.Kind switch
        {
            TileAccessKind.Blocked => "Blocked",
            TileAccessKind.NoRoute => "No route",
            TileAccessKind.Here => drafting ? "Planned location" : "Current location",
            _ when !drafting && !_canTravelNow => "Finish or stop the current activity to give new orders.",
            _ => FormatTime(access.TravelSeconds)
        };
    }

    private List<MapActionChoice> BuildMapChoices(GameParty party, TilePosition destination, TileAccess access)
    {
        var choices = new List<MapActionChoice>();
        if (access.Kind == TileAccessKind.Reachable)
        {
            var drafting = party.Plan?.Status == PartyPlanStatus.Draft;
            choices.Add(new MapActionChoice(drafting ? "Add travel" : "Travel here", null, () => StartTravel(party, destination), _canTravelNow));
        }

        if (party.IsDefeated)
        {
            AddMapReviveChoice(choices, party, destination, access);
            return choices;
        }

        var knowsPlace = _application.KnowsPlace(party.Id, destination);
        var showServices = knowsPlace || destination == party.Position;
        var canAct = _canChooseActivity && (access.Kind == TileAccessKind.Here || _canTravelNow);
        var activities = new List<(string Category, int Level, MapActionChoice Choice)>();
        void Add(string category, string title, string? detail, Action pick, bool enabled = true, int level = 0) =>
            activities.Add((category, level, new MapActionChoice(title, detail, pick, canAct && enabled)));

        AddMapGroundLoot(Add, showServices, destination);
        AddMapRest(Add, party, showServices, destination, access);
        AddMapSales(Add, party, showServices, destination);
        AddMapGathering(Add, party, destination, access);
        AddMapAnimals(Add, party, destination, access);
        AddMapServices(Add, showServices, destination);
        AddMapExplore(Add, party, destination, access);

        choices.AddRange(activities
            .OrderBy(activity => activity.Category, DisplayOrder.NameComparer)
            .ThenBy(activity => activity.Level)
            .ThenBy(activity => activity.Choice.Title, DisplayOrder.NameComparer)
            .Select(activity => activity.Choice));
        if (showServices)
        {
            AddMapReviveChoice(choices, party, destination, access);
        }

        return choices;
    }

    private delegate void AddMapActivity(string category, string title, string? detail, Action pick, bool enabled = true, int level = 0);

    private void AddMapGroundLoot(AddMapActivity add, bool showServices, TilePosition destination)
    {
        if (!showServices || _application.Ground.At(destination, _application.PlayTimeSeconds).Count == 0)
        {
            return;
        }

        add("Ground loot", "Collect ground loot", null,
            () => RunMapActivity(destination, new PartyPlanStep(PartyPlanAction.Loot), () => StartActivity(_application.CollectGroundLoot)));
    }

    private void AddMapRest(AddMapActivity add, GameParty party, bool showServices, TilePosition destination, TileAccess access)
    {
        if (!ListsRest(destination, showServices) || !_application.CanRestAt(party.Id, destination))
        {
            return;
        }

        var detail = DescribeRest(party, destination);
        add("Rest", "Rest", detail.Length > 0 ? detail : null,
            () => RunMapActivity(destination, new PartyPlanStep(PartyPlanAction.Rest), () => StartActivity(_application.StartRestingActivity), RestPrompt),
            !IsRunningHere(party, access, PartyActionType.Rest));
    }

    private void AddMapSales(AddMapActivity add, GameParty party, bool showServices, TilePosition destination)
    {
        if (!showServices || !_application.World.HasMerchant(destination))
        {
            return;
        }

        var stacks = party.Members
            .SelectMany(member => DisplayOrder.ByLevel(member.Inventory.Items, item => item.Level, ItemName).Select(item => new SaleItem(member, item)))
            .Where(sale => !sale.Item.Locked && _application.FindBuyer(destination, sale.Item) is not null)
            .ToArray();
        if (stacks.Length > 0)
        {
            add("Sell items", "Sell items", stacks.Length == 1 ? "1 stack" : $"{stacks.Length} stacks", () => ChooseMapSale(destination, stacks));
        }
    }

    private void ChooseMapSale(TilePosition destination, IReadOnlyList<SaleItem> stacks)
    {
        var showSeller = stacks.Select(sale => sale.Seller).Distinct().Count() > 1;
        var choices = stacks.Select((sale, index) =>
        {
            var price = _application.Pricing.GetPrice(sale.Item, sale.Item.Quantity);
            var buyer = _application.FindBuyer(destination, sale.Item)!.Name;
            return new PickerChoice(index.ToString(), $"{ItemName(sale.Item)}  ×{sale.Item.Quantity:N0}",
                $"{CoinLabels.Format(price, _application.Config.Currency)} · {buyer}{(showSeller ? $" · {sale.Seller.Name}" : "")}");
        }).ToArray();
        _stackPicker.Open("Sell items", choices, selectedId: null, picked =>
        {
            var (seller, item) = stacks[int.Parse(picked!)];
            RunMapActivity(destination,
                new PartyPlanStep(PartyPlanAction.Sell, Amount: item.Quantity, TargetId: seller.Id,
                    SubjectId: string.IsNullOrWhiteSpace(item.Id) ? item.Name : item.Id, ItemLevel: item.Level),
                () => StartActivity(id => _application.SellItem(id, seller, item.Name, item.Level, item.Quantity)));
        });
    }

    private void AddMapGathering(AddMapActivity add, GameParty party, TilePosition destination, TileAccess access)
    {
        foreach (var (action, title, _) in GatheringKinds)
        {
            if (_application.World.GetHazardTable(destination, action) is null)
            {
                continue;
            }

            add(title, title, null, () => ChooseGatherer(title, destination, action, heroId => RunMapActivity(destination,
                    new PartyPlanStep(PartyPlanAction.Gather, Gathering: action, Cautious: _cautious.ButtonPressed, HeroId: heroId),
                    () => StartActivity(id => _application.StartGatheringActivity(id, heroId, action, null, _cautious.ButtonPressed)),
                    GatherPrompt(title))),
                !IsRunningHere(party, access, action));
        }
    }

    private void AddMapAnimals(AddMapActivity add, GameParty party, TilePosition destination, TileAccess access)
    {
        if (_application.IsTamingAvailableAt(destination))
        {
            add("Animal taming", "Animal taming", party.IsAnimalOwned ? "Release your animal first" : null,
                () => ChooseTamer(party, heroId => RunMapActivity(destination,
                    new PartyPlanStep(PartyPlanAction.Tame, Cautious: _cautious.ButtonPressed, HeroId: heroId),
                    () => StartActivity(id => _application.StartTamingActivity(id, heroId, _cautious.ButtonPressed)))),
                !party.IsAnimalOwned && !IsRunningHere(party, access, PartyActionType.Tame));
        }

        if (party.Animal is { } animal && party.AnimalOwner is { } owner && _application.CanTrainAt(destination))
        {
            var atHighestLevel = _application.IsAtHighestLevel(animal);
            var summary = $"{animal.Creature.Name} · Level {animal.Level}";
            add("Animal training", "Animal training", atHighestLevel ? $"{summary} · Highest level" : DescribeTraining(animal, summary),
                () => ChooseFocus(animal, focus => RunMapActivity(destination,
                    new PartyPlanStep(PartyPlanAction.TrainAnimal, TargetId: focus.Id, HeroId: owner.Id),
                    () => StartActivity(id => _application.StartAnimalTrainingActivity(id, owner.Id, focus)), TrainAnimalPrompt)),
                !atHighestLevel && !IsRunningHere(party, access, PartyActionType.TrainAnimal));
        }
    }

    private void AddMapServices(AddMapActivity add, bool showServices, TilePosition destination)
    {
        if (!showServices)
        {
            return;
        }

        if (_application.World.GetMasters(destination) is { Count: > 0 } masters)
        {
            var names = string.Join(", ", DisplayOrder.ByName(masters, master => master.Name).Select(master => master.Name));
            add("Training", "Training", names, () => OpenMapScreen(destination, OpenMasters));
        }

        foreach (var tavern in _application.World.GetTaverns(destination))
        {
            add("Tavern", tavern.Name, "Gossip",
                () => RunMapActivity(destination, new PartyPlanStep(PartyPlanAction.Gossip, TargetId: tavern.Id), () => ShowGossip(tavern.Id)),
                tavern.Gossips is { Count: > 0 });
        }

        foreach (var workshop in Enum.GetValues<Workshop>())
        {
            if (_application.World.GetWorkshops(destination, workshop) is { Count: > 0 } workshops)
            {
                var names = string.Join(", ", DisplayOrder.ByName(workshops, entry => entry.Name).Select(entry => entry.Name));
                add(HeroStatusLabels.Skill(workshop.Skill()), HeroStatusLabels.Skill(workshop.Skill()), names,
                    () => OpenMapScreen(destination, () => OpenWorkshop(workshop)));
            }
        }
    }

    private void AddMapExplore(AddMapActivity add, GameParty party, TilePosition destination, TileAccess access)
    {
        if (!_application.CanExplorePlace(party.Id, destination))
        {
            return;
        }

        add("Surroundings", "Explore surroundings", null,
            () => RunMapActivity(destination, new PartyPlanStep(PartyPlanAction.Explore), () => StartActivity(_application.StartExplorationActivity), ExplorePrompt),
            !IsRunningHere(party, access, PartyActionType.Explore) && !_application.IsOverloaded(party.Id));
    }

    private void AddMapReviveChoice(List<MapActionChoice> choices, GameParty party, TilePosition destination, TileAccess access)
    {
        var fallen = party.Members.FirstOrDefault(member => !member.IsAlive && member.MaxLife > 0);
        var here = access.Kind == TileAccessKind.Here;
        if (fallen is null || !_application.World.HasChurch(destination) || !_application.KnowsPlace(party.Id, destination)
            || (party.IsDefeated && !here))
        {
            return;
        }

        var title = party.Members.Count > 1 ? $"Revive {fallen.Name} at the church" : "Revive at the church";
        var drafting = party.Plan?.Status == PartyPlanStatus.Draft;
        var canRevive = drafting ? _canChooseActivity
            : here ? _application.CanReviveHero(party.Id)
            : _canChooseActivity && _canTravelNow;
        choices.Add(new MapActionChoice(drafting ? $"Add revival for {fallen.Name}" : title, null,
            () => RunMapActivity(destination, new PartyPlanStep(PartyPlanAction.Revive), () => StartActivity(_application.ReviveHero)), canRevive));
    }

    /// <summary>A gathering, rest or exploration the party is already doing where it stands is not offered again.</summary>
    private bool IsRunningHere(GameParty party, TileAccess access, PartyActionType action) =>
        party.Plan?.Status != PartyPlanStatus.Draft && access.Kind == TileAccessKind.Here
        && party.ActionQueue.CurrentOrNextRequest?.ActionType == action;

    /// <summary>True when the party stands at <paramref name="destination"/> and is not planning: the activity starts directly, with no trip.</summary>
    private bool StartsDirectly(TilePosition destination) =>
        _application.Parties.Selected is { } party && party.Plan?.Status != PartyPlanStatus.Draft && destination == party.Position;

    private void RunMapActivity(TilePosition destination, PartyPlanStep step, Action startHere, AmountPrompt? prompt = null)
    {
        if (StartsDirectly(destination))
        {
            startHere();
        }
        else if (prompt is { } ask)
        {
            ConfigurePlanAmount(step, ask, configured => CommitMapStep(destination, configured));
        }
        else
        {
            CommitMapStep(destination, step);
        }
    }

    /// <summary>Plans the trip and the step; unless the player was already drafting a plan, runs it at once.</summary>
    private void CommitMapStep(TilePosition destination, PartyPlanStep step)
    {
        if (_application.Parties.Selected is not { } party)
        {
            return;
        }

        var drafting = party.Plan?.Status == PartyPlanStatus.Draft;
        if (!PlanMapSteps(party, destination, step))
        {
            return;
        }

        if (!drafting && !_application.ExecutePlan(party.Id))
        {
            _application.DiscardPlan(party.Id);
            ShowNotice("The party can't start this right now.");
            return;
        }
    }

    /// <summary>Opens a screen (Masters, workshop) where the player picks the step; the trip there is planned first.</summary>
    private void OpenMapScreen(TilePosition destination, Action open)
    {
        if (_application.Parties.Selected is not { } party)
        {
            return;
        }

        if (!StartsDirectly(destination))
        {
            var drafting = party.Plan?.Status == PartyPlanStatus.Draft;
            if (!PlanMapSteps(party, destination, null))
            {
                return;
            }

            _pendingMapPlan = drafting ? null : new PendingMapPlan(party.Id, party.Plan!.Steps.Count);
        }

        open();
    }

    /// <summary>Runs the plan the map built for a screen if the player picked a step there, and drops it otherwise.</summary>
    private void FinishMapPlan()
    {
        if (_pendingMapPlan is not { } pending)
        {
            return;
        }

        _pendingMapPlan = null;
        var party = _application.Parties.Get(pending.PartyId);
        var picked = party.Plan is { Status: PartyPlanStatus.Draft } plan && plan.Steps.Count > pending.StepsBeforeScreen;
        if (picked && _application.ExecutePlan(party.Id))
        {
            return;
        }

        _application.DiscardPlan(party.Id);
        if (picked)
        {
            ShowNotice("The party can't start this right now.");
        }
    }

    /// <summary>Adds the trip (when the tile is not where the plan already stands) and the step to the plan, opening one if there is none.</summary>
    private bool PlanMapSteps(GameParty party, TilePosition destination, PartyPlanStep? step)
    {
        var startedHere = party.Plan?.Status != PartyPlanStatus.Draft;
        if (startedHere && !_application.BeginPlan(party.Id))
        {
            ShowNotice("The party can't plan right now.");
            return false;
        }

        var stepsBefore = party.Plan!.Steps.Count;
        var added = destination == _application.GetActivityPosition(party.Id)
            || _application.AddPlanStep(party.Id, new PartyPlanStep(PartyPlanAction.Travel, destination, Cautious: _cautious.ButtonPressed));
        added = added && (step is null || _application.AddPlanStep(party.Id, step));
        if (added)
        {
            return true;
        }

        var message = party.Plan?.Message ?? "There is no route to that tile.";
        if (startedHere)
        {
            _application.DiscardPlan(party.Id);
        }
        else
        {
            while (party.Plan!.Steps.Count > stepsBefore)
            {
                _application.UndoPlanStep(party.Id);
            }
        }

        ShowNotice(message);
        return false;
    }

    private void ShowNotice(string message)
    {
        _noticeDialog.DialogText = message;
        _noticeDialog.PopupCentered(new Vector2I(420, 120));
    }
}
