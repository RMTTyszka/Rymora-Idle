using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// Lists, for each material the selected group carries, what it can be made into at one kind of workshop of the group's
/// location, such as its forge, and lets the player pick which hero crafts them.
/// </summary>
public partial class HeroWorkshopPresenter : PanelContainer
{
    internal event Action? Closed;

    private readonly List<MaterialSection> _sections = new();
    private readonly List<RecipeRow> _recipeRows = new();
    private IReadOnlyList<CraftingOrder> _options = Array.Empty<CraftingOrder>();
    private GameApplication _application = null!;
    private Func<TilePosition, string> _locationName = null!;
    private GameParty? _party;
    private Workshop _workshop;
    private Label _title = null!;
    private readonly PickerModal _crafterPicker = new();
    private Label _workshopNames = null!;
    private PanelContainer _crafting = null!;
    private Label _craftingTitle = null!;
    private Label _craftingDetail = null!;
    private ProgressBar _craftingBar = null!;
    private VBoxContainer _list = null!;
    private Label _empty = null!;

    internal void Bind(GameApplication application, Func<TilePosition, string> locationName)
    {
        _application = application;
        _locationName = locationName;
        _title = GetNode<Label>("%WorkshopTitle");
        AddChild(_crafterPicker);
        _workshopNames = GetNode<Label>("%WorkshopNames");
        _crafting = GetNode<PanelContainer>("%WorkshopCrafting");
        _craftingTitle = GetNode<Label>("%WorkshopCraftingTitle");
        _craftingDetail = GetNode<Label>("%WorkshopCraftingDetail");
        _craftingBar = GetNode<ProgressBar>("%WorkshopCraftingBar");
        _list = GetNode<VBoxContainer>("%WorkshopList");
        _empty = GetNode<Label>("%WorkshopEmpty");
        GetNode<Button>("%WorkshopStop").Pressed += StopCrafting;
        GetNode<Button>("%WorkshopBack").Pressed += Close;
    }

    internal void Open(Workshop workshop)
    {
        _workshop = workshop;
        _party = _application.Parties.Selected;
        BuildOptions();
        Show();
        Sync();
    }

    internal void Sync()
    {
        if (!Visible || _party is not { } party)
        {
            return;
        }

        if (!_options.SequenceEqual(_application.GetCraftingOptions(party.Id, _workshop)))
        {
            BuildOptions();
        }

        if (party.Plan?.Status == PartyPlanStatus.Draft)
            _crafting.Hide();
        else
            SyncCrafting(party);
        foreach (var section in _sections)
        {
            var carried = party.Members.Sum(hero => hero.Inventory.GetQuantity(section.Order.MaterialKey, section.Order.Material.Level));
            section.Detail.Text = $"{carried:N0} in the party's inventory";
        }

        foreach (var row in _recipeRows)
        {
            SyncRecipe(party, row);
        }
    }

    private void SyncCrafting(GameParty party)
    {
        var action = party.ActionQueue.Current;
        var order = action?.Request.Crafting;
        _crafting.Visible = order is not null;
        if (order is null || action is null)
        {
            return;
        }

        var target = action.Request.LimitCount ?? 1;
        var nextAttempt = action.Request.TimeToExecute - action.CurrentTime;
        _craftingTitle.Text = $"Crafting · {HeroDashboardPresenter.CraftedName(order)}";
        var crafter = party.Members.FirstOrDefault(hero => hero.Id == action.Request.HeroId)?.Name ?? party.Leader?.Name;
        _craftingDetail.Text = $"{crafter}  ·  {action.ExecutedCount} of {target} done  ·  next attempt in {TrainingLabels.Duration(nextAttempt)}";
        _craftingBar.MaxValue = target;
        _craftingBar.Value = action.ExecutedCount;
    }

    private void SyncRecipe(GameParty party, RecipeRow row)
    {
        if (party.Plan?.Status == PartyPlanStatus.Draft)
        {
            row.CraftOne.Disabled = false;
            row.CraftAll.Disabled = false;
            row.CraftOne.Text = "Add craft 1";
            row.CraftAll.Text = "Add craft all";
            return;
        }

        var availability = BestAvailability(party, row.Order);
        var available = availability == CraftingAvailability.Available && party.Plan?.Status != PartyPlanStatus.Running;
        row.CraftOne.Disabled = !available;
        row.CraftAll.Disabled = !available;
        row.CraftOne.Text = availability switch
        {
            CraftingAvailability.NotEnoughMaterial => "No material",
            CraftingAvailability.PartyBusy => "Party busy",
            CraftingAvailability.CrafterAbsent => "No hero",
            CraftingAvailability.TooHeavy => "Backpack full",
            _ => "Craft 1"
        };
        row.CraftAll.Text = "Craft all";
    }

    /// <summary>The status that best describes whether any hero of the party can craft the order.</summary>
    private CraftingAvailability BestAvailability(GameParty party, CraftingOrder order)
    {
        static int Rank(CraftingAvailability availability) => availability switch
        {
            CraftingAvailability.Available => 0,
            CraftingAvailability.NotEnoughMaterial => 2,
            CraftingAvailability.CrafterAbsent => 3,
            _ => 1
        };

        return party.Members
            .Select(hero => _application.GetCraftingAvailability(party.Id, hero.Id, order))
            .OrderBy(Rank)
            .FirstOrDefault(CraftingAvailability.CrafterAbsent);
    }

    /// <summary>The heroes who can craft the order now, each described by their chances, so the player can pick the best one.</summary>
    private PickerChoice[] CrafterChoices(GameParty party, CraftingOrder order) => party.Members
        .Where(hero => _application.GetCraftingAvailability(party.Id, hero.Id, order) == CraftingAvailability.Available)
        .Select(hero =>
        {
            var success = Percent(_application.GetCraftingSuccessChance(party.Id, hero.Id, _workshop, order.Material));
            var loss = Percent(_application.GetCraftingMaterialLossChance(party.Id, hero.Id, _workshop, order.Material));
            var carried = hero.Inventory.GetQuantity(order.MaterialKey, order.Material.Level);
            return new PickerChoice(hero.Id, hero.Name, $"{success}% success · {loss}% to lose the material · {carried:N0} carried");
        })
        .ToArray();

    private void BuildOptions()
    {
        foreach (var child in _list.GetChildren())
        {
            _list.RemoveChild(child);
            child.QueueFree();
        }
        _sections.Clear();
        _recipeRows.Clear();
        if (_party is not { } party)
        {
            return;
        }

        _options = _application.GetCraftingOptions(party.Id, _workshop);
        var position = _application.GetActivityPosition(party.Id);
        _title.Text = $"{WorkshopLabels.Name(_workshop)} · {_locationName(position)}";
        _workshopNames.Text = string.Join(", ", DisplayOrder.ByName(_application.World.GetWorkshops(position, _workshop), workshop => workshop.Name)
            .Select(workshop => workshop.Name));
        var byMaterial = _options
            .GroupBy(order => (order.MaterialKey, order.Material.Level))
            .OrderBy(group => group.Key.Level)
            .ThenBy(group => MaterialLabel(group.First().Material), DisplayOrder.NameComparer);
        foreach (var orders in byMaterial)
        {
            _list.AddChild(BuildMaterial(orders.ToArray()));
        }
        _empty.Visible = _sections.Count == 0;
    }

    private PanelContainer BuildMaterial(IReadOnlyList<CraftingOrder> orders)
    {
        var material = orders[0].Material;
        var panel = new PanelContainer();
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 8);
        panel.AddChild(rows);
        rows.AddChild(new Label
        {
            Text = $"{MaterialLabel(material)}  ·  Level {material.Level}",
            ThemeTypeVariation = "SectionTitle"
        });
        var detail = new Label { ThemeTypeVariation = "SecondaryLabel" };
        rows.AddChild(detail);
        _sections.Add(new MaterialSection(orders[0], detail));
        foreach (var order in DisplayOrder.ByName(orders, order => HeroDashboardPresenter.CraftedName(order)))
        {
            rows.AddChild(BuildOrder(order));
        }
        return panel;
    }

    private PanelContainer BuildOrder(CraftingOrder order)
    {
        var panel = new PanelContainer { ThemeTypeVariation = "ActivityRow" };
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        var labels = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        labels.AddChild(new Label { Text = HeroDashboardPresenter.CraftedName(order) });
        var material = MaterialLabel(order.Material);
        labels.AddChild(new Label
        {
            Text = $"{QuantityText(order, material)}  ·  Weight {HeroLoadView.Weight(order.ProductWeight)}"
                + $"  ·  {TrainingLabels.Duration(_application.Config.Crafting.AttemptSeconds)} per attempt",
            ThemeTypeVariation = "SecondaryLabel"
        });
        var craftOne = CreateButton(() => StartCrafting(order, 1));
        var craftAll = CreateButton(() => StartCrafting(order, int.MaxValue));
        row.AddChild(labels);
        row.AddChild(craftOne);
        row.AddChild(craftAll);
        panel.AddChild(row);
        _recipeRows.Add(new RecipeRow(order, craftOne, craftAll));
        return panel;
    }

    private static string QuantityText(CraftingOrder order, string material) => order.Recipe.ProductQuantity == 1
        ? $"{order.Recipe.MaterialQuantity:N0} {material} per item"
        : $"{order.Recipe.MaterialQuantity:N0} {material} for {order.Recipe.ProductQuantity:N0}";

    private static Button CreateButton(Action pressed)
    {
        var button = new Button { CustomMinimumSize = new Vector2(140, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        button.Pressed += pressed;
        return button;
    }

    private void StartCrafting(CraftingOrder order, int quantity)
    {
        if (_party is not { } party)
        {
            return;
        }

        var planning = party.Plan?.Status == PartyPlanStatus.Draft;
        var choices = planning
            ? party.Members.Select(hero => new PickerChoice(hero.Id, hero.Name)).ToArray()
            : CrafterChoices(party, order);
        _crafterPicker.OpenUnlessSingle("Choose crafter", choices, heroId =>
        {
            if (planning)
            {
                if (_application.AddPlanStep(party.Id, new PartyPlanStep(PartyPlanAction.Craft, Amount: quantity, Crafting: order, HeroId: heroId)))
                    Close();
            }
            else if (_application.StartCrafting(party.Id, heroId!, order, quantity))
            {
                Sync();
            }
        });
    }

    private void Close()
    {
        Hide();
        Closed?.Invoke();
    }

    private void StopCrafting()
    {
        if (_party is { } party && party.ActionQueue.CurrentOrNextRequest?.ActionType == PartyActionType.Craft)
        {
            _application.StopActivity(party.Id);
            Sync();
        }
    }

    private static string MaterialLabel(MaterialItem material) => HeroDashboardPresenter.MaterialName(material.Name, material.Kind);

    private static int Percent(float chance) => (int)Math.Round(chance * 100);

    private sealed record MaterialSection(CraftingOrder Order, Label Detail);

    private sealed record RecipeRow(CraftingOrder Order, Button CraftOne, Button CraftAll);
}
