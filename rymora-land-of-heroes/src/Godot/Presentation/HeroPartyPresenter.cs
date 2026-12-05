using System;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

public partial class HeroPartyPresenter : PanelContainer
{
    internal event Action? Closed;

    private GameApplication _application = null!;
    private Func<TilePosition, string> _locationName = null!;
    private Label _partyName = null!;
    private Label _location = null!;
    private Label _members = null!;
    private Label _leader = null!;
    private OptionButton _heroFilter = null!;
    private OptionButton _destinationFilter = null!;
    private Label _moveStatus = null!;
    private Label _leaderStatus = null!;
    private Button _move = null!;
    private Button _setLeader = null!;
    private GameParty? _displayedParty;
    private Creature[] _displayedMembers = [];
    private GameParty[] _destinations = [];

    private Creature? SelectedMember => _heroFilter.Selected >= 0 ? _displayedMembers[_heroFilter.Selected] : null;
    private GameParty? SelectedDestination => _destinationFilter.Selected >= 0 ? _destinations[_destinationFilter.Selected] : null;

    internal void Bind(GameApplication application, Func<TilePosition, string> locationName)
    {
        _application = application;
        _locationName = locationName;
        _partyName = GetNode<Label>("%PartyName");
        _location = GetNode<Label>("%PartyLocation");
        _members = GetNode<Label>("%PartyMembers");
        _leader = GetNode<Label>("%PartyLeader");
        _heroFilter = GetNode<OptionButton>("%PartyHeroFilter");
        _destinationFilter = GetNode<OptionButton>("%PartyDestinationFilter");
        _moveStatus = GetNode<Label>("%PartyMoveStatus");
        _leaderStatus = GetNode<Label>("%PartyLeaderStatus");
        _move = GetNode<Button>("%MoveHero");
        _setLeader = GetNode<Button>("%SetLeader");

        _heroFilter.ItemSelected += _ => Sync();
        _destinationFilter.ItemSelected += _ => Sync();
        _move.Pressed += MoveSelectedMember;
        _setLeader.Pressed += SetSelectedLeader;
        GetNode<Button>("%PartyBack").Pressed += () =>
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

    internal void Sync()
    {
        if (!Visible)
        {
            return;
        }

        var source = _application.Parties.Selected;
        var partyChanged = source != _displayedParty;
        if (partyChanged)
        {
            _displayedParty = source;
            _partyName.Text = source is null ? "Selecione um grupo" : $"Grupo {source.Name}";
            _destinations = source is null ? [] : DisplayOrder.ByName(_application.Parties.All.Where(party => party != source), party => party.Name).ToArray();
            _destinationFilter.Clear();
            foreach (var destination in _destinations)
            {
                _destinationFilter.AddItem(destination.Name);
            }
        }

        SyncMembers(source, partyChanged);
        if (source is null)
        {
            _location.Text = string.Empty;
            _move.Disabled = true;
            _setLeader.Disabled = true;
            _destinationFilter.Disabled = true;
            _moveStatus.Hide();
            _leaderStatus.Hide();
            return;
        }

        _location.Text = $"Local atual · {_locationName(source.Position)}";
        SyncDestinations(source);
        var hero = SelectedMember;
        var target = SelectedDestination;
        _move.Disabled = hero is null || target is null || !_application.CanMoveHero(source.Id, hero, target.Id);
        _setLeader.Disabled = hero is null || !_application.CanSetPartyLeader(source.Id, hero);
        _moveStatus.Visible = _move.Disabled;
        _leaderStatus.Visible = _setLeader.Disabled;
        if (_move.Disabled)
        {
            _moveStatus.Text = DescribeMoveBlock(source, hero, target);
        }
        if (_setLeader.Disabled)
        {
            _leaderStatus.Text = DescribeLeaderBlock(source, hero);
        }
    }

    private void SyncMembers(GameParty? source, bool partyChanged)
    {
        var members = DisplayOrder.ByName(source?.Members ?? Array.Empty<Creature>(), hero => hero.Name).ToArray();
        if (!partyChanged && _displayedMembers.SequenceEqual(members))
        {
            return;
        }

        var previousSelection = partyChanged ? null : SelectedMember;
        _displayedMembers = members.ToArray();
        _heroFilter.Clear();
        foreach (var hero in _displayedMembers)
        {
            _heroFilter.AddItem(hero.Name);
        }

        var selected = Array.IndexOf(_displayedMembers, previousSelection);
        _heroFilter.Select(selected >= 0 || _displayedMembers.Length == 0 ? selected : 0);
        _heroFilter.Disabled = _displayedMembers.Length == 0;
        _members.Text = _displayedMembers.Length == 0
            ? "Grupo vazio"
            : $"Integrantes · {string.Join(", ", _displayedMembers.Select(hero => hero.Name))}";
        _leader.Text = source?.Leader is { } leader ? $"Líder · {leader.Name}" : string.Empty;
        _leader.Visible = source?.Leader is not null;
    }

    private void SyncDestinations(GameParty source)
    {
        var nearbyIndex = -1;
        for (var index = 0; index < _destinations.Length; index++)
        {
            var target = _destinations[index];
            var nearby = target.Position == source.Position;
            if (nearbyIndex < 0 && nearby)
            {
                nearbyIndex = index;
            }

            var text = target.HasHero
                ? $"Grupo {target.Name} · {_locationName(target.Position)}"
                : $"Grupo {target.Name} (vazio) · {_locationName(target.Position)}";
            if (_destinationFilter.GetItemText(index) != text)
            {
                _destinationFilter.SetItemText(index, text);
            }
            if (_destinationFilter.IsItemDisabled(index) == nearby)
            {
                _destinationFilter.SetItemDisabled(index, !nearby);
            }
        }

        if (_destinationFilter.Selected != nearbyIndex && SelectedDestination?.Position != source.Position)
        {
            _destinationFilter.Select(nearbyIndex);
        }

        _destinationFilter.Disabled = _destinations.Length == 0;
    }

    private string DescribeMoveBlock(GameParty source, Creature? hero, GameParty? target)
    {
        if (hero is null)
        {
            return "Este grupo está vazio.";
        }

        if (DescribeBusyParty(source) is { } sourceStatus)
        {
            return sourceStatus;
        }
        if (target is null)
        {
            return _destinations.Length == 0 ? "Não há outro grupo." : "Os grupos precisam estar no mesmo local.";
        }

        return DescribeBusyParty(target) ?? "Não é possível mover este herói agora.";
    }

    private static string DescribeLeaderBlock(GameParty source, Creature? hero) => DescribeBusyParty(source)
        ?? (hero is null ? "Este grupo está vazio."
            : hero == source.Leader ? "Este herói já lidera o grupo."
            : !hero.IsAlive ? "Escolha um herói vivo para liderar."
            : "Não é possível trocar o líder agora.");

    private static string? DescribeBusyParty(GameParty party)
    {
        if (party.IsInCombat)
        {
            return $"O grupo {party.Name} está em combate.";
        }

        return party.IsTraveling ? $"O grupo {party.Name} está viajando." : null;
    }

    private void MoveSelectedMember()
    {
        if (_application.Parties.Selected is { } party && party == _displayedParty
            && SelectedMember is { } hero && SelectedDestination is { } target)
        {
            _application.MoveHero(party.Id, hero, target.Id);
            Sync();
        }
    }

    private void SetSelectedLeader()
    {
        if (_application.Parties.Selected is { } party && party == _displayedParty && SelectedMember is { } hero)
        {
            _application.SetPartyLeader(party.Id, hero);
            Sync();
        }
    }
}
