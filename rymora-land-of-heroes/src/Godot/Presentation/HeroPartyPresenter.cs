using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.GodotAdapter.Presentation.PartyBoard;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// Shows every party side by side. Heroes are dragged from one party to another; the move is checked when the hero
/// is dropped, and a refused drop leaves the hero where they were with the reason on screen.
/// </summary>
public partial class HeroPartyPresenter : PanelContainer
{

    private readonly Dictionary<string, HeroCard> _cards = new();
    private GameApplication _application = null!;
    private Func<TilePosition, string> _locationName = null!;
    private HBoxContainer _columns = null!;
    private Label _notice = null!;
    private string _shownBoard = string.Empty;

    internal void Bind(GameApplication application, Func<TilePosition, string> locationName)
    {
        _application = application;
        _locationName = locationName;
        _columns = GetNode<HBoxContainer>("%PartyColumns");
        _notice = GetNode<Label>("%PartyNotice");
    }

    internal void Open()
    {
        _shownBoard = string.Empty;
        HideNotice();
        Show();
        Sync();
    }

    internal void Sync()
    {
        if (!Visible)
        {
            return;
        }

        var parties = DisplayOrder.ByName(_application.Parties.All, party => party.Name).ToArray();
        var board = DescribeBoard(parties);
        if (board != _shownBoard && !GetViewport().GuiIsDragging())
        {
            _shownBoard = board;
            Rebuild(parties);
        }

        foreach (var card in _cards.Values)
        {
            card.SyncLife();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationDragBegin)
        {
            HideNotice();
        }
    }

    /// <summary>Everything the board shows apart from live life values, so it is only rebuilt when something changed.</summary>
    private string DescribeBoard(IEnumerable<GameParty> parties) => string.Join(';', parties.Select(party =>
        $"{party.Id}|{party.Name}|{_locationName(party.Position)}|{PartyBoardLabels.Activity(party)}|{DescribeMembers(party)}"));

    private string DescribeMembers(GameParty party) => string.Join(',', party.Members.Select(hero =>
        $"{hero.Id}:{hero.Level}:{_application.CanSetPartyLeader(party.Id, hero)}:{hero.Companion?.Creature.Name}:{hero.Companion?.Level}:{hero.Mount?.Id}"));

    private void Rebuild(IEnumerable<GameParty> parties)
    {
        foreach (var child in _columns.GetChildren())
        {
            _columns.RemoveChild(child);
            child.QueueFree();
        }

        _cards.Clear();
        foreach (var party in parties)
        {
            _columns.AddChild(BuildColumn(party));
        }
    }

    private PartyColumn BuildColumn(GameParty party)
    {
        var column = new PartyColumn(party, _locationName(party.Position));
        column.HeroDropped += heroId => MoveHero(heroId, party);
        column.TamedDropped += GiveTamed;
        foreach (var hero in party.Members)
        {
            var isLeader = hero == party.Leader;
            _cards[hero.Id] = column.AddHero(hero, isLeader, isLeader ? null : BuildMakeLeaderButton(party, hero));
        }

        return column;
    }

    private Button BuildMakeLeaderButton(GameParty party, Creature hero)
    {
        var button = new Button
        {
            Text = "Make leader",
            Disabled = !_application.CanSetPartyLeader(party.Id, hero),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        button.Pressed += () =>
        {
            _application.SetPartyLeader(party.Id, hero);
            Sync();
        };
        return button;
    }

    private void MoveHero(string heroId, GameParty target)
    {
        var source = _application.Parties.All.FirstOrDefault(party => party.Members.Any(member => member.Id == heroId));
        var hero = source?.Members.First(member => member.Id == heroId);
        if (source is null || hero is null || source == target)
        {
            return;
        }

        var check = _application.CheckHeroMove(source.Id, hero, target.Id);
        if (check.Refusal != HeroMoveRefusal.None)
        {
            ShowNotice(PartyBoardLabels.Refusal(check, hero.Name, target, FindParty(check.BlockingPartyId)));
            return;
        }

        _application.MoveHero(source.Id, hero, target.Id);
        HideNotice();
        Sync();
    }

    /// <summary>Hands the animal or the mount of one hero to another, or says why it can't go.</summary>
    private void GiveTamed(TamedKind kind, string ownerId, string receiverId)
    {
        var source = _application.Parties.All.FirstOrDefault(party => party.Members.Any(member => member.Id == ownerId));
        var target = _application.Parties.All.FirstOrDefault(party => party.Members.Any(member => member.Id == receiverId));
        var owner = source?.Members.First(member => member.Id == ownerId);
        var receiver = target?.Members.First(member => member.Id == receiverId);
        if (source is null || target is null || owner is null || receiver is null)
        {
            return;
        }

        var isMount = kind == TamedKind.Mount;
        var check = isMount
            ? _application.CheckMountMove(source.Id, owner, target.Id, receiver)
            : _application.CheckAnimalMove(source.Id, owner, target.Id, receiver);
        if (check.Refusal != HeroMoveRefusal.None)
        {
            var name = (isMount ? owner.Mount?.Name : owner.Companion?.Creature.Name) ?? (isMount ? "The mount" : "The animal");
            ShowNotice(PartyBoardLabels.Refusal(check, name, target, FindParty(check.BlockingPartyId)));
            return;
        }

        if (isMount)
        {
            _application.GiveMount(source.Id, owner, target.Id, receiver);
        }
        else
        {
            _application.GiveAnimal(source.Id, owner, target.Id, receiver);
        }
        HideNotice();
        Sync();
    }

    private GameParty? FindParty(string? partyId) =>
        partyId is not null && _application.Parties.TryGet(partyId, out var party) ? party : null;

    private void ShowNotice(string text)
    {
        _notice.Text = text;
    }

    private void HideNotice() => _notice.Text = string.Empty;
}
