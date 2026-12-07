using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;
using RymoraLandOfHeroes.GodotAdapter.Content;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

public partial class HeroDashboardPresenter : Control
{
    private readonly Dictionary<string, Button> _heroButtons = new();
    private readonly Dictionary<TilePosition, (string Name, Label Summary, Button Button)> _destinations = new();
    private readonly HashSet<TilePosition> _reachableDestinations = new();
    private readonly List<(Button Button, PartyActionType Action, MaterialItem? Material, string Verb)> _gatherButtons = new();
    private Button? _exploreButton;
    private CheckBox _cautious = null!;
    private readonly List<Button> _saleButtons = new();

    private GameApplication _application = null!;
    private Label _heroName = null!;
    private Label _heroStatus = null!;
    private Label _heroLocation = null!;
    private Label _partyCompanions = null!;
    private Label _heroLife = null!;
    private ProgressBar _lifeBar = null!;
    private Label _activityDetails = null!;
    private Label _activityAvailability = null!;
    private VBoxContainer _activityList = null!;
    private ProgressBar _cycleBar = null!;
    private HeroInventoryPresenter _inventory = null!;
    private HeroExchangePresenter _exchange = null!;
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
    private HeroWorkshopPresenter _workshop = null!;
    private TilePosition? _previewPosition;
    private TilePosition? _activityPosition;
    private IReadOnlyList<SaleItem> _displayedSaleItems = Array.Empty<SaleItem>();

    internal void Bind(GameApplication application, GameContent content, MacrosPresenter? macros)
    {
        _application = application;
        _heroName = GetNode<Label>("%HeroName");
        _heroStatus = GetNode<Label>("%HeroStatus");
        _heroLocation = GetNode<Label>("%HeroLocation");
        _partyCompanions = GetNode<Label>("%PartyCompanions");
        _heroLife = GetNode<Label>("%HeroLife");
        _lifeBar = GetNode<ProgressBar>("%LifeBar");
        _activityDetails = GetNode<Label>("%ActivityDetails");
        _activityAvailability = GetNode<Label>("%ActivityAvailability");
        _activityList = GetNode<VBoxContainer>("%ActivityList");
        _cycleBar = GetNode<ProgressBar>("%CycleBar");
        _travelBlocked = GetNode<Label>("%TravelBlocked");
        _stopButton = GetNode<Button>("%StopActivity");
        _stopButton.Pressed += StopActivity;
        _reviveButton = GetNode<Button>("%ReviveHero");
        _reviveButton.Pressed += () => StartActivity(application.ReviveHero);

        var heroList = GetNode<VBoxContainer>("%HeroList");
        var heroSelection = new ButtonGroup();
        foreach (var party in DisplayOrder.ByName(application.Parties.All, party => party.Leader?.Name ?? $"Grupo {party.Name}"))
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
                application.SelectParty(party.Id);
                Sync();
            };
            heroList.AddChild(button);
            _heroButtons.Add(party.Id, button);
        }

        var destinationList = GetNode<VBoxContainer>("%DestinationList");
        _cautious = new CheckBox { Text = "Modo cauteloso (viagem e coleta)", TooltipText = "Reduz a velocidade e a chance de encontros em viagens e coleta." };
        var destinationParent = destinationList.GetParent();
        destinationParent.AddChild(_cautious);
        destinationParent.MoveChild(_cautious, destinationList.GetIndex());
        foreach (var place in DisplayOrder.ByName(content.Places, place => place.Name))
        {
            AddDestination(destinationList, place.Position, place.Name);
        }

        ConfigureMacros(macros);
        ConfigureStatus();
        ConfigureHistory();
        ConfigureCombat();
        ConfigureParty();
        ConfigureMasters();
        ConfigureWorkshop();
        ConfigureInventory();
        Sync();
    }

    private void ConfigureInventory()
    {
        var scroll = GetNode<ScrollContainer>("Scroll");
        _inventory = GetNode<HeroInventoryPresenter>("%Bag");
        _inventory.Bind(_application);
        _exchange = GetNode<HeroExchangePresenter>("HeroExchange");
        _exchange.Bind(_application, LocationName);
        _inventory.ExchangeRequested += () =>
        {
            scroll.Hide();
            _exchange.Open();
        };
        _exchange.Closed += () =>
        {
            scroll.Show();
            Sync();
        };
    }

    private void ConfigureMasters()
    {
        var scroll = GetNode<ScrollContainer>("Scroll");
        _masters = GetNode<HeroMastersPresenter>("HeroMasters");
        _masters.Bind(_application, LocationName);
        _masters.Closed += () =>
        {
            scroll.Show();
            Sync();
        };
    }

    private void OpenMasters()
    {
        GetNode<ScrollContainer>("Scroll").Hide();
        _masters.Open();
    }

    private void ConfigureWorkshop()
    {
        var scroll = GetNode<ScrollContainer>("Scroll");
        _workshop = GetNode<HeroWorkshopPresenter>("HeroWorkshop");
        _workshop.Bind(_application, LocationName);
        _workshop.Closed += () =>
        {
            scroll.Show();
            Sync();
        };
    }

    private void OpenWorkshop(Workshop workshop)
    {
        GetNode<ScrollContainer>("Scroll").Hide();
        _workshop.Open(workshop);
    }

    private void ConfigureParty()
    {
        var scroll = GetNode<ScrollContainer>("Scroll");
        _party = GetNode<HeroPartyPresenter>("HeroParty");
        _party.Bind(_application, LocationName);
        GetNode<Button>("%PartyButton").Pressed += () =>
        {
            scroll.Hide();
            _party.Open();
        };
        _party.Closed += () =>
        {
            scroll.Show();
            Sync();
        };
    }

    private void ConfigureHistory()
    {
        var scroll = GetNode<ScrollContainer>("Scroll");
        _history = GetNode<HeroHistoryPresenter>("HeroHistory");
        _history.Bind(_application, LocationName);
        GetNode<Button>("%HistoryButton").Pressed += () =>
        {
            scroll.Hide();
            _history.Open();
        };
        _history.Closed += scroll.Show;
    }

    private void ConfigureCombat()
    {
        var scroll = GetNode<ScrollContainer>("Scroll");
        _combat = GetNode<HeroCombatPresenter>("HeroCombat");
        _combat.Bind(_application, LocationName);
        _combatButton = GetNode<Button>("%CombatButton");
        _combatButton.Pressed += () =>
        {
            scroll.Hide();
            _combat.Open();
        };
        _combat.Closed += () =>
        {
            scroll.Show();
            Sync();
        };
    }

    private void ConfigureStatus()
    {
        var scroll = GetNode<ScrollContainer>("Scroll");
        _status = GetNode<HeroStatusPresenter>("HeroStatus");
        _status.Bind(_application, DescribeActivity, LocationName);
        var strategy = GetNode<HeroCombatStrategyPresenter>("HeroCombatStrategy");
        strategy.Bind(_application);
        _status.StrategyRequested += hero =>
        {
            _status.Hide();
            strategy.Open(hero);
        };
        strategy.Closed += _status.Open;
        GetNode<Button>("%StatusButton").Pressed += () =>
        {
            scroll.Hide();
            _status.Open();
        };
        _status.Closed += () =>
        {
            scroll.Show();
            Sync();
        };
    }

    private void ConfigureMacros(MacrosPresenter? macros)
    {
        _programPlay = GetNode<Button>("%ProgramPlay");
        _programPause = GetNode<Button>("%ProgramPause");
        _programStop = GetNode<Button>("%ProgramStop");
        _programStatus = GetNode<Label>("%ProgramStatus");
        _programPlay.Pressed += () => RunProgramCommand(id => _application.PlayProgram(id, replaceManualAction: true));
        _programPause.Pressed += () => RunProgramCommand(_application.PauseProgram);
        _programStop.Pressed += () => RunProgramCommand(_application.StopProgram);

        _macrosButton = GetNode<Button>("%MacrosButton");
        _macrosButton.Disabled = macros is null;
        if (macros is null)
        {
            return;
        }

        _macros = macros;
        var scroll = GetNode<ScrollContainer>("Scroll");
        macros.Reparent(this, keepGlobalTransform: false);
        macros.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        macros.OffsetLeft = 26;
        macros.OffsetTop = 24;
        macros.OffsetRight = -26;
        macros.OffsetBottom = -24;
        macros.ConfigureDashboard(_destinations.ToDictionary(entry => entry.Key, entry => entry.Value.Name), LocationName);
        macros.Closed += () =>
        {
            scroll.Show();
            Sync();
        };
        _macrosButton.Pressed += () =>
        {
            if (_application.Parties.Selected is { } party)
            {
                macros.Bind(_application, party);
                scroll.Hide();
                macros.Show();
            }
        };
    }

    private void RunProgramCommand(Action<string> command)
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
        _combatButton.Text = combatCount > 0 ? $"Combate ({combatCount})" : "Combate";
        _combat.Sync();
        _party.Sync();

        var selected = _application.Parties.Selected;
        var orderedParties = DisplayOrder.ByName(_application.Parties.All.Where(party => _heroButtons.ContainsKey(party.Id)), party => party.Leader?.Name ?? $"Grupo {party.Name}").ToArray();
        for (var index = 0; index < orderedParties.Length; index++)
            _heroButtons[orderedParties[index].Id].GetParent().MoveChild(_heroButtons[orderedParties[index].Id], index);
        foreach (var (partyId, button) in _heroButtons)
        {
            var party = _application.Parties.Get(partyId);
            var name = party.Leader?.Name ?? $"Grupo {party.Name}";
            var company = party.Members.Count > 1 ? $" +{party.Members.Count - 1}" : "";
            button.Text = $"{name}{company}\n{DescribeActivity(party)}";
            button.SetPressedNoSignal(party == selected);
        }

        if (selected is null)
        {
            return;
        }

        var hero = selected.Leader;
        var isInCombat = selected.IsInCombat;
        var action = selected.ActionQueue.Current;
        var request = selected.ActionQueue.CurrentOrNextRequest;
        var isTraveling = selected.IsTraveling;
        var isExploring = request?.ActionType == PartyActionType.Explore;
        var canRevive = _application.CanReviveHero(selected.Id);
        var automationActive = SyncProgramControls(selected);
        _heroName.Text = hero?.Name ?? $"Grupo {selected.Name}";
        _heroStatus.Text = DescribeActivity(selected);
        _heroLocation.Text = $"Local atual   {LocationName(selected.Position)}";
        _partyCompanions.Visible = selected.Members.Count > 1;
        if (_partyCompanions.Visible)
        {
            _partyCompanions.Text = $"Acompanhantes · {string.Join(", ", DisplayOrder.ByName(selected.Members.Skip(1), member => member.Name).Select(member => member.Name))}";
        }
        _heroLife.Visible = hero is not null;
        _lifeBar.Visible = hero is not null;
        if (hero is not null)
        {
            _heroLife.Text = $"Vida   {hero.Life:0.#} / {hero.MaxLife:0.#}";
            _lifeBar.MaxValue = hero.MaxLife;
            _lifeBar.Value = hero.Life;
        }
        _stopButton.Visible = !isInCombat && request is not null && !selected.IsReturning && !selected.IsTraining
            && request.AutomationActionId is null && !automationActive;
        _stopButton.Text = isTraveling ? "Cancelar viagem" : isExploring ? "Parar exploração" : "Parar atividade";
        _reviveButton.Visible = canRevive;
        if (canRevive)
        {
            var fallen = selected.Members.First(member => !member.IsAlive && member.MaxLife > 0);
            _reviveButton.Text = selected.Members.Count > 1 ? $"Ressuscitar {fallen.Name} na igreja" : "Ressuscitar na igreja";
        }

        var canGiveOrder = !isInCombat && !isTraveling && !automationActive && !selected.IsTraining;
        var leaderIsAlive = hero?.IsAlive == true;
        var canChoose = leaderIsAlive && canGiveOrder;
        var overloaded = !selected.IsDefeated && _application.IsOverloaded(selected.Id);
        SyncDestinations(selected, canGiveOrder && !overloaded && (leaderIsAlive || selected.IsDefeated));
        SyncTravelBlocked(selected, overloaded);
        var saleItems = selected.Members
            .SelectMany(member => DisplayOrder.ByLevel(member.Inventory.Items, item => item.Level, ItemName).Select(item => new SaleItem(member, item)))
            .Where(sale => _application.FindBuyer(selected.Position, sale.Item) is not null)
            .ToArray();
        var terrain = _application.World.GetTerrain(selected.Position);
        var hasMerchant = _application.World.HasMerchant(selected.Position);
        if (!isTraveling && (_activityPosition != selected.Position || (hasMerchant && !_displayedSaleItems.SequenceEqual(saleItems))))
        {
            _activityPosition = selected.Position;
            _displayedSaleItems = saleItems;
            PopulateLocalActivities(selected.Position, terrain);
        }

        _activityList.Visible = selected.HasHero && !isTraveling && !selected.IsDefeated;
        _activityAvailability.Visible = isTraveling || (_activityList.Visible && _activityList.GetChildCount() == 0);
        _activityAvailability.Text = request?.TravelPurpose switch
        {
            TravelPurpose.ManualSpiritToChurch => "A igreja fica disponível quando o espírito chega ao destino.",
            _ when isTraveling => "Chegue ao destino para ver as atividades do local.",
            _ => "Nenhuma atividade disponível aqui."
        };

        foreach (var (button, actionType, material, verb) in _gatherButtons)
        {
            var canCarry = material is null || hero is null || _application.CanCarry(hero, material.Weight);
            button.Text = canCarry ? verb : "Mochila cheia";
            button.Disabled = !canChoose || !canCarry
                || (request?.ActionType == actionType && (material is null || request.ItemName == material.Name));
        }

        if (_exploreButton is not null)
        {
            _exploreButton.Disabled = !canChoose || isExploring || overloaded;
        }

        foreach (var button in _saleButtons)
        {
            button.Disabled = !canChoose;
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

        if (request?.Crafting is { } order && action is not null)
        {
            _activityDetails.Text = $"{CraftedName(order)}  ·  {action.ExecutedCount} de {request.LimitCount ?? 1} prontos";
        }
        else if (request?.Lesson is { } lesson && action is not null)
        {
            var technique = $"{TrainingLabels.Kind(lesson.Technique.Kind)} {TrainingLabels.Subject(lesson.Technique, _application.Powers)}";
            _activityDetails.Text = $"{technique} com {lesson.MasterName}  ·  {TrainingLabels.Progress(action)}";
        }
        else if (isTraveling && !isInCombat && request?.Destination is { } destination)
        {
            _activityDetails.Text = request.Cautious
                ? $"Viagem cautelosa até {LocationName(destination)}"
                : $"{FormatTime(travelRemaining)} até {LocationName(destination)}";
        }
        else if (isExploring && !isInCombat)
        {
            var chance = _application.GetExplorationEncounterChance(selected.Id);
            _activityDetails.Text = $"Chance de encontro no próximo ciclo   {chance:0.#}%";
        }
        else if (selected.IsDefeated && !canRevive)
        {
            _activityDetails.Text = _reachableDestinations.Any(_application.World.HasChurch)
                ? "Escolha Viajar em um lugar com igreja para enviar o espírito."
                : "Sem rota até uma igreja.";
        }
        else
        {
            _activityDetails.Text = GetActivityDetails(selected, request, action, canRevive);
        }

        _inventory.Sync(selected);
        _exchange.Sync();
        _status.Sync();
        _history.Sync();
        _masters.Sync();
        _workshop.Sync();
    }

    private bool SyncProgramControls(GameParty party)
    {
        var runner = party.Automation.Runner;
        var hasProgram = party.Automation.Program.Steps.Count > 0;
        var state = runner.State;
        var recording = party.Automation.Recording;
        _macrosButton.Text = recording is null ? "Macros" : "Revisar gravação";
        _programStatus.ThemeTypeVariation = recording is null ? "SecondaryLabel" : "StatusLabel";
        _programStatus.Text = recording is null
            ? runner.ErrorMessage ?? (hasProgram ? MacrosPresenter.FormatProgramState(state) : "Sem programa")
            : $"Gravando · {recording.Actions.Count} {(recording.Actions.Count == 1 ? "etapa" : "etapas")}";
        _programPlay.Text = state == ProgramRunnerState.Paused ? "Retomar" : "Iniciar";
        _programPlay.Disabled = !party.CanRunMapActions || party.IsReturning || !hasProgram || recording is not null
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

    private void AddDestination(VBoxContainer list, TilePosition position, string name)
    {
        var (button, summary) = AddRow(list, name, "", "Viajar");
        button.Pressed += () => StartActivity(id => _application.StartTravelActivity(id, position, _cautious.ButtonPressed));
        _destinations.Add(position, (name, summary, button));
    }

    private void SyncTravelBlocked(GameParty party, bool overloaded)
    {
        _travelBlocked.Visible = overloaded;
        if (overloaded)
        {
            var heroes = party.Members.Where(member => _application.GetEncumbrance(member) == Encumbrance.Immobile).Select(member => member.Name);
            _travelBlocked.Text = $"{string.Join(", ", heroes)} carrega peso demais para viajar ou explorar.";
        }
    }

    private void SyncDestinations(GameParty party, bool canTravel)
    {
        if (_previewPosition != party.Position)
        {
            _previewPosition = party.Position;
            _reachableDestinations.Clear();
            foreach (var (position, (_, summary, _)) in _destinations)
            {
                var route = _application.PlanTravelActivity(party.Id, position);
                if (route?.TravelStepTimes is { } steps)
                {
                    _reachableDestinations.Add(position);
                    var distance = steps.Count == 1 ? "1 trecho" : $"{steps.Count} trechos";
                    summary.Text = $"{distance}  ·  {FormatTime(steps.Sum())}";
                }
                else
                {
                    summary.Text = position == party.Position ? "Local atual" : "Sem rota";
                }
            }
        }

        foreach (var (position, (_, _, button)) in _destinations)
        {
            button.Disabled = !canTravel || !_reachableDestinations.Contains(position)
                || (party.IsDefeated && !_application.World.HasChurch(position));
        }
    }

    private void PopulateLocalActivities(TilePosition position, TerrainData terrain)
    {
        foreach (var child in _activityList.GetChildren())
        {
            _activityList.RemoveChild(child);
            child.QueueFree();
        }
        _gatherButtons.Clear();
        _exploreButton = null;
        _saleButtons.Clear();

        if (_application.World.HasMerchant(position))
        {
            AddSaleActivities(position);
        }

        if (_application.World.GetMiningTable(position) is { } mining)
        {
            var chances = string.Join("\n", DisplayOrder.ByLevel(mining.Chances, ore => ore.Material.Level, ore => MaterialName(ore.Material.Name)).Select(ore =>
                $"{MaterialName(ore.Material.Name)} · {ore.Percentage}%{(ore.IsRare ? " · raro" : "")}"));
            var (button, _) = AddRow(_activityList, "Mineração", chances, "Minerar");
            button.Pressed += () => StartActivity(id =>
                _application.StartGatheringActivity(id, PartyActionType.Mine, null, _cautious.ButtonPressed));
            _gatherButtons.Add((button, PartyActionType.Mine, null, "Minerar"));
        }
        else if (terrain.AllowsMining && !_application.World.UsesOreTables)
        {
            AddGatherActivities(position, PartyActionType.Mine, "Mineração", "Minerar");
        }
        if (terrain.AllowsWoodcutting)
        {
            AddGatherActivities(position, PartyActionType.CutWood, "Corte de madeira", "Cortar");
        }

        if (_application.World.GetHuntingMaterial(position) is { } leather)
        {
            var (button, _) = AddRow(_activityList, "Caça", $"{MaterialName(leather.Name, leather.Kind)}  ·  Nível {leather.Level}", "Caçar");
            button.Pressed += () => StartActivity(id =>
                _application.StartGatheringActivity(id, PartyActionType.Hunt, null, _cautious.ButtonPressed));
            _gatherButtons.Add((button, PartyActionType.Hunt, null, "Caçar"));
        }

        if (_application.World.GetMasters(position) is { Count: > 0 } masters)
        {
            var names = string.Join(", ", DisplayOrder.ByName(masters, master => master.Name).Select(master => master.Name));
            var (button, _) = AddRow(_activityList, "Treinamento", names, "Mestres");
            button.Pressed += OpenMasters;
        }

        foreach (var workshop in Enum.GetValues<Workshop>())
        {
            AddWorkshopActivity(position, workshop);
        }

        if (_application.World.GetEncounters(position, EncounterContext.Exploration).Count > 0)
        {
            var interval = FormatTime(_application.Config.EncounterInterval);
            var (button, _) = AddRow(_activityList, "Arredores", $"Busca por encontros a cada {interval}", "Explorar");
            button.Pressed += () => StartActivity(_application.StartExplorationActivity);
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
        var (button, _) = AddRow(_activityList, HeroStatusLabels.Skill(workshop.Skill()), names, WorkshopLabels.Name(workshop));
        button.Pressed += () => OpenWorkshop(workshop);
    }

    private void AddSaleActivities(TilePosition position)
    {
        if (_displayedSaleItems.Count == 0)
        {
            var (button, _) = AddRow(_activityList, "Venda de itens", "Traga itens no inventário", "Vender");
            button.Disabled = true;
            return;
        }

        var showSeller = _displayedSaleItems.Select(sale => sale.Seller).Distinct().Count() > 1;
        foreach (var (seller, item) in _displayedSaleItems)
        {
            var price = _application.Pricing.GetPrice(item, item.Quantity);
            var title = $"{ItemName(item)}  ×{item.Quantity:N0}";
            var buyer = _application.FindBuyer(position, item)!.Name;
            var description = $"{CoinLabels.Format(price, _application.Config.Currency)} pelo lote · {buyer}{(showSeller ? $" · {seller.Name}" : "")}";
            var (button, _) = AddRow(_activityList, title, description, "Vender", "Venda de itens", item.Level);
            button.Pressed += () => StartActivity(id => _application.SellItem(id, seller, item.Name, item.Level, item.Quantity));
            _saleButtons.Add(button);
        }
    }

    private void AddGatherActivities(TilePosition position, PartyActionType action, string category, string verb)
    {
        foreach (var material in DisplayOrder.ByLevel(_application.World.GetGatheringMaterials(position, action) ?? [], material => material.Level,
            material => MaterialName(material.Name, material.Kind)))
        {
            var (button, _) = AddRow(_activityList, $"{MaterialName(material.Name, material.Kind)}  ·  Nível {material.Level}", category, verb,
                category, material.Level);
            button.Pressed += () => StartActivity(id => _application.StartGatheringActivity(id, action, material, _cautious.ButtonPressed));
            _gatherButtons.Add((button, action, material, verb));
        }
    }

    private static (Button Button, Label Description) AddRow(VBoxContainer list, string title, string description, string verb, string? category = null, int level = 0)
    {
        var panel = new PanelContainer { ThemeTypeVariation = "ActivityRow" };
        panel.SetMeta("sort_category", category ?? title);
        panel.SetMeta("sort_level", level);
        panel.SetMeta("sort_name", title);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        var labels = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        labels.AddChild(new Label { Text = title });
        var detail = new Label { Text = description, ThemeTypeVariation = "SecondaryLabel" };
        labels.AddChild(detail);
        var button = new Button { Text = verb, CustomMinimumSize = new Vector2(106, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        row.AddChild(labels);
        row.AddChild(button);
        panel.AddChild(row);
        list.AddChild(panel);
        return (button, detail);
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
            return "Sem heróis";
        }

        var request = party.ActionQueue.CurrentOrNextRequest;
        if (party.IsDefeated)
        {
            return request is { TravelPurpose: TravelPurpose.ManualSpiritToChurch, Destination: { } church }
                ? $"Espírito a caminho · {LocationName(church)}"
                : "Fantasma";
        }
        if (party.IsInCombat)
        {
            return "Em combate";
        }

        return request?.ActionType switch
        {
            PartyActionType.Mine => "Minerando",
            PartyActionType.Hunt => "Caçando",
            PartyActionType.CutWood => $"Cortando {MaterialName(request.ItemName!, MaterialKind.Wood).ToLowerInvariant()}",
            PartyActionType.Explore => "Explorando",
            PartyActionType.Train => "Treinando",
            PartyActionType.Craft => $"Fabricando {CraftedName(request.Crafting!)}",
            PartyActionType.Travel when request is { TravelPurpose: TravelPurpose.ReturnToOrigin, Destination: { } origin } =>
                $"Voltando · {LocationName(origin)}",
            PartyActionType.Travel when request.Destination is { } destination => $"Viajando · {LocationName(destination)}",
            _ => "Disponível"
        };
    }

    private static string GetActivityDetails(
        GameParty party, PartyActionRequest? request, PartyActionState? action, bool canRevive)
    {
        if (!party.HasHero)
        {
            return "O grupo precisa de um herói para agir.";
        }

        if (party.IsInCombat)
        {
            return "Combate em andamento";
        }

        if (request is { ItemName: not null, ItemLevel: not null })
        {
            var quantity = party.Leader?.Inventory.GetQuantity(string.IsNullOrEmpty(request.ItemId) ? request.ItemName : request.ItemId, request.ItemLevel.Value) ?? 0;
            var cycles = request.AutomationActionId is null
                ? action?.ExecutedCount ?? 0
                : Math.Max(0, party.Automation.Runner.CurrentActionIteration - 1);
            return $"{cycles:N0} ciclos concluídos  ·  {quantity:N0} na mochila";
        }

        return canRevive ? "Ressuscite na igreja para voltar às atividades." : "Escolha um destino ou uma atividade do local.";
    }

    private string LocationName(TilePosition position)
    {
        if (_destinations.TryGetValue(position, out var destination))
        {
            return destination.Name;
        }

        if (!_application.World.IsWalkable(position))
        {
            return $"({position.X}, {position.Y})";
        }

        return _application.World.GetTerrain(position).Type switch
        {
            TerrainType.City => "Cidade",
            TerrainType.Forest => "Floresta",
            TerrainType.Mine => "Mina",
            TerrainType.Mountain => "Montanha",
            TerrainType.Peak => "Pico",
            TerrainType.DenseForest => "Floresta Densa",
            TerrainType.Marsh => "Charco",
            TerrainType.Trail => "Trilha",
            TerrainType.Caatinga => "Caatinga",
            TerrainType.Volcano => "Vulcão",
            TerrainType.Road => "Estrada",
            TerrainType.Desert => "Deserto",
            TerrainType.Swamp => "Pântano",
            TerrainType.Jungle => "Selva",
            TerrainType.Snow => "Neve",
            TerrainType.Water => "Água",
            TerrainType.Ice => "Gelo",
            TerrainType.Hills => "Colinas",
            TerrainType.Plain => "Planície",
            _ => "Interior"
        };
    }

    private static string FormatTime(double seconds) => $"{seconds:0.#} s";

    internal static string ItemName(Item item) => item.Material is { } material
        ? CraftedName(item.Name, material)
        : MaterialName(item.Name, item.Kind);

    /// <summary>
    /// A material as the player sees it: processed materials name what they were made from, such as "Lingote de ferro"
    /// or "Oak Plank", and raw leather is told apart from tanned leather.
    /// </summary>
    internal static string MaterialName(string name, MaterialKind? kind) => kind switch
    {
        MaterialKind.Ingot => CraftedName(IngotName, name),
        MaterialKind.RawLeather => $"Raw {name}",
        MaterialKind.Wood => $"{name} Log",
        MaterialKind.Plank => $"{name} Plank",
        MaterialKind.Timber => $"{name} Timber",
        _ => MaterialName(name)
    };

    private const string IngotName = "Lingote";

    /// <summary>What an order makes: the processed material, or the equipment named after its material.</summary>
    internal static string CraftedName(CraftingOrder order) => order.Recipe.Produces is { } product
        ? MaterialName(order.Material.Name, product)
        : CraftedName(order.Recipe.EquipmentName, order.Material.Name);

    /// <summary>Equipment followed by its material, such as "Adaga de prata".</summary>
    internal static string CraftedName(string equipment, string material) => $"{equipment} de {MaterialNameInSentence(material)}";

    /// <summary>The material's name as written inside a sentence, such as "prata" or "minério raro I".</summary>
    internal static string MaterialNameInSentence(string name) => InSentence(MaterialName(name));

    /// <summary>A name as written inside a sentence: only its first letter becomes lowercase.</summary>
    internal static string InSentence(string name) => name.Length == 0 ? name : $"{char.ToLowerInvariant(name[0])}{name[1..]}";

    internal static string MaterialName(string name) => name switch
    {
        "Iron" => "Ferro",
        "Copper" => "Cobre",
        "Silver" => "Prata",
        "Gold" => "Ouro",
        "Tin" => "Estanho",
        "Zinc" => "Zinco",
        "Lead" => "Chumbo",
        "Nickel" => "Níquel",
        "Cobalt" => "Cobalto",
        "Tungsten" => "Tungstênio",
        "Platinum" => "Platina",
        "Titanium" => "Titânio",
        "Palladium" => "Paládio",
        "Iridium" => "Irídio",
        "Rhodium" => "Ródio",
        "Orichalcum" => "Oricalco",
        "Adamantite" => "Adamantita",
        "Rare Ore I" => "Minério raro I",
        "Rare Ore II" => "Minério raro II",
        "Rare Ore III" => "Minério raro III",
        "Rare Ore IV" => "Minério raro IV",
        "Oak" => "Carvalho",
        _ => name
    };

    private sealed record SaleItem(Creature Seller, Item Item);
}
