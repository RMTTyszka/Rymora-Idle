using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Loot;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;
using RymoraLandOfHeroes.GodotAdapter.Content;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

public partial class HeroDashboardPresenter : Control
{
    private readonly Dictionary<string, Button> _heroButtons = new();
    private readonly Dictionary<TilePosition, string> _placeNames = new();
    private readonly HashSet<TilePosition> _reachablePlaces = new();
    private static readonly (PartyActionType Action, string Title, string Verb)[] GatheringKinds =
    [
        (PartyActionType.Mine, "Mining", "Mine"),
        (PartyActionType.CutWood, "Woodcutting", "Cut"),
        (PartyActionType.Hunt, "Hunting", "Hunt"),
        (PartyActionType.Fish, "Fishing", "Fish"),
        (PartyActionType.GatherHerbs, "Herb gathering", "Gather"),
        (PartyActionType.Prospect, "Prospecting", "Prospect"),
        (PartyActionType.TendStable, "Stable", "Collect")
    ];

    private readonly List<(Button Button, PartyActionType Action, string Verb)> _gatherButtons = new();
    private Button? _exploreButton;
    private Button? _restButton;
    private CheckBox _cautious = null!;
    private CheckBox _mounted = null!;
    private readonly List<Button> _saleButtons = new();
    private readonly List<(Button Button, bool HasGossips)> _gossipButtons = new();

    private GameApplication _application = null!;
    private Label _heroName = null!;
    private Label _heroStatus = null!;
    private Label _heroLocation = null!;
    private Label _partyCompanions = null!;
    private Label _heroLife = null!;
    private Label _heroSpiritPoints = null!;
    private ProgressBar _lifeBar = null!;
    private ProgressBar _spiritBar = null!;
    private readonly Label _lastingEffects = new() { ThemeTypeVariation = "SecondaryLabel", AutowrapMode = TextServer.AutowrapMode.WordSmart };
    private PanelContainer _currentActivity = null!;
    private Label _activityDetails = null!;
    private Label _activityAvailability = null!;
    private VBoxContainer _activityList = null!;
    private ProgressBar _cycleBar = null!;
    private HeroInventoryPresenter _inventory = null!;
    private Label _travelBlocked = null!;
    private Button _stopButton = null!;
    private Button _reviveButton = null!;
    private Button _programPlay = null!;
    private Button _programPause = null!;
    private Button _programStop = null!;
    private Button _macrosButton = null!;
    private Button _combatButton = null!;
    private Label _programStatus = null!;
    private MacrosPresenter? _macros;
    private HeroStatusPresenter _status = null!;
    private HeroHistoryPresenter _history = null!;
    private HeroCombatPresenter _combat = null!;
    private HeroPartyPresenter _party = null!;
    private HeroMastersPresenter _masters = null!;
    private HeroBestiaryPresenter _bestiary = null!;
    private HeroWorkshopPresenter _workshop = null!;
    private HeroGossipPresenter _gossip = null!;
    private HeroHousePresenter _house = null!;
    private HeroTravelMapPresenter _travelMap = null!;
    private Control _stage = null!;
    private Control _home = null!;
    private TilePosition? _previewPosition;
    private bool _previewIsPlanning;
    private TilePosition? _activityPosition;
    private bool _activityPlaceKnown;
    private bool _activityShowsServices;
    private bool _activityIsPlanning;
    private string _activityAnimal = string.Empty;
    private string _activityHouse = string.Empty;
    private string _activityRest = string.Empty;
    private IReadOnlyList<SaleItem> _displayedSaleItems = Array.Empty<SaleItem>();
    private IReadOnlyList<GroundLoot> _displayedGroundLoot = Array.Empty<GroundLoot>();
    private Button? _lootButton;
    private Label? _lootDescription;
    private readonly PickerModal _heroPicker = new();

    internal void Bind(GameApplication application, GameContent content, MacrosPresenter? macros, TileMapLayer terrain)
    {
        _application = application;
        _stage = GetNode<Control>("%Stage");
        _home = GetNode<Control>("%Home");
        _heroName = GetNode<Label>("%HeroName");
        _heroStatus = GetNode<Label>("%HeroStatus");
        _heroLocation = GetNode<Label>("%HeroLocation");
        _partyCompanions = GetNode<Label>("%PartyCompanions");
        _heroLife = GetNode<Label>("%HeroLife");
        _heroSpiritPoints = GetNode<Label>("%HeroSpiritPoints");
        _lifeBar = GetNode<ProgressBar>("%LifeBar");
        _spiritBar = GetNode<ProgressBar>("%SpiritBar");
        _spiritBar.AddSibling(_lastingEffects);
        _currentActivity = GetNode<PanelContainer>("%Current");
        _activityDetails = GetNode<Label>("%ActivityDetails");
        _activityAvailability = GetNode<Label>("%ActivityAvailability");
        _activityList = GetNode<VBoxContainer>("%ActivityList");
        _cycleBar = GetNode<ProgressBar>("%CycleBar");
        _travelBlocked = GetNode<Label>("%TravelBlocked");
        _stopButton = GetNode<Button>("%StopActivity");
        _stopButton.Pressed += StopActivity;
        _reviveButton = GetNode<Button>("%ReviveHero");
        _reviveButton.Pressed += () => StartPlannableActivity(new PartyPlanStep(PartyPlanAction.Revive), application.ReviveHero);
        AddChild(_heroPicker);

        var heroList = GetNode<VBoxContainer>("%HeroList");
        var heroSelection = new ButtonGroup();
        foreach (var party in DisplayOrder.ByName(application.Parties.All, party => party.Leader?.Name ?? $"Party {party.Name}"))
        {
            var button = new Button
            {
                Alignment = HorizontalAlignment.Left,
                ButtonGroup = heroSelection,
                CustomMinimumSize = new Vector2(0, 62),
                ToggleMode = true
            };
            button.Pressed += () =>
            {
                LeaveOpenScreens();
                application.SelectParty(party.Id);
                ShowHome();
            };
            heroList.AddChild(button);
            _heroButtons.Add(party.Id, button);
        }

        _cautious = GetNode<CheckBox>("%CautiousMode");
        _cautious.Toggled += enabled =>
        {
            if (_application.Parties.Selected is { } selectedParty)
            {
                if (selectedParty.Plan?.Status == PartyPlanStatus.Draft)
                    _application.SetPlanCautiousMode(selectedParty.Id, enabled);
                else
                    _application.SetCautiousMode(selectedParty.Id, enabled);
            }
        };
        _mounted = GetNode<CheckBox>("%MountedMode");
        _mounted.Toggled += enabled =>
        {
            if (_application.Parties.Selected is { } selectedParty)
            {
                if (enabled && !selectedParty.Mounts.Any())
                {
                    _mounted.SetPressedNoSignal(false);
                    ShowNotice("No hero of this party has a mount. Tame a creature that can be ridden to travel mounted.");
                }
                else if (selectedParty.Plan?.Status == PartyPlanStatus.Draft)
                    _application.SetPlanMountedMode(selectedParty.Id, enabled);
                else
                    _application.SetMountedMode(selectedParty.Id, enabled);
            }
        };
        foreach (var place in content.Places)
        {
            _placeNames.Add(place.Position, place.Name);
        }

        _stepLabels = new StepLabels(application, LocationName);
        ConfigureTravelMap(terrain, content.TerrainTiles);
        ConfigurePlanning();
        ConfigureMacros(macros);
        ConfigureStatus();
        ConfigureHistory();
        ConfigureBestiary(content);
        ConfigureCombat(content);
        ConfigureParty();
        ConfigureMasters();
        ConfigureWorkshop();
        ConfigureGossip();
        ConfigureHouse();
        ConfigureInventory();
        Sync();
    }

    private void ConfigureInventory()
    {
        _inventory = _stage.GetNode<HeroInventoryPresenter>("HeroInventory");
        _inventory.Bind(_application, LocationName);
        RegisterMenuScreen("%InventoryButton", _inventory, _inventory.Open);
    }

    private void ConfigureMasters()
    {
        _masters = _stage.GetNode<HeroMastersPresenter>("HeroMasters");
        _masters.Bind(_application, LocationName);
        _masters.Closed += () =>
        {
            FinishMapPlan();
            ShowHome();
        };
    }

    private void OpenMasters() => OpenScreen(_masters.Open);

    private void ConfigureGossip()
    {
        _gossip = _stage.GetNode<HeroGossipPresenter>("HeroGossip");
        _gossip.Bind(_application, LocationName);
        _gossip.Closed += () =>
        {
            FinishMapPlan();
            ShowHome();
        };
    }

    private void OpenGossip(string tavernId) => OpenScreen(() => _gossip.Open(tavernId));

    private void ConfigureHouse()
    {
        AddChild(_permitPicker);
        _house = _stage.GetNode<HeroHousePresenter>("HeroHouse");
        _house.Bind(_application, LocationName);
        _house.Closed += () =>
        {
            FinishMapPlan();
            ShowHome();
        };
    }

    private void OpenHouse() => OpenScreen(_house.Open);

    private void ConfigureWorkshop()
    {
        _workshop = _stage.GetNode<HeroWorkshopPresenter>("HeroWorkshop");
        _workshop.Bind(_application, LocationName);
        _workshop.Closed += () =>
        {
            FinishMapPlan();
            ShowHome();
        };
    }

    private void OpenWorkshop(Workshop workshop) => OpenScreen(() => _workshop.Open(workshop));

    private void ConfigureParty()
    {
        _party = _stage.GetNode<HeroPartyPresenter>("HeroParty");
        _party.Bind(_application, LocationName);
        RegisterMenuScreen("%PartyButton", _party, _party.Open);
    }

    private void ConfigureTravelMap(TileMapLayer terrain, TerrainTileCatalog terrainTiles)
    {
        _travelMap = _home.GetNode<HeroTravelMapPresenter>("HeroTravelMap");
        _travelMap.Bind(_application, terrain, terrainTiles, LocationName);
        ConfigureMapActions();
    }

    private void ConfigureHistory()
    {
        _history = _stage.GetNode<HeroHistoryPresenter>("HeroHistory");
        _history.Bind(_application, LocationName);
        RegisterMenuScreen("%HistoryButton", _history, _history.Open);
    }

    private void ConfigureBestiary(GameContent content)
    {
        _bestiary = _stage.GetNode<HeroBestiaryPresenter>("HeroBestiary");
        _bestiary.Bind(_application, content.Creatures.Find, _stage.GetNode<MonsterSheetPresenter>("HeroMonsterSheet"));
        RegisterMenuScreen("%BestiaryButton", _bestiary, _bestiary.Open);
    }

    private void ConfigureCombat(GameContent content)
    {
        _combat = _stage.GetNode<HeroCombatPresenter>("HeroCombat");
        var monsterSheet = _stage.GetNode<MonsterSheetPresenter>("HeroMonsterSheet");
        monsterSheet.Bind();
        _combat.Bind(_application, LocationName, monsterSheet, content.Creatures.Find);
        _combatButton = RegisterMenuScreen("%CombatButton", _combat, _combat.Open);
    }

    private void ConfigureStatus()
    {
        _status = _stage.GetNode<HeroStatusPresenter>("HeroStatus");
        _status.Bind(_application, DescribeActivity, LocationName);
        var strategy = _stage.GetNode<HeroCombatStrategyPresenter>("HeroCombatStrategy");
        strategy.Bind(_application);
        _status.StrategyRequested += hero =>
        {
            _status.Hide();
            strategy.Open(hero);
        };
        strategy.Closed += _status.Open;
        RegisterMenuScreen("%StatusButton", _status, _status.Open);
    }

    private void ConfigureMacros(MacrosPresenter? macros)
    {
        _programPlay = GetNode<Button>("%ProgramPlay");
        _programPause = GetNode<Button>("%ProgramPause");
        _programStop = GetNode<Button>("%ProgramStop");
        _programStatus = GetNode<Label>("%ProgramStatus");
        _programPlay.Pressed += () => RunPartyCommand(id => _application.PlayProgram(id, replaceManualAction: true));
        _programPause.Pressed += () => RunPartyCommand(_application.PauseProgram);
        _programStop.Pressed += () => RunPartyCommand(_application.StopProgram);

        _macrosButton = GetNode<Button>("%MacrosButton");
        _macrosButton.Disabled = macros is null;
        if (macros is null)
        {
            return;
        }

        _macros = macros;
        macros.Reparent(_stage, keepGlobalTransform: false);
        macros.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        macros.ConfigureDashboard(() => _placeNames.Where(entry => IsPlaceKnown(entry.Key))
            .ToDictionary(entry => entry.Key, entry => entry.Value), _stepLabels);
        macros.Closed += ShowHome;
        RegisterMenuScreen(_macrosButton, macros, () =>
        {
            if (_application.Parties.Selected is { } party)
            {
                macros.Bind(_application, party);
                macros.Show();
            }
        });
    }

    private void RunPartyCommand(Action<string> command)
    {
        if (_application.Parties.Selected is { } party)
        {
            command(party.Id);
            Sync();
        }
    }

    public void Sync()
    {
        var combatCount = _application.ActiveCombats.Count;
        _combatButton.Text = combatCount > 0 ? $"Combat ({combatCount})" : "Combat";
        _combat.Sync();
        _party.Sync();

        var selected = _application.Parties.Selected;
        var orderedParties = DisplayOrder.ByName(_application.Parties.All.Where(party => _heroButtons.ContainsKey(party.Id)), party => party.Leader?.Name ?? $"Party {party.Name}").ToArray();
        for (var index = 0; index < orderedParties.Length; index++)
            _heroButtons[orderedParties[index].Id].GetParent().MoveChild(_heroButtons[orderedParties[index].Id], index);
        foreach (var (partyId, button) in _heroButtons)
        {
            var party = _application.Parties.Get(partyId);
            var name = party.Leader?.Name ?? $"Party {party.Name}";
            var company = party.Members.Count > 1 ? $" +{party.Members.Count - 1}" : "";
            button.Text = $"{name}{company}\n{DescribeActivity(party)}";
            button.SetPressedNoSignal(party == selected);
        }

        if (selected is null)
        {
            return;
        }

        var drafting = selected.Plan?.Status == PartyPlanStatus.Draft;
        var runningPlan = selected.Plan?.Status == PartyPlanStatus.Running;
        var activityPosition = _application.GetActivityPosition(selected.Id);
        SyncPlan(selected, activityPosition);
        _cautious.SetPressedNoSignal(drafting ? selected.Plan!.Cautious : selected.CautiousMode);
        _cautious.Disabled = runningPlan;
        _mounted.SetPressedNoSignal(selected.Mounts.Any() && (drafting ? selected.Plan!.Mounted : selected.MountedMode));
        _mounted.Disabled = runningPlan;
        var hero = selected.Leader;
        var isInCombat = selected.IsInCombat;
        var action = selected.ActionQueue.Current;
        var request = selected.ActionQueue.CurrentOrNextRequest;
        var isTraveling = selected.IsTraveling;
        var isExploring = request?.ActionType == PartyActionType.Explore;
        var isResting = request?.ActionType == PartyActionType.Rest;
        var canRevive = _application.CanReviveHero(selected.Id);
        var automationActive = SyncProgramControls(selected);
        _heroName.Text = hero?.Name ?? $"Party {selected.Name}";
        _heroStatus.Text = DescribeActivity(selected);
        _heroLocation.Text = $"Current location   {LocationName(selected.Position)}";
        _partyCompanions.Visible = selected.Members.Count > 1;
        if (_partyCompanions.Visible)
        {
            _partyCompanions.Text = $"Companions · {string.Join(", ", DisplayOrder.ByName(selected.Members.Skip(1), member => member.Name).Select(member => member.Name))}";
        }
        _heroLife.Visible = hero is not null;
        _heroSpiritPoints.Visible = hero is not null;
        _lifeBar.Visible = hero is not null;
        _spiritBar.Visible = hero is not null;
        if (hero is not null)
        {
            _heroLife.Text = $"Life   {hero.Life:0.#} / {hero.MaxLife:0.#}";
            _heroSpiritPoints.Text = $"Spirit Points   {hero.SpiritPoints} / {hero.MaxSpiritPoints}";
            _lifeBar.MaxValue = hero.MaxLife;
            _lifeBar.Value = hero.Life;
            _spiritBar.MaxValue = hero.MaxSpiritPoints;
            _spiritBar.Value = hero.SpiritPoints;
        }
        SyncLastingEffects(selected);
        _stopButton.Visible = !isInCombat && request is not null && !selected.IsReturning && !selected.IsTraining
            && request.AutomationActionId is null && !automationActive && !runningPlan;
        _stopButton.Text = request?.ActionType switch
        {
            PartyActionType.Travel => "Cancel travel",
            PartyActionType.Explore => "Stop exploring",
            PartyActionType.Rest => "Stop resting",
            _ => "Stop activity"
        };
        var fallen = selected.Members.FirstOrDefault(member => !member.IsAlive && member.MaxLife > 0);
        var canPlanRevive = drafting && fallen is not null && _application.World.HasChurch(activityPosition)
            && (activityPosition == selected.Position || _application.KnowsPlace(selected.Id, activityPosition));
        _reviveButton.Visible = drafting ? canPlanRevive : canRevive;
        if (fallen is not null)
        {
            _reviveButton.Text = drafting ? $"Add revival for {fallen.Name}"
                : selected.Members.Count > 1 ? $"Revive {fallen.Name} at the church" : "Revive at the church";
        }

        var canGiveOrder = !isInCombat && !isTraveling && !automationActive && !selected.IsTraining && !runningPlan;
        var leaderIsAlive = hero?.IsAlive == true;
        var canChoose = drafting || (leaderIsAlive && canGiveOrder);
        var overloaded = !selected.IsDefeated && _application.IsOverloaded(selected.Id);
        var canTravel = drafting || (canGiveOrder && !overloaded && (leaderIsAlive || selected.IsDefeated));
        _canChooseActivity = canChoose;
        _canTravelNow = canTravel;
        SyncReachablePlaces(selected, activityPosition, drafting);
        _travelMap.Sync(selected, activityPosition, drafting);
        SyncTravelBlocked(selected, overloaded && !drafting);
        var knowsPlace = _application.KnowsPlace(selected.Id, activityPosition);
        var showServices = !drafting || knowsPlace || activityPosition == selected.Position || _application.World.IsHouseAt(activityPosition);
        var saleItems = selected.ItemCarriers
            .SelectMany(member => DisplayOrder.ByLevel(member.Inventory.Items, item => item.Level, ItemName).Select(item => new SaleItem(member, item)))
            .Where(sale => !sale.Item.Locked && showServices && _application.FindBuyer(activityPosition, sale.Item) is not null)
            .ToArray();
        var hasMerchant = showServices && _application.World.HasMerchant(activityPosition);
        var groundLoot = showServices ? _application.Ground.At(activityPosition, _application.PlayTimeSeconds) : [];
        if ((drafting || !isTraveling) && (_activityPosition != activityPosition || _activityPlaceKnown != knowsPlace
            || _activityShowsServices != showServices
            || _activityIsPlanning != drafting
            || _activityAnimal != DescribeAnimal(selected)
            || _activityHouse != DescribeHouse(activityPosition)
            || _activityRest != DescribeRest(selected, activityPosition)
            || (hasMerchant && !_displayedSaleItems.SequenceEqual(saleItems))
            || !_displayedGroundLoot.SequenceEqual(groundLoot)))
        {
            _activityPosition = activityPosition;
            _activityPlaceKnown = knowsPlace;
            _activityShowsServices = showServices;
            _activityIsPlanning = drafting;
            _activityAnimal = DescribeAnimal(selected);
            _activityHouse = DescribeHouse(activityPosition);
            _activityRest = DescribeRest(selected, activityPosition);
            _displayedSaleItems = saleItems;
            _displayedGroundLoot = groundLoot;
            PopulateLocalActivities(selected, activityPosition, drafting, showServices);
        }

        if (_lootDescription is not null)
        {
            _lootDescription.Text = DescribeGroundLoot(_displayedGroundLoot);
        }

        _activityList.Visible = drafting || (selected.HasHero && !isTraveling && !selected.IsDefeated);
        _activityAvailability.Visible = (isTraveling && !drafting) || (_activityList.Visible && _activityList.GetChildCount() == 0);
        _activityAvailability.Text = request?.TravelPurpose switch
        {
            TravelPurpose.ManualSpiritToChurch when !drafting => "The church becomes available when the spirit reaches the destination.",
            _ when isTraveling && !drafting => "Reach the destination to see its activities.",
            _ => "No activities available here."
        };

        foreach (var (button, actionType, verb) in _gatherButtons)
        {
            button.Text = drafting ? $"Add: {verb}" : verb;
            button.Disabled = !canChoose || (!drafting && request?.ActionType == actionType);
        }

        SyncAnimalButtons(canChoose);

        if (_exploreButton is not null)
        {
            _exploreButton.Disabled = !canChoose || (!drafting && (isExploring || overloaded));
        }

        if (_restButton is not null)
        {
            _restButton.Disabled = !canChoose || (!drafting && isResting) || !_application.CanRestAt(selected.Id, activityPosition);
        }

        foreach (var button in _saleButtons)
        {
            button.Disabled = !canChoose;
        }

        foreach (var (button, hasGossips) in _gossipButtons)
        {
            button.Disabled = !hasGossips;
        }

        if (_lootButton is not null)
        {
            _lootButton.Disabled = !canChoose;
        }

        var travelTime = request?.TravelDuration ?? 0;
        var travelElapsed = request?.TravelStepTimes is { } travelSteps && action is not null
            ? travelSteps.Take(action.ExecutedCount).Sum() + action.CurrentTime
            : action?.PassedTime ?? 0;
        var travelRemaining = Math.Max(0, travelTime - travelElapsed);
        _cycleBar.Visible = !isInCombat && request is not null;
        if (request is null)
        {
            _cycleBar.Value = 0;
        }
        else if (_cycleBar.Visible)
        {
            _cycleBar.MaxValue = isTraveling ? request.OutboundProgress?.Duration ?? travelTime : request.TimeToExecute;
            if (request.TravelPurpose == TravelPurpose.ReturnToOrigin)
            {
                _cycleBar.Value = request.OutboundProgress is { } outbound && travelTime > 0
                    ? outbound.Elapsed * (travelRemaining / travelTime)
                    : travelRemaining;
            }
            else
            {
                _cycleBar.Value = isTraveling ? travelElapsed : action?.CurrentTime ?? 0;
            }
        }

        if (isInCombat || isResting || isExploring)
        {
            _activityDetails.Text = "";
        }
        else if (request?.Crafting is { } order && action is not null)
        {
            _activityDetails.Text = $"{CraftedName(order)}  ·  {action.ExecutedCount} of {request.LimitCount ?? 1} done";
        }
        else if (request is { ActionType: PartyActionType.Gossip } && action is not null)
        {
            var tavern = _application.World.GetTaverns(selected.Position).FirstOrDefault(entry => entry.Id == request.ItemId);
            var listener = selected.Members.FirstOrDefault(member => member.Id == request.HeroId) ?? hero;
            _activityDetails.Text = $"{tavern?.Name ?? "Tavern"}  ·  {listener?.Name}";
        }
        else if (request is { ActionType: PartyActionType.Build } && action is not null)
        {
            var builder = selected.Members.FirstOrDefault(member => member.Id == request.HeroId) ?? hero;
            _activityDetails.Text = $"{(Enum.TryParse<HousePart>(request.ItemId, out var part) ? HouseLabels.Part(part) : "House")}  ·  {builder?.Name}";
        }
        else if (request?.Lesson is { } lesson && action is not null)
        {
            var technique = $"{TrainingLabels.Kind(lesson.Technique.Kind)} {TrainingLabels.Subject(lesson.Technique, _application.Powers, _application.CombatValues)}";
            _activityDetails.Text = $"{technique} with {lesson.MasterName}  ·  {TrainingLabels.Progress(action)}";
        }
        else if (isTraveling && request?.Destination is { } destination)
        {
            _activityDetails.Text = (request.Cautious, request.Mounted) switch
            {
                (true, true) => $"Cautious mounted travel to {LocationName(destination)}",
                (true, false) => $"Cautious travel to {LocationName(destination)}",
                (false, true) => $"{FormatTime(travelRemaining)} mounted to {LocationName(destination)}",
                _ => $"{FormatTime(travelRemaining)} to {LocationName(destination)}"
            };
        }
        else if (selected.IsDefeated && !canRevive)
        {
            _activityDetails.Text = _reachablePlaces.Any(position => IsPlaceKnown(position) && _application.World.HasChurch(position))
                ? "Pick a place with a church on the map to send the spirit."
                : "No route to a church.";
        }
        else
        {
            _activityDetails.Text = GetActivityDetails(selected, request, action);
        }
        _activityDetails.Visible = _activityDetails.Text.Length > 0;
        _currentActivity.Visible = _activityDetails.Visible || _cycleBar.Visible || _stopButton.Visible || _reviveButton.Visible;

        _inventory.Sync();
        _status.Sync();
        _history.Sync();
        _bestiary.Sync();
        _masters.Sync();
        _workshop.Sync();
        _gossip.Sync();
        _house.Sync();
    }

    private bool SyncProgramControls(GameParty party)
    {
        var runner = party.Automation.Runner;
        var hasProgram = party.Automation.Program.Steps.Count > 0;
        var state = runner.State;
        var recording = party.Automation.Recording;
        var runningPlan = party.Plan?.Status == PartyPlanStatus.Running;
        _macrosButton.Text = recording is null ? "Macros" : "Review recording";
        _macrosButton.Disabled = _macros is null || runningPlan;
        _programStatus.ThemeTypeVariation = recording is null ? "SecondaryLabel" : "StatusLabel";
        _programStatus.Text = recording is null
            ? runner.ErrorMessage ?? (hasProgram ? MacrosPresenter.FormatProgramState(state) : "No program")
                + (runner.SkipReason is { } reason ? $"\nLast skipped step: {reason}" : "")
            : $"Recording · {recording.Actions.Count} {(recording.Actions.Count == 1 ? "step" : "steps")}";
        _programPlay.Text = state == ProgramRunnerState.Paused ? "Resume" : "Start";
        _programPlay.Disabled = runningPlan || !party.CanRunMapActions || party.IsReturning || !hasProgram || recording is not null
            || (party.IsTraveling && state != ProgramRunnerState.Paused)
            || state is not (ProgramRunnerState.Idle or ProgramRunnerState.Error or ProgramRunnerState.Paused);
        _programPause.Disabled = state != ProgramRunnerState.Running;
        _programStop.Disabled = state is not (ProgramRunnerState.Running or ProgramRunnerState.PauseRequested or ProgramRunnerState.Paused);
        if (_macros?.Visible == true)
        {
            _macros.SyncProgramStatus();
        }
        return state is ProgramRunnerState.Running or ProgramRunnerState.PauseRequested or ProgramRunnerState.Paused or ProgramRunnerState.StopRequested;
    }

    private void SyncTravelBlocked(GameParty party, bool overloaded)
    {
        _travelBlocked.Visible = overloaded;
        if (overloaded)
        {
            var heroes = party.Members.Where(member => _application.GetEncumbrance(member) == Encumbrance.Immobile).Select(member => member.Name);
            _travelBlocked.Text = $"{string.Join(", ", heroes)} can't travel or explore: too much weight.";
        }
    }

    /// <summary>Works out which places the party could travel to from <paramref name="origin"/>; the map menu offers the trip itself.</summary>
    private void SyncReachablePlaces(GameParty party, TilePosition origin, bool drafting)
    {
        if (_previewPosition == origin && _previewIsPlanning == drafting)
        {
            return;
        }

        _previewPosition = origin;
        _previewIsPlanning = drafting;
        _reachablePlaces.Clear();
        foreach (var position in _placeNames.Keys)
        {
            if (_application.PreviewTravelActivity(party.Id, position)?.TravelStepTimes is not null)
            {
                _reachablePlaces.Add(position);
            }
        }
    }

    private void PopulateLocalActivities(GameParty party, TilePosition position, bool drafting, bool showServices)
    {
        foreach (var child in _activityList.GetChildren())
        {
            _activityList.RemoveChild(child);
            child.QueueFree();
        }
        _gatherButtons.Clear();
        _exploreButton = null;
        _restButton = null;
        _saleButtons.Clear();
        _gossipButtons.Clear();
        _lootButton = null;
        _lootDescription = null;

        AddGroundLootActivity(drafting);
        if (ListsRest(position, showServices))
        {
            var (button, _, _) = AddRow(_activityList, "Rest", DescribeRest(party, position), drafting ? "Add rest" : "Start");
            button.Pressed += () => StartPlannableActivity(new PartyPlanStep(PartyPlanAction.Rest), _application.StartRestingActivity, RestPrompt);
            _restButton = button;
        }

        if (showServices && _application.World.HasMerchant(position))
        {
            AddSaleActivities(position, drafting);
        }

        foreach (var (action, title, verb) in GatheringKinds)
        {
            AddGathering(position, action, title, verb);
        }

        if (showServices && _application.World.GetMasters(position) is { Count: > 0 } masters)
        {
            var names = string.Join(", ", DisplayOrder.ByName(masters, master => master.Name).Select(master => master.Name));
            var (button, _, _) = AddRow(_activityList, "Training", names, "Masters");
            button.Pressed += OpenMasters;
        }

        foreach (var tavern in showServices ? _application.World.GetTaverns(position) : [])
        {
            var (button, _, _) = AddRow(_activityList, tavern.Name, "", "Gossip", "Tavern");
            button.Pressed += () => OpenGossip(tavern.Id);
            _gossipButtons.Add((button, tavern.Gossips is { Count: > 0 }));
        }

        if (showServices)
        {
            foreach (var workshop in Enum.GetValues<Workshop>())
            {
                AddWorkshopActivity(position, workshop);
            }
        }

        AddAnimalActivities(party, position, drafting);
        AddHouseActivity(position);
        if (showServices)
        {
            AddPermitActivity(drafting, position);
        }

        if (_application.CanExplorePlace(party.Id, position))
        {
            var (button, _, _) = AddRow(_activityList, "Surroundings", "", drafting ? "Add explore" : "Explore");
            button.Pressed += () => StartPlannableActivity(new PartyPlanStep(PartyPlanAction.Explore), _application.StartExplorationActivity, ExplorePrompt);
            _exploreButton = button;
        }

        var rows = _activityList.GetChildren().OfType<Control>()
            .OrderBy(row => row.GetMeta("sort_category").AsString(), DisplayOrder.NameComparer)
            .ThenBy(row => row.GetMeta("sort_level").AsInt32())
            .ThenBy(row => row.GetMeta("sort_name").AsString(), DisplayOrder.NameComparer).ToArray();
        for (var index = 0; index < rows.Length; index++) _activityList.MoveChild(rows[index], index);
    }

    private void AddWorkshopActivity(TilePosition position, Workshop workshop)
    {
        if (_application.World.GetWorkshops(position, workshop) is not { Count: > 0 } workshops)
        {
            return;
        }

        var names = string.Join(", ", DisplayOrder.ByName(workshops, entry => entry.Name).Select(entry => entry.Name));
        var (button, _, _) = AddRow(_activityList, HeroStatusLabels.Skill(workshop.Skill()), names, WorkshopLabels.Name(workshop));
        button.Pressed += () => OpenWorkshop(workshop);
    }

    private void AddGroundLootActivity(bool drafting)
    {
        if (_displayedGroundLoot.Count == 0)
        {
            return;
        }

        var (button, description, _) = AddRow(_activityList, "Ground loot", DescribeGroundLoot(_displayedGroundLoot), drafting ? "Add loot" : "Loot", "Ground loot");
        button.Pressed += () => StartPlannableActivity(new PartyPlanStep(PartyPlanAction.Loot), _application.CollectGroundLoot);
        _lootButton = button;
        _lootDescription = description;
    }

    private string DescribeGroundLoot(IReadOnlyList<GroundLoot> loot)
    {
        var items = string.Join("\n", DisplayOrder.ByLevel(loot, entry => entry.Item.Level, entry => ItemName(entry.Item))
            .Select(entry => $"{ItemName(entry.Item)}  ×{entry.Item.Quantity:N0}"));
        var remaining = Math.Max(0, loot.Min(entry => entry.ExpiresAtSeconds) - _application.PlayTimeSeconds);
        return $"{items}\nGone in {TimeSpan.FromSeconds(Math.Ceiling(remaining)):m\\:ss}";
    }

    private void AddSaleActivities(TilePosition position, bool drafting)
    {
        if (_displayedSaleItems.Count == 0)
        {
            var (button, _, _) = AddRow(_activityList, "Sell items", "Bring items in your inventory", "Sell");
            button.Disabled = true;
            return;
        }

        var showSeller = _displayedSaleItems.Select(sale => sale.Seller).Distinct().Count() > 1;
        foreach (var (seller, item) in _displayedSaleItems)
        {
            var price = _application.Pricing.GetPrice(item, item.Quantity);
            var title = $"{ItemName(item)}  ×{item.Quantity:N0}";
            var buyer = _application.FindBuyer(position, item)!.Name;
            var description = $"{_application.Config.Currency.Format(price)} for the stack · {buyer}{(showSeller ? $" · {seller.Name}" : "")}";
            var (button, _, _) = AddRow(_activityList, title, description, drafting ? "Add sale" : "Sell", "Sell items", item.Level);
            var stack = new SaleItem(seller, item);
            button.Pressed += () => ChooseSaleAmount(stack, sale => StartPlannableActivity(sale, id => _application.SellItem(id, sale)));
            _saleButtons.Add(button);
        }
    }

    private void AddGathering(TilePosition position, PartyActionType action, string title, string verb)
    {
        if (!_application.OffersGathering(position, action))
        {
            return;
        }

        var (button, _, _) = AddRow(_activityList, title, "", verb);
        button.Pressed += () => ChooseGatherer(title, position, action, heroId => StartPlannableActivity(
            new PartyPlanStep(PartyPlanAction.Gather, Gathering: action, Cautious: _cautious.ButtonPressed, HeroId: heroId),
            id => _application.StartGatheringActivity(id, heroId, action, null, _cautious.ButtonPressed), GatherPrompt(title)));
        _gatherButtons.Add((button, action, verb));
    }

    /// <summary>
    /// Asks which living hero of the selected party gathers; a party with a single living hero who can gather needs no question.
    /// A hero who can't carry anything the gathering brings at <paramref name="position"/> is listed but can't be picked,
    /// except while drafting a plan, since the load will have changed by the time the step runs.
    /// </summary>
    private void ChooseGatherer(string title, TilePosition position, PartyActionType action, Action<string> chosen)
    {
        if (_application.Parties.Selected is not { } party)
        {
            return;
        }

        var drafting = party.Plan?.Status == PartyPlanStatus.Draft;
        var heroes = party.Members.Where(hero => hero.IsAlive)
            .Select(hero => new PickerChoice(hero.Id, hero.Name,
                $"Level {hero.Level}  ·  Load {HeroLoadView.Weight(hero.CarriedWeight)} / {HeroLoadView.Weight(_application.GetCarryingCapacity(hero))}",
                drafting || _application.CanCarryGathered(hero, position, action))).ToArray();
        _heroPicker.OpenUnlessSingle($"{title}: choose hero", heroes, id => chosen(id!));
    }

    private static (Button Button, Label Description, Control Panel) AddRow(VBoxContainer list, string title, string description, string verb, string? category = null, int level = 0)
    {
        var panel = new PanelContainer { ThemeTypeVariation = "ActivityRow" };
        panel.SetMeta("sort_category", category ?? title);
        panel.SetMeta("sort_level", level);
        panel.SetMeta("sort_name", title);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        var labels = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        labels.AddChild(new Label { Text = title });
        var detail = new Label { Text = description, ThemeTypeVariation = "SecondaryLabel", Visible = description.Length > 0 };
        labels.AddChild(detail);
        var button = new Button { Text = verb, CustomMinimumSize = new Vector2(106, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        row.AddChild(labels);
        row.AddChild(button);
        panel.AddChild(row);
        list.AddChild(panel);
        return (button, detail, panel);
    }

    private void StartActivity(Func<string, bool> start)
    {
        var party = _application.Parties.Selected;
        if (party is not null && start(party.Id))
        {
            Sync();
        }
    }

    private void StopActivity()
    {
        if (_application.Parties.Selected is { IsInCombat: false } party)
        {
            _application.StopActivity(party.Id);
            Sync();
        }
    }

    private string DescribeActivity(GameParty party)
    {
        if (!party.HasHero)
        {
            return "No heroes";
        }

        var request = party.ActionQueue.CurrentOrNextRequest;
        if (party.IsDefeated)
        {
            return request is { TravelPurpose: TravelPurpose.ManualSpiritToChurch, Destination: { } church }
                ? $"Spirit on the way · {LocationName(church)}"
                : "Ghost";
        }
        if (party.IsInCombat)
        {
            return "In combat";
        }

        return request?.ActionType switch
        {
            PartyActionType.Mine => "Mining",
            PartyActionType.Hunt => "Hunting",
            PartyActionType.CutWood => "Woodcutting",
            PartyActionType.Fish => "Fishing",
            PartyActionType.GatherHerbs => "Gathering herbs",
            PartyActionType.Prospect => "Prospecting",
            PartyActionType.TendStable => "Collecting from the stable",
            PartyActionType.Explore => _application.GetExplorationLevel(party.Id) is { } level ? $"Exploring · Level {level}" : "Exploring",
            PartyActionType.Rest => "Resting",
            PartyActionType.Train => "Training",
            PartyActionType.Tame => "Taming an animal",
            PartyActionType.TrainAnimal => "Training the animal",
            PartyActionType.Craft => $"Crafting {CraftedName(request.Crafting!)}",
            PartyActionType.Gossip => "Listening to gossip",
            PartyActionType.Build => "Building the house",
            PartyActionType.Travel when request is { TravelPurpose: TravelPurpose.ReturnToOrigin, Destination: { } origin } =>
                $"Returning · {LocationName(origin)}",
            PartyActionType.Travel when request.Destination is { } destination => $"Traveling · {LocationName(destination)}",
            _ => "Idle"
        };
    }

    private static string GetActivityDetails(
        GameParty party, PartyActionRequest? request, PartyActionState? action)
    {
        if (!party.HasHero)
        {
            return "The party needs a hero to act.";
        }

        if (request is not null && GatheringAction.IsGathering(request.ActionType))
        {
            var cycles = request.AutomationActionId is null
                ? action?.ExecutedCount ?? 0
                : Math.Max(0, party.Automation.Runner.CurrentActionIteration - 1);
            return $"{cycles:N0} cycles done";
        }

        return "";
    }

    private string LocationName(TilePosition position)
    {
        if (_placeNames.TryGetValue(position, out var name) && IsPlaceKnown(position))
        {
            return name;
        }

        if (_application.World.IsHouseAt(position))
        {
            return "House";
        }

        if (!_application.World.IsWalkable(position))
        {
            return $"({position.X}, {position.Y})";
        }

        return EnumLabels.Words(_application.World.GetTerrain(position).Type);
    }

    private bool IsPlaceKnown(TilePosition position) => _application.Parties.Selected is { } party
        && _application.KnowsPlace(party.Id, position);

    private static string FormatTime(double seconds) => $"{seconds:0.#} s";

    internal static string ItemName(Item item) => item.Material is { } material
        ? CraftedName(item.Name, material)
        : MaterialName(item.Name, item.Kind);

    /// <summary>
    /// A material as the player sees it: processed materials name what they were made from, such as "Iron Ingot"
    /// or "Oak Plank", and raw leather is told apart from tanned leather.
    /// </summary>
    internal static string MaterialName(string name, MaterialKind? kind) => kind switch
    {
        MaterialKind.Ingot => $"{name} Ingot",
        MaterialKind.RawLeather => $"Raw {name}",
        MaterialKind.Wood => $"{name} Log",
        MaterialKind.Plank => $"{name} Plank",
        MaterialKind.Timber => $"{name} Timber",
        _ => name
    };

    /// <summary>The effects the party's heroes and animals carry beyond combat, such as elixirs, with the play time each has left.</summary>
    private void SyncLastingEffects(GameParty party)
    {
        var lines = party.Fighters
            .SelectMany(fighter => fighter.LastingEffects.All.Select(effect => (fighter, effect)))
            .Select(entry => $"{entry.fighter.Name} · {entry.effect.Definition.Name} · "
                + $"{TrainingLabels.Duration(entry.effect.RemainingSeconds)} left")
            .ToArray();
        _lastingEffects.Visible = lines.Length > 0;
        _lastingEffects.Text = string.Join("\n", lines);
    }

    /// <summary>What an order makes: the processed material, the catalog item, such as a potion, or the equipment named after its material.</summary>
    internal static string CraftedName(CraftingOrder order) => order.Recipe switch
    {
        { Produces: { } product } => MaterialName(order.ProductName, product),
        { ProductItemId: not null } => order.ProductName,
        _ => CraftedName(order.Recipe.EquipmentName, order.Material.Name)
    };

    /// <summary>Equipment preceded by its material, such as "Silver Dagger".</summary>
    internal static string CraftedName(string equipment, string material) => $"{material} {equipment}";

    private sealed record SaleItem(Creature Seller, Item Item);
}
