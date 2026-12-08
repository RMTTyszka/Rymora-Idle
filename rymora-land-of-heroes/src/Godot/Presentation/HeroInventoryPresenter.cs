using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// Shows the group's coins and, for each hero, what they carry and how heavy it is. Each stack has a lock that keeps it from
/// being sold or discarded.
/// </summary>
public partial class HeroInventoryPresenter : PanelContainer
{
    internal event Action? ExchangeRequested;
    internal event Action? EmptyRequested;

    private readonly List<HeroBag> _bags = new();
    private GameApplication _application = null!;
    private Label _coins = null!;
    private VBoxContainer _heroes = null!;
    private Button _exchange = null!;
    private Button _empty = null!;

    internal void Bind(GameApplication application)
    {
        _application = application;
        _coins = GetNode<Label>("%Coins");
        _heroes = GetNode<VBoxContainer>("%BagHeroes");
        _exchange = GetNode<Button>("%BagExchange");
        _exchange.Pressed += () => ExchangeRequested?.Invoke();
        _empty = GetNode<Button>("%BagEmpty");
        _empty.Pressed += () => EmptyRequested?.Invoke();
    }

    internal void Sync(GameParty party)
    {
        _coins.Text = CoinLabels.Format(party.Coins, _application.Config.Currency);
        if (!_bags.Select(bag => bag.Hero).SequenceEqual(party.Members))
        {
            BuildBags(party.Members);
        }

        foreach (var bag in _bags)
        {
            bag.Load.Sync(_application, bag.Hero);
            var items = DisplayOrder.ByLevel(bag.Hero.Inventory.Items, item => item.Level, HeroDashboardPresenter.ItemName).ToArray();
            if (!items.SequenceEqual(bag.ShownItems))
            {
                bag.Show(items, ToggleLock);
            }
        }

        _exchange.Disabled = !party.Members.Any(hero => _application.GetItemReceivers(hero).Count > 0);
        _empty.Disabled = party.IsInCombat || party.IsTraveling;
    }

    private void ToggleLock(Creature hero, Item item, bool locked) =>
        _application.SetItemLocked(hero, string.IsNullOrEmpty(item.Id) ? item.Name : item.Id, item.Level, locked);

    private void BuildBags(IReadOnlyList<Creature> heroes)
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
            var items = new VBoxContainer();
            items.AddThemeConstantOverride("separation", 4);
            load.Root.AddChild(items);
            var panel = new PanelContainer { ThemeTypeVariation = "ActivityRow" };
            panel.AddChild(load.Root);
            _heroes.AddChild(panel);
            _bags.Add(new HeroBag(hero, load, items));
        }
    }

    private sealed class HeroBag(Creature hero, HeroLoadView load, VBoxContainer rows)
    {
        public Creature Hero { get; } = hero;
        public HeroLoadView Load { get; } = load;
        public IReadOnlyList<Item> ShownItems { get; private set; } = Array.Empty<Item>();

        /// <summary>Lists one row per stack with its lock, or says the backpack is empty.</summary>
        public void Show(IReadOnlyList<Item> items, Action<Creature, Item, bool> setLocked)
        {
            ShownItems = items;
            foreach (var child in rows.GetChildren())
            {
                rows.RemoveChild(child);
                child.QueueFree();
            }

            if (items.Count == 0)
            {
                rows.AddChild(new Label { Text = "Backpack empty", ThemeTypeVariation = "SecondaryLabel" });
                return;
            }

            foreach (var item in items)
            {
                rows.AddChild(CreateRow(item, setLocked));
            }
        }

        private HBoxContainer CreateRow(Item item, Action<Creature, Item, bool> setLocked)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            row.AddChild(new Label
            {
                Text = $"{HeroDashboardPresenter.ItemName(item)}   ×{item.Quantity:N0}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
            var toggle = new Button
            {
                ToggleMode = true,
                ButtonPressed = item.Locked,
                Text = item.Locked ? "Locked" : "Lock",
                CustomMinimumSize = new Vector2(76, 0)
            };
            toggle.Toggled += pressed => setLocked(Hero, item, pressed);
            row.AddChild(toggle);
            return row;
        }
    }
}
