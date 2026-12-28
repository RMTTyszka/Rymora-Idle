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
/// Shows every hero's backpack, and their mount's beside it, and lets nearby heroes and mounts hand items to each other.
/// </summary>
public partial class HeroInventoryPresenter : PanelContainer
{
    private readonly Dictionary<Creature, HeroBag> _bags = new();
    private GameApplication _application = null!;
    private Func<TilePosition, string> _locationName = null!;
    private Label _coins = null!;
    private HBoxContainer _heroes = null!;
    private ConfirmationDialog _quantityDialog = null!;
    private SpinBox _quantity = null!;
    private (Creature Hero, Item Stack)? _quantitySource;

    internal void Bind(GameApplication application, Func<TilePosition, string> locationName)
    {
        _application = application;
        _locationName = locationName;
        _coins = GetNode<Label>("%InventoryCoins");
        _heroes = GetNode<HBoxContainer>("%InventoryColumns");
        _quantityDialog = GetNode<ConfirmationDialog>("%InventoryQuantityDialog");
        _quantity = GetNode<SpinBox>("%InventoryQuantity");
        _quantityDialog.RegisterTextEnter(_quantity.GetLineEdit());
        _quantityDialog.Confirmed += PickUpQuantity;
        _quantityDialog.Canceled += () => _quantitySource = null;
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
        var heroes = _application.Parties.All.SelectMany(group => group.Members.Select(hero => (Hero: hero, group.Position))).ToArray();
        var carriers = DisplayOrder.ByName(heroes, entry => entry.Hero.Name)
            .SelectMany(entry => entry.Hero.Mount is { } mount
                ? new[] { new Carrier(entry.Hero, null, entry.Position), new Carrier(mount, entry.Hero, entry.Position) }
                : [new Carrier(entry.Hero, null, entry.Position)])
            .ToArray();
        var dragging = GetViewport().GuiIsDragging();
        if (!dragging && (_bags.Count != carriers.Length || carriers.Any(carrier => !_bags.ContainsKey(carrier.Creature))))
        {
            BuildBags(carriers);
        }

        foreach (var carrier in carriers)
        {
            if (!_bags.TryGetValue(carrier.Creature, out var bag))
            {
                continue;
            }

            var place = $"{_locationName(carrier.Position)} · ({carrier.Position.X}, {carrier.Position.Y})";
            bag.Location.Text = carrier.Owner is { } owner ? $"{owner.Name}'s mount · {place}" : place;
            bag.Load.Sync(_application, carrier.Creature);
            bag.SyncMountFirst(carrier.Creature);
            if (!dragging)
            {
                bag.SyncItems();
            }
        }
    }

    private void BuildBags(IEnumerable<Carrier> carriers)
    {
        foreach (var child in _heroes.GetChildren())
        {
            _heroes.RemoveChild(child);
            child.QueueFree();
        }

        _bags.Clear();
        foreach (var (hero, owner, _) in carriers)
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
            var mountFirst = new CheckBox { Text = "Mount backpack first", TooltipText = "Loot, gathering and crafting go to the mount before this hero." };
            mountFirst.Toggled += enabled => _application.SetMountInventoryFirst(hero, enabled);
            if (owner is null)
            {
                column.AddChild(mountFirst);
            }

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
            _bags.Add(hero, new HeroBag(load, location, new HeroBackpackList(_application, hero, items, ChooseQuantity, isMount: owner is not null),
                owner is null ? mountFirst : null));
        }
    }

    /// <summary>A backpack the screen shows: a hero's, or the mount of <see cref="Owner"/>.</summary>
    private readonly record struct Carrier(Creature Creature, Creature? Owner, TilePosition Position);

    private sealed class HeroBag(HeroLoadView load, Label location, HeroBackpackList items, CheckBox? mountFirst)
    {
        public HeroLoadView Load { get; } = load;
        public Label Location { get; } = location;

        public void SyncItems() => items.Sync();

        /// <summary>The hero's choice, shown only while they have a mount.</summary>
        public void SyncMountFirst(Creature hero)
        {
            if (mountFirst is null)
            {
                return;
            }

            mountFirst.Visible = hero.Mount is not null;
            mountFirst.SetPressedNoSignal(hero.PrioritizesMountInventory);
        }
    }
}
