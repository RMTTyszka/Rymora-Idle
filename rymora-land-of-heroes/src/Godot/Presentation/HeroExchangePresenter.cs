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

/// <summary>Lets a hero hand items to another hero in the same place, in their group or in another one.</summary>
public partial class HeroExchangePresenter : PanelContainer
{
    internal event Action? Closed;

    private readonly List<ItemRow> _rows = new();
    private readonly HeroLoadView _giverLoad = new();
    private readonly HeroLoadView _receiverLoad = new();
    private IReadOnlyList<Creature> _givers = Array.Empty<Creature>();
    private IReadOnlyList<Creature> _receivers = Array.Empty<Creature>();
    private IReadOnlyList<Item> _shownItems = Array.Empty<Item>();
    private GameApplication _application = null!;
    private Func<TilePosition, string> _locationName = null!;
    private GameParty? _party;
    private Label _title = null!;
    private OptionButton _giver = null!;
    private OptionButton _receiver = null!;
    private VBoxContainer _list = null!;
    private Label _empty = null!;

    internal void Bind(GameApplication application, Func<TilePosition, string> locationName)
    {
        _application = application;
        _locationName = locationName;
        _title = GetNode<Label>("%ExchangeTitle");
        _giver = GetNode<OptionButton>("%ExchangeGiver");
        _receiver = GetNode<OptionButton>("%ExchangeReceiver");
        _list = GetNode<VBoxContainer>("%ExchangeList");
        _empty = GetNode<Label>("%ExchangeEmpty");
        GetNode<VBoxContainer>("%ExchangeGiverLoad").AddChild(_giverLoad.Root);
        GetNode<VBoxContainer>("%ExchangeReceiverLoad").AddChild(_receiverLoad.Root);
        _giver.ItemSelected += _ => FillReceivers();
        _receiver.ItemSelected += _ => Sync();
        GetNode<Button>("%ExchangeBack").Pressed += () =>
        {
            Hide();
            Closed?.Invoke();
        };
    }

    internal void Open()
    {
        _party = _application.Parties.Selected;
        if (_party is null)
        {
            return;
        }

        _title.Text = $"Trocar itens · {_locationName(_party.Position)}";
        _givers = _party.Members
            .Concat(_application.Parties.All.Where(other => other != _party && other.Position == _party.Position).SelectMany(other => other.Members))
            .Where(hero => _application.GetItemReceivers(hero).Count > 0)
            .ToArray();
        Fill(_giver, _givers);
        FillReceivers();
        Show();
    }

    internal void Sync()
    {
        if (!Visible || SelectedGiver is not { } giver)
        {
            return;
        }

        var receiver = SelectedReceiver;
        _giverLoad.Sync(_application, giver);
        _receiverLoad.Root.Visible = receiver is not null;
        if (receiver is not null)
        {
            _receiverLoad.Sync(_application, receiver);
        }

        var items = DisplayOrder.ByLevel(giver.Inventory.Items, item => item.Level, HeroDashboardPresenter.ItemName).ToArray();
        if (!items.SequenceEqual(_shownItems))
        {
            BuildItems(items);
        }

        var canTransfer = receiver is not null && _application.CanTransferItems(giver, receiver);
        foreach (var row in _rows)
        {
            row.GiveOne.Disabled = !canTransfer;
            row.GiveAll.Disabled = !canTransfer || row.Item.Quantity < 2;
        }
    }

    private Creature? SelectedGiver => _giver.Selected >= 0 && _giver.Selected < _givers.Count ? _givers[_giver.Selected] : null;

    private Creature? SelectedReceiver =>
        _receiver.Selected >= 0 && _receiver.Selected < _receivers.Count ? _receivers[_receiver.Selected] : null;

    private void FillReceivers()
    {
        _receivers = SelectedGiver is { } giver ? _application.GetItemReceivers(giver) : Array.Empty<Creature>();
        Fill(_receiver, _receivers);
        _shownItems = Array.Empty<Item>();
        Sync();
    }

    private static void Fill(OptionButton option, IReadOnlyList<Creature> heroes)
    {
        option.Clear();
        foreach (var hero in heroes)
        {
            option.AddItem(hero.Name);
        }

        option.Disabled = heroes.Count < 2;
        if (heroes.Count > 0)
        {
            option.Select(0);
        }
    }

    private void BuildItems(IReadOnlyList<Item> items)
    {
        foreach (var child in _list.GetChildren())
        {
            _list.RemoveChild(child);
            child.QueueFree();
        }

        _rows.Clear();
        _shownItems = items;
        foreach (var item in items)
        {
            _list.AddChild(BuildItem(item));
        }

        _empty.Visible = items.Count == 0;
    }

    private PanelContainer BuildItem(Item item)
    {
        var panel = new PanelContainer { ThemeTypeVariation = "ActivityRow" };
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        var labels = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        labels.AddChild(new Label { Text = $"{HeroDashboardPresenter.ItemName(item)}  ·  Nível {item.Level}" });
        labels.AddChild(new Label
        {
            Text = $"{item.Quantity:N0} na mochila  ·  Peso {HeroLoadView.Weight(item.Weight)} cada",
            ThemeTypeVariation = "SecondaryLabel"
        });
        var giveOne = CreateButton("Passar 1", () => Transfer(item, 1));
        var giveAll = CreateButton(item.Quantity > 1 ? $"Passar {item.Quantity:N0}" : "Passar todos", () => Transfer(item, item.Quantity));
        row.AddChild(labels);
        row.AddChild(giveOne);
        row.AddChild(giveAll);
        panel.AddChild(row);
        _rows.Add(new ItemRow(item, giveOne, giveAll));
        return panel;
    }

    private static Button CreateButton(string text, Action pressed)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(140, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        button.Pressed += pressed;
        return button;
    }

    private void Transfer(Item item, int quantity)
    {
        if (SelectedGiver is { } giver && SelectedReceiver is { } receiver)
        {
            var key = string.IsNullOrEmpty(item.Id) ? item.Name : item.Id;
            _application.TransferItem(giver, receiver, key, item.Level, quantity);
            Sync();
        }
    }

    private sealed record ItemRow(Item Item, Button GiveOne, Button GiveAll);
}
