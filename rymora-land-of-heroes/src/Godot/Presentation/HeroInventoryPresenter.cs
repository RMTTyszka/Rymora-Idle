using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// Shows every hero's backpack and lets nearby heroes hand items to each other.
/// </summary>
public partial class HeroInventoryPresenter : PanelContainer
{
    internal event Action? Closed;
    internal event Action? EmptyRequested;

    private readonly Dictionary<Creature, HeroBag> _bags = new();
    private GameApplication _application = null!;
    private Func<TilePosition, string> _locationName = null!;
    private Label _coins = null!;
    private HBoxContainer _heroes = null!;
    private Button _empty = null!;
    private ConfirmationDialog _quantityDialog = null!;
    private SpinBox _quantity = null!;
    private (Creature Hero, Item Stack)? _quantitySource;

    internal void Bind(GameApplication application, Func<TilePosition, string> locationName)
    {
        _application = application;
        _locationName = locationName;
        _coins = GetNode<Label>("%InventoryCoins");
        _heroes = GetNode<HBoxContainer>("%InventoryColumns");
        _empty = GetNode<Button>("%InventoryEmpty");
        _empty.Pressed += () => EmptyRequested?.Invoke();
        _quantityDialog = GetNode<ConfirmationDialog>("%InventoryQuantityDialog");
        _quantity = GetNode<SpinBox>("%InventoryQuantity");
        _quantityDialog.RegisterTextEnter(_quantity.GetLineEdit());
        _quantityDialog.Confirmed += PickUpQuantity;
        _quantityDialog.Canceled += () => _quantitySource = null;
        GetNode<Button>("%InventoryBack").Pressed += () =>
        {
            Hide();
            Closed?.Invoke();
        };
    }

    internal void Open()
    {
        Show();
        Sync();
    }

    private void ChooseQuantity(Creature hero, Item stack)
    {
        _quantitySource = (hero, stack);
        _quantityDialog.DialogText = HeroDashboardPresenter.ItemName(stack);
        _quantity.MaxValue = stack.Quantity;
        _quantity.Value = 1;
        _quantityDialog.PopupCentered();
        var input = _quantity.GetLineEdit();
        input.GrabFocus();
        input.SelectAll();
    }

    private void PickUpQuantity()
    {
        if (_quantitySource is not { } source)
        {
            return;
        }

        _quantity.Apply();
        var amount = (int)_quantity.Value;
        _quantitySource = null;
        Callable.From(() => ItemStackDrag.PickUp(this, source.Hero, source.Stack, amount)).CallDeferred();
    }

    internal void Sync()
    {
        if (!Visible)
        {
            return;
        }

        var party = _application.Parties.Selected;
        _coins.Text = party is null ? "" : CoinLabels.Format(party.Coins, _application.Config.Currency);
        _empty.Disabled = party is not { HasHero: true, IsInCombat: false, IsTraveling: false };
        var heroes = _application.Parties.All.SelectMany(group => group.Members.Select(hero => (Hero: hero, group.Position))).ToArray();
        var dragging = GetViewport().GuiIsDragging();
        if (!dragging && (_bags.Count != heroes.Length || heroes.Any(entry => !_bags.ContainsKey(entry.Hero))))
        {
            BuildBags(DisplayOrder.ByName(heroes, entry => entry.Hero.Name).Select(entry => entry.Hero));
        }

        foreach (var (hero, position) in heroes)
        {
            if (!_bags.TryGetValue(hero, out var bag))
            {
                continue;
            }

            bag.Location.Text = $"{_locationName(position)} · ({position.X}, {position.Y})";
            bag.Load.Sync(_application, hero);
            if (!dragging)
            {
                bag.SyncItems();
            }
        }
    }

    private void BuildBags(IEnumerable<Creature> heroes)
    {
        foreach (var child in _heroes.GetChildren())
        {
            _heroes.RemoveChild(child);
            child.QueueFree();
        }

        _bags.Clear();
        foreach (var hero in heroes)
        {
            var load = new HeroLoadView();
            var location = new Label { ThemeTypeVariation = "SecondaryLabel", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            var items = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            items.AddThemeConstantOverride("separation", 8);
            var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = SizeFlags.ExpandFill };
            scroll.AddChild(items);
            var column = new VBoxContainer();
            column.AddThemeConstantOverride("separation", 10);
            column.AddChild(load.Root);
            column.AddChild(location);
            column.AddChild(new HSeparator());
            column.AddChild(scroll);
            var panel = new PanelContainer
            {
                ThemeTypeVariation = "ActivityRow",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(220, 0)
            };
            ItemStackDrag.EnableTarget(panel, _application, () => hero);
            ItemStackDrag.EnableTarget(scroll, _application, () => hero);
            panel.AddChild(column);
            _heroes.AddChild(panel);
            _bags.Add(hero, new HeroBag(load, location, new HeroBackpackList(_application, hero, items, ChooseQuantity)));
        }
    }

    private sealed class HeroBag(HeroLoadView load, Label location, HeroBackpackList items)
    {
        public HeroLoadView Load { get; } = load;
        public Label Location { get; } = location;

        public void SyncItems() => items.Sync();
    }
}
