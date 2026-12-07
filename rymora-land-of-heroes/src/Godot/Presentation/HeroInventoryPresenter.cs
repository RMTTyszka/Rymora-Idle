using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>Shows the group's coins and, for each hero, what they carry and how heavy it is.</summary>
public partial class HeroInventoryPresenter : PanelContainer
{
    internal event Action? ExchangeRequested;

    private readonly List<HeroBag> _bags = new();
    private GameApplication _application = null!;
    private Label _coins = null!;
    private VBoxContainer _heroes = null!;
    private Button _exchange = null!;

    internal void Bind(GameApplication application)
    {
        _application = application;
        _coins = GetNode<Label>("%Coins");
        _heroes = GetNode<VBoxContainer>("%BagHeroes");
        _exchange = GetNode<Button>("%BagExchange");
        _exchange.Pressed += () => ExchangeRequested?.Invoke();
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
            bag.Items.ThemeTypeVariation = items.Length > 0 ? string.Empty : "SecondaryLabel";
            bag.Items.Text = items.Length > 0
                ? string.Join("\n", items.Select(item => $"{HeroDashboardPresenter.ItemName(item)}   ×{item.Quantity:N0}"))
                : "Backpack empty";
        }

        _exchange.Disabled = !party.Members.Any(hero => _application.GetItemReceivers(hero).Count > 0);
    }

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
            var items = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
            load.Root.AddChild(items);
            var panel = new PanelContainer { ThemeTypeVariation = "ActivityRow" };
            panel.AddChild(load.Root);
            _heroes.AddChild(panel);
            _bags.Add(new HeroBag(hero, load, items));
        }
    }

    private sealed record HeroBag(Creature Hero, HeroLoadView Load, Label Items);
}
