using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// The player's house (Ramiro, 2027-01-01): choosing the type, building it part by part with the materials put into the site, and,
/// once it is finished, its storage and the animals and mounts it keeps. Every action here is the one the plan and the macro
/// run: while the player drafts a plan the buttons add a step instead.
/// </summary>
public partial class HeroHousePresenter : PanelContainer
{
    private readonly PickerModal _picker = new();
    private readonly DepositDialog _depositDialog = new();
    private readonly ConfirmationDialog _takeDialog = new() { Exclusive = true, Unresizable = true };
    private readonly SpinBox _takeUnits = new() { MinValue = 1, Rounded = true, CustomMinimumSize = new Vector2(160, 0) };
    private readonly AcceptDialog _notice = new() { Title = "Action unavailable", DialogAutowrap = true, Exclusive = true };
    private GameApplication _application = null!;
    private Func<TilePosition, string> _locationName = null!;
    private GameParty? _party;
    private string? _heroId;
    private string _key = string.Empty;
    private Action? _takeAction;
    private Label _title = null!;
    private Button _hero = null!;
    private Label _status = null!;
    private PanelContainer _current = null!;
    private Label _currentTitle = null!;
    private ProgressBar _currentBar = null!;
    private TabContainer _tabs = null!;
    private VBoxContainer _construction = null!;
    private VBoxContainer _workstations = null!;
    private VBoxContainer _furniture = null!;
    private VBoxContainer _garden = null!;
    private VBoxContainer _storage = null!;
    private VBoxContainer _animals = null!;

    internal event Action? Closed;

    internal void Bind(GameApplication application, Func<TilePosition, string> locationName)
    {
        _application = application;
        _locationName = locationName;
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 14);
        AddChild(content);
        content.AddChild(BuildHeader());
        content.AddChild(new HSeparator());
        content.AddChild(BuildSummary());
        _current = BuildCurrent();
        content.AddChild(_current);
        _tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        _construction = AddPage("Construction");
        _workstations = AddPage("Workstations");
        _furniture = AddPage("Furniture");
        _garden = AddPage("Garden");
        _storage = AddPage("Storage");
        _animals = AddPage("Animals");
        content.AddChild(_tabs);
        _takeDialog.AddChild(_takeUnits);
        _takeDialog.Confirmed += () => _takeAction?.Invoke();
        AddChild(_picker);
        AddChild(_depositDialog);
        AddChild(_takeDialog);
        AddChild(_notice);
    }

    private Control BuildHeader()
    {
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 12);
        _title = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, ThemeTypeVariation = "HeroName", Text = "House" };
        var back = new Button { Text = "Back", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        back.Pressed += Close;
        header.AddChild(_title);
        header.AddChild(back);
        return header;
    }

    private Control BuildSummary()
    {
        var summary = new HBoxContainer();
        summary.AddThemeConstantOverride("separation", 24);
        _hero = new Button { CustomMinimumSize = new Vector2(200, 0), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _hero.Pressed += OpenHeroPicker;
        _status = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        summary.AddChild(_hero);
        summary.AddChild(_status);
        return summary;
    }

    private PanelContainer BuildCurrent()
    {
        var panel = new PanelContainer { Visible = false };
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 8);
        _currentTitle = new Label { ThemeTypeVariation = "SectionTitle" };
        _currentBar = new ProgressBar { ShowPercentage = false, Step = 0 };
        rows.AddChild(_currentTitle);
        rows.AddChild(_currentBar);
        panel.AddChild(rows);
        return panel;
    }

    private VBoxContainer AddPage(string name)
    {
        var scroll = new ScrollContainer { Name = name, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        page.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(page);
        _tabs.AddChild(scroll);
        return page;
    }

    internal void Open()
    {
        _party = _application.Parties.Selected;
        _heroId = (_party?.Members.FirstOrDefault(member => member.Id == _heroId) ?? _party?.Leader ?? _party?.Members.FirstOrDefault())?.Id;
        _key = string.Empty;
        Show();
        Sync();
    }

    /// <summary>Called on every frame: the lists are built again only when something they show changed.</summary>
    internal void Sync()
    {
        if (!Visible || _party is not { } party)
        {
            return;
        }

        SyncCurrent(party);
        var key = StateKey(party);
        if (key == _key)
        {
            return;
        }

        _key = key;
        Rebuild(party);
    }

    private string StateKey(GameParty party)
    {
        var house = _application.House;
        return string.Join('|', party.Id, party.Position, Drafting(party), _heroId, house?.BuiltTypeId, house?.Site?.TypeId, house?.Site?.Workstation,
            string.Join(',', _application.GetHouseSiteParts().Select(part => $"{part.Part}:{part.Progress}:{part.DepositedUnits}")),
            string.Join(',', house?.Storage.Items.Select(item => $"{item.Key}:{item.Level}:{item.Quantity}") ?? []),
            string.Join(',', house?.Furniture.Items.Select(item => $"{item.Key}:{item.Level}:{item.Quantity}") ?? []),
            string.Join(',', _application.GetGarden().Select(plot => $"{plot.Herb}:{plot.Level}:{plot.HerbsLeft}:{plot.IsRipe}")),
            string.Join(',', _application.GetStable().Select(entry => $"{entry.Name}:{entry.Ready}")),
            string.Join(',', house?.Workstations ?? []),
            string.Join(',', party.ItemCarriers.SelectMany(carrier => carrier.Inventory.Items.Select(item => $"{carrier.Id}:{item.Key}:{item.Level}:{item.Quantity}"))),
            string.Join(',', party.Members.Select(member => $"{member.Id}:{member.Companion?.Creature.Id}:{member.Mount?.Id}")),
            string.Join(',', house?.KeptAnimals.Select(animal => animal.Creature.Id) ?? []),
            string.Join(',', house?.KeptMounts.Select(mount => mount.Id) ?? []),
            _application.CanBuildHouseAt(party.Id));
    }

    private static bool Drafting(GameParty party) => party.Plan?.Status == PartyPlanStatus.Draft;

    private void SyncCurrent(GameParty party)
    {
        var action = party.ActionQueue.Current;
        var building = action?.Request.ActionType == PartyActionType.Build;
        _current.Visible = building;
        if (!building || action is null)
        {
            return;
        }

        var builder = party.Members.FirstOrDefault(member => member.Id == action.Request.HeroId)?.Name ?? party.Leader?.Name;
        var part = Enum.TryParse<HousePart>(action.Request.ItemId, out var parsed) ? HouseLabels.Part(parsed) : "the house";
        _currentTitle.Text = $"Building {part} · {builder}  ·  next test in {Math.Max(0, action.Request.TimeToExecute - action.CurrentTime):0} s";
        _currentBar.MaxValue = action.Request.TimeToExecute;
        _currentBar.Value = action.CurrentTime;
    }

    private void Rebuild(GameParty party)
    {
        var house = _application.House;
        _title.Text = house is null ? "House" : $"House · {_application.BuiltHouseType?.Name ?? "under construction"}";
        _hero.Text = SelectedHero(party) is { } builder ? $"Builder: {builder.Name}" : "Choose builder";
        _status.Text = DescribeStatus(party);
        Clear(_construction);
        Clear(_workstations);
        Clear(_furniture);
        Clear(_garden);
        Clear(_storage);
        Clear(_animals);
        BuildConstruction(party);
        BuildWorkstations(party);
        BuildFurniture(party);
        BuildGarden(party);
        BuildStorage(party);
        BuildAnimals(party);
    }

    private string DescribeStatus(GameParty party)
    {
        if (_application.House is not { } house)
        {
            return _application.CanBuildHouseAt(party.Id)
                ? "Choose the type of house to start on this tile."
                : "A house can only stand on a walkable tile outside every place and region.";
        }

        var where = $"The house stands at {_locationName(house.Position)}.";
        return AtHouse(party) ? where : $"{where} The party has to be there to act.";
    }

    /// <summary>Whether what the player does here happens where the party stands or, while drafting a plan, where the plan has reached.</summary>
    private bool AtHouse(GameParty party) => _application.House is { } house
        && (Drafting(party) ? _application.GetActivityPosition(party.Id) : party.Position) == house.Position;

    private Creature? SelectedHero(GameParty party) => party.Members.FirstOrDefault(member => member.Id == _heroId);

    private static void Clear(Control container)
    {
        foreach (var child in container.GetChildren())
        {
            container.RemoveChild(child);
            child.QueueFree();
        }
    }

    // Construction

    private void BuildConstruction(GameParty party)
    {
        var house = _application.House;
        if (house?.Site is { } site)
        {
            var heading = site.Workstation is { } workstation ? $"Installing the {workstation}"
                : house.IsBuilt ? $"Upgrading to {_application.SiteName}" : $"Building {_application.SiteName}";
            _construction.AddChild(new Label { Text = heading, ThemeTypeVariation = "SectionTitle" });
            foreach (var status in _application.GetHouseSiteParts())
            {
                _construction.AddChild(BuildPartCard(party, status));
            }

            return;
        }

        var offered = _application.HouseTypes.Where(option => !string.Equals(option.Id, house?.BuiltTypeId, StringComparison.OrdinalIgnoreCase)).ToArray();
        _construction.AddChild(new Label { Text = house is null ? "Types of house" : "Upgrade the house", ThemeTypeVariation = "SectionTitle" });
        foreach (var option in offered)
        {
            _construction.AddChild(BuildTypeCard(party, option, house is null ? "Start building" : "Upgrade"));
        }
    }

    private Control BuildTypeCard(GameParty party, HouseType type, string verb)
    {
        var details = _application.Config.Houses;
        var lines = type.Requirements(details).Select(requirement => requirement.Material is null
                ? $"{HouseLabels.Part(requirement.Part)} · {requirement.Total:N0} progress · {HouseLabels.Requirement(requirement)}"
                : $"{HouseLabels.Part(requirement.Part)} · {requirement.Total:N0} progress · {requirement.UnitsNeeded:N0} × {HouseLabels.Requirement(requirement)}")
            .Append(string.Join("  ·  ", HouseLabels.Details(type)));
        var button = new Button { Text = verb, CustomMinimumSize = new Vector2(150, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        button.Pressed += () => StartHouse(party, type);
        return Card(type.Name, lines, button);
    }

    private void StartHouse(GameParty party, HouseType type)
    {
        if (_application.WhyCannotStartHouse(party.Id, type) is { } reason)
        {
            ShowNotice(reason);
            return;
        }

        _application.StartHouse(party.Id, type.Id);
        _key = string.Empty;
        Sync();
    }

    private Control BuildPartCard(GameParty party, HousePartStatus status)
    {
        var requirement = status.Requirement;
        var lines = new List<string> { $"{status.Progress:N0} / {requirement.Total:N0}" };
        if (requirement.Material is not null)
        {
            lines.Add($"{HouseLabels.Requirement(requirement)} · {status.DepositedUnits:N0} in the site · {status.UnitsStillNeeded:N0} still needed");
        }
        else
        {
            lines.Add(HouseLabels.Requirement(requirement));
        }

        var buttons = new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        buttons.AddThemeConstantOverride("separation", 8);
        if (requirement.Material is not null)
        {
            var deposit = new Button { Text = Drafting(party) ? "Add deposit" : "Deposit", CustomMinimumSize = new Vector2(130, 36), Disabled = status.IsComplete };
            deposit.Pressed += () => ChooseDeposit(party, requirement.Part.ToString(), HouseLabels.Part(requirement.Part), requirement.Accepts,
                $"Nobody in the party carries {HouseLabels.Requirement(requirement).ToLowerInvariant()}.");
            buttons.AddChild(deposit);
        }

        var build = new Button { Text = Drafting(party) ? "Add build" : "Build", CustomMinimumSize = new Vector2(130, 36), Disabled = status.IsComplete };
        build.Pressed += () => Build(party, requirement.Part);
        buttons.AddChild(build);
        var bar = new ProgressBar { MaxValue = requirement.Total, Value = status.Progress, ShowPercentage = false, Step = 0 };
        return Card(HouseLabels.Part(requirement.Part), lines, buttons, bar);
    }

    private void Build(GameParty party, HousePart part)
    {
        if (SelectedHero(party) is not { } hero)
        {
            ShowNotice("Choose who builds first.");
            return;
        }

        if (Drafting(party))
        {
            AddPlanStep(party, new PartyPlanStep(PartyPlanAction.Build, TargetId: part.ToString(), HeroId: hero.Id));
        }
        else if (_application.WhyCannotBuild(party.Id, hero.Id, part) is { } reason)
        {
            ShowNotice(reason);
        }
        else if (_application.StartBuilding(party.Id, hero.Id, part))
        {
            Sync();
        }
    }

    /// <summary>Asks which stack goes into the site part or the storage, and how much.</summary>
    private void ChooseDeposit(GameParty party, string destination, string destinationLabel, Func<Item, bool> accepts, string nothingToDeposit)
    {
        var stacks = party.ItemCarriers
            .SelectMany(carrier => DisplayOrder.ByLevel(carrier.Inventory.Items, item => item.Level, HeroDashboardPresenter.ItemName)
                .Where(accepts).Select(item => (Carrier: carrier, Item: item)))
            .ToArray();
        if (stacks.Length == 0)
        {
            ShowNotice(nothingToDeposit);
            return;
        }

        var showCarrier = stacks.Select(stack => stack.Carrier).Distinct().Count() > 1;
        var choices = stacks.Select((stack, index) => new PickerChoice(index.ToString(),
            $"{HeroDashboardPresenter.ItemName(stack.Item)}  ×{stack.Item.Quantity:N0}",
            showCarrier ? $"Level {stack.Item.Level} · {stack.Carrier.Name}" : $"Level {stack.Item.Level}")).ToArray();
        _picker.Open($"Deposit · {destinationLabel}", choices, selectedId: null, picked =>
        {
            var (carrier, item) = stacks[int.Parse(picked!)];
            _depositDialog.Open(carrier, item, destination, destinationLabel, Drafting(party), step => Deposit(party, step));
        });
    }

    private void Deposit(GameParty party, PartyPlanStep step)
    {
        if (Drafting(party))
        {
            AddPlanStep(party, step);
        }
        else if (_application.TryDepositItem(party.Id, step, out var refusal))
        {
            Sync();
        }
        else
        {
            ShowNotice(refusal!);
        }
    }

    private void AddPlanStep(GameParty party, PartyPlanStep step)
    {
        if (!_application.AddPlanStep(party.Id, step))
        {
            ShowNotice(party.Plan?.Message ?? "The plan can't take this step.");
        }
        else
        {
            Close();
        }
    }

    // Storage

    private void BuildStorage(GameParty party)
    {
        var (used, capacity) = _application.GetStorageWeight();
        _storage.AddChild(new Label { Text = $"Storage  ·  {HeroLoadView.Weight(used)} / {HeroLoadView.Weight(capacity)}", ThemeTypeVariation = "SectionTitle" });
        _storage.AddChild(new ProgressBar { MaxValue = Math.Max(capacity, 1), Value = used, ShowPercentage = false, Step = 0 });
        if (_application.House is not { } house)
        {
            _storage.AddChild(new Label { Text = "The house has no storage yet.", ThemeTypeVariation = "SecondaryLabel" });
            return;
        }

        var store = new Button { Text = Drafting(party) ? "Add deposit" : "Store items", CustomMinimumSize = new Vector2(170, 36), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        store.Pressed += () => ChooseDeposit(party, GameApplication.StorageDestination, "Storage", _ => true, "Nobody in the party carries anything to store.");
        _storage.AddChild(store);
        foreach (var item in DisplayOrder.ByLevel(house.Storage.Items, item => item.Level, HeroDashboardPresenter.ItemName))
        {
            var take = new Button { Text = "Take", CustomMinimumSize = new Vector2(106, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            take.Pressed += () => ChooseReceiver(party, item, (receiver, units) => _application.TakeFromStorage(party.Id, receiver, item.Key, item.Level, units));
            _storage.AddChild(Card(HeroDashboardPresenter.ItemName(item), [$"Level {item.Level} · ×{item.Quantity:N0} · weight {HeroLoadView.Weight(item.Weight * item.Quantity)}"], take));
        }
    }

    private void ChooseReceiver(GameParty party, Item item, Func<Creature, int, bool> takeUnits)
    {
        var receivers = party.ItemCarriers.Select(carrier => new PickerChoice(carrier.Id, carrier.Name,
            $"Load {HeroLoadView.Weight(carrier.Inventory.TotalWeight)}")).ToArray();
        _picker.OpenUnlessSingle($"Take {HeroDashboardPresenter.ItemName(item)}", receivers, id => AskUnits(party, item, party.ItemCarriers.First(carrier => carrier.Id == id), takeUnits));
    }

    private void AskUnits(GameParty party, Item item, Creature receiver, Func<Creature, int, bool> takeUnits)
    {
        _takeDialog.Title = $"Take {HeroDashboardPresenter.ItemName(item)} · {receiver.Name}";
        _takeDialog.OkButtonText = "Take";
        _takeUnits.MaxValue = item.Quantity;
        _takeUnits.Value = item.Quantity;
        _takeAction = () => Take(party, receiver, takeUnits);
        _takeDialog.PopupCentered(new Vector2I(380, 110));
    }

    private void Take(GameParty party, Creature receiver, Func<Creature, int, bool> takeUnits)
    {
        if (!AtHouse(party) || Drafting(party) || !takeUnits(receiver, (int)_takeUnits.Value))
        {
            ShowNotice(Drafting(party) ? "Taking items happens when the party is at the house, not in a plan." : "The party can't take this right now.");
            return;
        }

        Sync();
    }

    // Workstations

    private void BuildWorkstations(GameParty party)
    {
        var house = _application.House;
        var installed = _application.InstalledWorkstations;
        _workstations.AddChild(new Label { Text = $"Workstations  ·  {installed.Count} / {_application.WorkstationLimit}", ThemeTypeVariation = "SectionTitle" });
        if (house?.Site is { Workstation: { } installing })
        {
            _workstations.AddChild(new Label { Text = $"The {installing} is being installed: see Construction.", ThemeTypeVariation = "SecondaryLabel" });
        }

        foreach (var workshop in Enum.GetValues<Workshop>())
        {
            var isInstalled = installed.Contains(workshop);
            var button = new Button { Text = isInstalled ? "Installed" : "Install", CustomMinimumSize = new Vector2(150, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            button.Pressed += () => InstallWorkstation(party, workshop);
            _workstations.AddChild(Card(HouseLabels.Workshop(workshop), [HouseLabels.WorkshopUse(workshop)], button));
        }
    }

    private void InstallWorkstation(GameParty party, Workshop workshop)
    {
        if (_application.WhyCannotInstallWorkstation(party.Id, workshop) is { } reason)
        {
            ShowNotice(reason);
            return;
        }

        _application.StartWorkstation(party.Id, workshop);
        _key = string.Empty;
        Sync();
    }

    // Furniture

    private void BuildFurniture(GameParty party)
    {
        var placed = _application.GetPlacedFurniture();
        _furniture.AddChild(new Label { Text = $"Furniture  ·  {placed.Sum(entry => entry.Piece.Quantity)} / {_application.FurnitureSlots}", ThemeTypeVariation = "SectionTitle" });
        var place = new Button { Text = Drafting(party) ? "Add deposit" : "Place furniture", CustomMinimumSize = new Vector2(170, 36), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        place.Pressed += () => ChooseDeposit(party, GameApplication.FurnitureDestination, "Furniture", piece => _application.GetFurniture(piece) is not null,
            "Nobody in the party carries furniture.");
        _furniture.AddChild(place);
        foreach (var (piece, template) in placed)
        {
            var take = new Button { Text = "Take", CustomMinimumSize = new Vector2(106, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            take.Pressed += () => ChooseReceiver(party, piece, (receiver, units) => _application.TakeFurniture(party.Id, receiver, piece.Key, piece.Level, units));
            _furniture.AddChild(Card(HeroDashboardPresenter.ItemName(piece), [$"×{piece.Quantity:N0}", DescribeFurnitureBonus(template)], take));
        }
    }

    private string DescribeFurnitureBonus(ItemTemplate template) =>
        $"{_application.Effects.Find(template.Furniture!.EffectId)?.Name ?? "Unknown effect"} · {template.Furniture.DurationSeconds:N0} s after resting";

    // Garden

    private void BuildGarden(GameParty party)
    {
        var garden = _application.GetGarden();
        _garden.AddChild(new Label { Text = $"Garden  ·  {garden.Count} / {_application.GardenPlots} plots", ThemeTypeVariation = "SectionTitle" });
        var plant = new Button { Text = Drafting(party) ? "Add planting" : "Plant seeds", CustomMinimumSize = new Vector2(170, 36), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        plant.Pressed += () => PlantSeeds(party);
        _garden.AddChild(plant);
        _garden.AddChild(new Label
        {
            Text = $"Herbs ripen on their own and are harvested with Gather herbs on the map at the house. They have the level of the seed, at most {_application.GardenLevel}.",
            ThemeTypeVariation = "SecondaryLabel", AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        foreach (var plot in garden)
        {
            var state = plot.IsRipe ? $"Ripe · {plot.HerbsLeft:N0} herbs left" : $"Ripens in {HouseLabels.Ripening(plot.SecondsToRipen)}";
            _garden.AddChild(Card(plot.Herb, [$"Level {plot.Level}", state]));
        }
    }

    private void PlantSeeds(GameParty party)
    {
        if (_application.GardenPlots == 0)
        {
            ShowNotice("The house has no garden.");
            return;
        }

        ChooseDeposit(party, GameApplication.GardenDestination, "Garden", seed => _application.GetSeedHerb(seed) is not null,
            "Nobody in the party carries seeds. Alchemy makes them from herbs.");
    }

    // Animals

    private void BuildAnimals(GameParty party)
    {
        var house = _application.House;
        var limit = _application.BuiltHouseType?.KeptAnimals ?? 0;
        var stable = _application.GetStable();
        _animals.AddChild(new Label { Text = $"Kept at the house  ·  {house?.KeptCount ?? 0} / {limit}", ThemeTypeVariation = "SectionTitle" });
        foreach (var animal in house?.KeptAnimals ?? [])
        {
            var take = new Button { Text = "Take", CustomMinimumSize = new Vector2(106, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            take.Pressed += () => ChooseKeeper(party, "Take animal", hero => _application.WhyCannotTakeAnimal(party.Id, hero.Id, animal), hero => _application.TakeAnimal(party.Id, hero.Id, animal));
            _animals.AddChild(Card(animal.Creature.Name, StableLines($"Animal · {EnumLabels.SexOf(animal.Creature)} · Level {animal.Level}", animal.Creature.Name, stable), take));
        }

        foreach (var mount in house?.KeptMounts ?? [])
        {
            var take = new Button { Text = "Take", CustomMinimumSize = new Vector2(106, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            take.Pressed += () => ChooseKeeper(party, "Take mount", hero => _application.WhyCannotTakeMount(party.Id, hero.Id, mount), hero => _application.TakeMount(party.Id, hero.Id, mount));
            _animals.AddChild(Card(mount.Name, StableLines($"Mount · {EnumLabels.SexOf(mount)}", mount.Name, stable), take));
        }

        _animals.AddChild(new Label { Text = "With the party", ThemeTypeVariation = "SectionTitle" });
        foreach (var hero in party.Members)
        {
            if (hero.Companion is { } companion)
            {
                _animals.AddChild(PartyCreatureCard(party, companion.Creature.Name, $"Animal · {EnumLabels.SexOf(companion.Creature)} · {hero.Name}", hero,
                    () => _application.WhyCannotKeepAnimal(party.Id, hero.Id), () => _application.KeepAnimal(party.Id, hero.Id)));
            }

            if (hero.Mount is { } mount)
            {
                _animals.AddChild(PartyCreatureCard(party, mount.Name, $"Mount · {EnumLabels.SexOf(mount)} · {hero.Name}", hero,
                    () => _application.WhyCannotKeepMount(party.Id, hero.Id), () => _application.KeepMount(party.Id, hero.Id)));
            }
        }
    }

    /// <summary>The card lines of a kept creature: what it is and, when it makes materials at the stable, which and how many are ready.</summary>
    private static IEnumerable<string> StableLines(string kind, string name, IReadOnlyList<GameApplication.StableCreatureView> stable) =>
        stable.FirstOrDefault(entry => entry.Name == name) is { } made
            ? [kind, $"Makes {string.Join(", ", made.Materials)} · {made.Ready:N0} ready to collect"]
            : [kind];

    private Control PartyCreatureCard(GameParty party, string name, string detail, Creature hero, Func<string?> why, Func<bool> keep)
    {
        var button = new Button { Text = "Keep", CustomMinimumSize = new Vector2(106, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        button.Pressed += () =>
        {
            if (Drafting(party))
            {
                ShowNotice("Keeping animals happens when the party is at the house, not in a plan.");
            }
            else if (why() is { } reason)
            {
                ShowNotice(reason);
            }
            else if (keep())
            {
                Sync();
            }
        };
        return Card(name, [detail], button);
    }

    /// <summary>Asks which hero takes a kept animal or mount, then does it, saying why when it can't be.</summary>
    private void ChooseKeeper(GameParty party, string title, Func<Creature, string?> why, Func<Creature, bool> take)
    {
        var heroes = party.Members.Select(hero => new PickerChoice(hero.Id, hero.Name, null, why(hero) is null)).ToArray();
        if (heroes.All(choice => !choice.Enabled))
        {
            ShowNotice(Drafting(party) ? "Taking animals happens when the party is at the house, not in a plan." : why(party.Members[0]) ?? "Nobody can take it.");
            return;
        }

        _picker.Open(title, heroes, selectedId: null, id =>
        {
            if (take(party.Members.First(hero => hero.Id == id)))
            {
                Sync();
            }
        });
    }

    // Shared

    private void OpenHeroPicker()
    {
        if (_party is not { } party)
        {
            return;
        }

        var choices = party.Members.Where(member => member.IsAlive)
            .Select(member => new PickerChoice(member.Id, member.Name, $"Level {member.Level}")).ToArray();
        _picker.Open("Choose builder", choices, _heroId, id =>
        {
            _heroId = id;
            _key = string.Empty;
            Sync();
        });
    }

    /// <summary>A row of the screen: a title and lines of detail on the left, what the player can do on the right.</summary>
    private static Control Card(string title, IEnumerable<string> lines, Control? action = null, Control? below = null)
    {
        var panel = new PanelContainer { ThemeTypeVariation = "ActivityRow" };
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        var labels = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        labels.AddThemeConstantOverride("separation", 4);
        labels.AddChild(new Label { Text = title });
        foreach (var line in lines)
        {
            labels.AddChild(new Label { Text = line, ThemeTypeVariation = "SecondaryLabel", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        }

        if (below is not null)
        {
            labels.AddChild(below);
        }

        row.AddChild(labels);
        if (action is not null)
        {
            row.AddChild(action);
        }

        panel.AddChild(row);
        return panel;
    }

    private void ShowNotice(string message)
    {
        _notice.DialogText = message;
        _notice.PopupCentered(new Vector2I(420, 120));
    }

    private void Close()
    {
        Hide();
        Closed?.Invoke();
    }
}
