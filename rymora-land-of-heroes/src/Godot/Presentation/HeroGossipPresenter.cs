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
/// The gossip of a tavern (Ramiro, 2026-12-28): how many it has and how far the party has filled each. The hero the player
/// picks listens, one test at a time. A gossip shows "???" until it is complete.
/// </summary>
public partial class HeroGossipPresenter : PanelContainer
{
    private const string UnknownTitle = "???";

    internal event Action? Closed;

    private readonly List<GossipRow> _rows = new();
    private readonly PickerModal _heroPicker = new();
    private GameApplication _application = null!;
    private Func<TilePosition, string> _locationName = null!;
    private GameParty? _party;
    private string? _tavernId;
    private string? _heroId;
    private Label _title = null!;
    private Button _hero = null!;
    private Label _count = null!;
    private Button _listen = null!;
    private PanelContainer _current = null!;
    private Label _currentTitle = null!;
    private ProgressBar _currentBar = null!;
    private VBoxContainer _list = null!;

    internal void Bind(GameApplication application, Func<TilePosition, string> locationName)
    {
        _application = application;
        _locationName = locationName;
        _title = GetNode<Label>("%GossipTitle");
        _hero = GetNode<Button>("%GossipHero");
        _hero.Pressed += OpenHeroPicker;
        AddChild(_heroPicker);
        _count = GetNode<Label>("%GossipCount");
        _listen = GetNode<Button>("%GossipListen");
        _listen.Pressed += Listen;
        _current = GetNode<PanelContainer>("%GossipCurrent");
        _currentTitle = GetNode<Label>("%GossipCurrentTitle");
        _currentBar = GetNode<ProgressBar>("%GossipCurrentBar");
        _list = GetNode<VBoxContainer>("%GossipList");
        GetNode<Button>("%GossipBack").Pressed += Close;
    }

    internal void Open(string tavernId)
    {
        _party = _application.Parties.Selected;
        _tavernId = tavernId;
        SelectInitialHero();
        BuildGossips();
        Show();
        Sync();
    }

    internal void Sync()
    {
        if (!Visible || _party is not { } party || _tavernId is not { } tavernId)
        {
            return;
        }

        var drafting = party.Plan?.Status == PartyPlanStatus.Draft;
        var statuses = _application.GetGossips(party.Id, tavernId);
        _hero.Text = SelectedHero(party) is { } listener ? $"Listener: {listener.Name}" : "Choose listener";
        _count.Text = $"{Plural(statuses.Count)}  ·  {statuses.Count(status => status.IsComplete)} complete";
        _listen.Text = drafting ? "Add gossip" : "Listen";
        _listen.Disabled = _heroId is null || (drafting
            ? SelectedHero(party)?.IsAlive != true || !_application.CanPlanGossip(party.Id, tavernId)
            : !_application.CanListenToGossip(party.Id, _heroId, tavernId));
        SyncCurrent(party, tavernId);
        for (var index = 0; index < _rows.Count && index < statuses.Count; index++)
        {
            _rows[index].Show(statuses[index]);
        }
    }

    private static string Plural(int gossips) => gossips == 1 ? "1 gossip" : $"{gossips} gossips";

    private void SyncCurrent(GameParty party, string tavernId)
    {
        var request = party.ActionQueue.Current?.Request;
        var listening = request is { ActionType: PartyActionType.Gossip } && request.ItemId == tavernId
            && party.ActionQueue.Current is not null;
        _current.Visible = listening;
        if (!listening || party.ActionQueue.Current is not { } action)
        {
            return;
        }

        var listener = party.Members.FirstOrDefault(member => member.Id == action.Request.HeroId)?.Name ?? party.Leader?.Name;
        _currentTitle.Text = $"Listening · {listener}  ·  next test in {Math.Max(0, action.Request.TimeToExecute - action.CurrentTime):0} s";
        _currentBar.MaxValue = action.Request.TimeToExecute;
        _currentBar.Value = action.CurrentTime;
    }

    private Creature? SelectedHero(GameParty party) => party.Members.FirstOrDefault(member => member.Id == _heroId);

    private void SelectInitialHero()
    {
        if (_party is not { } party)
        {
            return;
        }

        var listeningId = party.ActionQueue.Current?.Request is { ActionType: PartyActionType.Gossip } request ? request.HeroId : null;
        _heroId = (party.Members.FirstOrDefault(member => member.Id == listeningId)
            ?? SelectedHero(party) ?? party.Leader ?? party.Members.FirstOrDefault())?.Id;
    }

    private void OpenHeroPicker()
    {
        if (_party is not { } party)
        {
            return;
        }

        var choices = party.Members.Where(member => member.IsAlive)
            .Select(member => new PickerChoice(member.Id, member.Name, $"Level {member.Level}")).ToArray();
        _heroPicker.Open("Choose listener", choices, _heroId, id =>
        {
            _heroId = id;
            Sync();
        });
    }

    private void BuildGossips()
    {
        foreach (var child in _list.GetChildren())
        {
            _list.RemoveChild(child);
            child.QueueFree();
        }

        _rows.Clear();
        if (_party is not { } party || _tavernId is not { } tavernId)
        {
            return;
        }

        var tavern = _application.World.GetTaverns(_application.GetActivityPosition(party.Id))
            .FirstOrDefault(entry => entry.Id == tavernId);
        _title.Text = $"{tavern?.Name ?? "Tavern"} · {_locationName(_application.GetActivityPosition(party.Id))}";
        foreach (var _ in _application.GetGossips(party.Id, tavernId))
        {
            var row = new GossipRow();
            _list.AddChild(row.Panel);
            _rows.Add(row);
        }
    }

    private void Listen()
    {
        if (_party is not { } party || _tavernId is not { } tavernId || _heroId is not { } heroId)
        {
            return;
        }

        if (party.Plan?.Status == PartyPlanStatus.Draft)
        {
            if (_application.AddPlanStep(party.Id, new PartyPlanStep(PartyPlanAction.Gossip, Amount: 1, TargetId: tavernId, HeroId: heroId)))
                Close();
        }
        else if (_application.StartGossip(party.Id, heroId, tavernId))
        {
            Sync();
        }
    }

    private void Close()
    {
        Hide();
        Closed?.Invoke();
    }

    /// <summary>One gossip: "???" and its bar, or its text once the bar is full.</summary>
    private sealed class GossipRow
    {
        private readonly Label _title = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        private readonly Label _detail = new() { ThemeTypeVariation = "SecondaryLabel" };
        private readonly ProgressBar _bar = new() { ShowPercentage = false, Step = 0 };

        internal GossipRow()
        {
            Panel = new PanelContainer { ThemeTypeVariation = "ActivityRow" };
            var rows = new VBoxContainer();
            rows.AddThemeConstantOverride("separation", 6);
            rows.AddChild(_title);
            rows.AddChild(_detail);
            rows.AddChild(_bar);
            Panel.AddChild(rows);
        }

        internal PanelContainer Panel { get; }

        internal void Show(GossipStatus status)
        {
            _title.Text = status.IsComplete ? status.Gossip.Text : UnknownTitle;
            _detail.Text = status.IsComplete ? "Complete" : $"{status.Progress:N0} / {status.Gossip.RequiredProgress:N0}";
            _bar.MaxValue = status.Gossip.RequiredProgress;
            _bar.Value = status.Progress;
        }
    }
}
