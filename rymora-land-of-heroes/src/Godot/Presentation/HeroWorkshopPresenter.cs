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
/// location, such as its forge, and lets the group's leader craft them.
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
    private Label _crafter = null!;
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
        _crafter = GetNode<Label>("%WorkshopCrafter");
        _workshopNames = GetNode<Label>("%WorkshopNames");
        _crafting = GetNode<PanelContainer>("%WorkshopCrafting");
        _craftingTitle = GetNode<Label>("%WorkshopCraftingTitle");
        _craftingDetail = GetNode<Label>("%WorkshopCraftingDetail");
        _craftingBar = GetNode<ProgressBar>("%WorkshopCraftingBar");
        _list = GetNode<VBoxContainer>("%WorkshopList");
        _empty = GetNode<Label>("%WorkshopEmpty");
        GetNode<Button>("%WorkshopStop").Pressed += StopCrafting;
        GetNode<Button>("%WorkshopBack").Pressed += () =>
        {
            Hide();
            Closed?.Invoke();
        };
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

        _crafter.Text = CrafterText(party);
        SyncCrafting(party);
        foreach (var section in _sections)
        {
            var success = Percent(_application.GetCraftingSuccessChance(party.Id, _workshop, section.Order.Material));
            var loss = Percent(_application.GetCraftingMaterialLossChance(party.Id, _workshop, section.Order.Material));
            var carried = party.Leader?.Inventory.GetQuantity(section.Order.MaterialKey, section.Order.Material.Level) ?? 0;
            section.Detail.Text = $"{success}% de sucesso  ·  {loss}% de perder o material  ·  {carried:N0} no inventário";
        }

        foreach (var row in _recipeRows)
        {
            SyncRecipe(party, row);
        }
    }

    private string CrafterText(GameParty party) => party.Leader is { IsAlive: true } crafter
        ? $"Quem fabrica   {crafter.Name}  ·  {HeroStatusLabels.Skill(_workshop.Skill())} {crafter.Skills[_workshop.Skill()].Points:0.##}"
            + $"  ·  Carga {HeroLoadView.Weight(crafter.CarriedWeight)} / {HeroLoadView.Weight(_application.GetCarryingCapacity(crafter))}"
        : "O grupo precisa de um herói vivo para fabricar.";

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
        _craftingTitle.Text = $"Fabricando · {HeroDashboardPresenter.CraftedName(order)}";
        _craftingDetail.Text = $"{action.ExecutedCount} de {target} prontos  ·  próxima tentativa em {TrainingLabels.Duration(nextAttempt)}";
        _craftingBar.MaxValue = target;
        _craftingBar.Value = action.ExecutedCount;
    }

    private void SyncRecipe(GameParty party, RecipeRow row)
    {
        var availability = _application.GetCraftingAvailability(party.Id, row.Order);
        var craftable = party.Leader is { } crafter ? row.Order.CountCraftable(crafter.Inventory) : 0;
        var available = availability == CraftingAvailability.Available;
        row.CraftOne.Disabled = !available;
        row.CraftAll.Disabled = !available || craftable < 2;
        row.CraftOne.Text = availability switch
        {
            CraftingAvailability.NotEnoughMaterial => "Sem material",
            CraftingAvailability.PartyBusy => "Grupo ocupado",
            CraftingAvailability.CrafterAbsent => "Sem herói",
            CraftingAvailability.TooHeavy => "Mochila cheia",
            _ => "Fabricar 1"
        };
        row.CraftAll.Text = craftable > 1 ? $"Fabricar {craftable:N0}" : "Fabricar todos";
    }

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
        _title.Text = $"{WorkshopLabels.Name(_workshop)} · {_locationName(party.Position)}";
        _workshopNames.Text = string.Join(", ", DisplayOrder.ByName(_application.World.GetWorkshops(party.Position, _workshop), workshop => workshop.Name)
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
            Text = $"{MaterialLabel(material)}  ·  Nível {material.Level}",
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
        var material = HeroDashboardPresenter.InSentence(MaterialLabel(order.Material));
        labels.AddChild(new Label
        {
            Text = $"{QuantityText(order, material)}  ·  Peso {HeroLoadView.Weight(order.ProductWeight)}"
                + $"  ·  {TrainingLabels.Duration(_application.Config.Crafting.AttemptSeconds)} por tentativa",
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
        ? $"{order.Recipe.MaterialQuantity:N0} de {material} por item"
        : $"{order.Recipe.MaterialQuantity:N0} de {material} para {order.Recipe.ProductQuantity:N0}";

    private static Button CreateButton(Action pressed)
    {
        var button = new Button { CustomMinimumSize = new Vector2(140, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        button.Pressed += pressed;
        return button;
    }

    private void StartCrafting(CraftingOrder order, int quantity)
    {
        if (_party is { } party && _application.StartCrafting(party.Id, order, quantity))
        {
            Sync();
        }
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
