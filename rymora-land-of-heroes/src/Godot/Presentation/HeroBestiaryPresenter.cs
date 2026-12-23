using System;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Discovery;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>Lists every monster the heroes have killed with how much has been learned about it.</summary>
public partial class HeroBestiaryPresenter : PanelContainer
{
    private const int PortraitSize = 64;

    internal event Action? Closed;

    private GameApplication _application = null!;
    private Func<string, MonsterTemplate?> _findMonster = null!;
    private MonsterSheetPresenter _monsterSheet = null!;
    private bool _viewingSheet;
    private Label _summary = null!;
    private VBoxContainer _list = null!;
    private long _renderedRevision = -1;

    internal void Bind(GameApplication application, Func<string, MonsterTemplate?> findMonster, MonsterSheetPresenter monsterSheet)
    {
        _application = application;
        _findMonster = findMonster;
        _monsterSheet = monsterSheet;
        _monsterSheet.Closed += () =>
        {
            if (_viewingSheet)
            {
                _viewingSheet = false;
                Show();
            }
        };
        _summary = GetNode<Label>("%BestiarySummary");
        _list = GetNode<VBoxContainer>("%BestiaryList");
        GetNode<Button>("%BestiaryBack").Pressed += () =>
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
        var bestiary = _application.Bestiary;
        if (!Visible || bestiary.Revision == _renderedRevision)
        {
            return;
        }

        _renderedRevision = bestiary.Revision;
        foreach (var child in _list.GetChildren())
        {
            _list.RemoveChild(child);
            child.QueueFree();
        }

        var entries = DisplayOrder.ByName(bestiary.Entries, entry => entry.Name).ToArray();
        _summary.Text = entries.Length == 0
            ? "No monster killed yet."
            : $"{entries.Length} {(entries.Length == 1 ? "monster" : "monsters")} studied";
        var withPortraits = entries.Any(entry => _findMonster(entry.MonsterId)?.Sprite is not null);
        foreach (var entry in entries)
        {
            _list.AddChild(CreateRow(entry, withPortraits));
        }
    }

    private Control CreateRow(BestiaryEntry entry, bool withPortrait)
    {
        var config = _application.Config.Bestiary;
        var learned = Enum.GetValues<BestiaryTier>().Where(tier => entry.Progress >= config.GetThreshold(tier)).ToArray();
        var panel = new PanelContainer { ThemeTypeVariation = "ActivityRow" };
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        if (withPortrait)
        {
            row.AddChild(CreatePortrait(entry));
        }

        var name = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        name.AddChild(new Label { Text = entry.Name });
        name.AddChild(new Label
        {
            Text = learned.Length == 0 ? "Nothing learned yet" : "Learned: " + string.Join(" · ", learned.Select(TierLabel)),
            ThemeTypeVariation = "SecondaryLabel"
        });
        row.AddChild(name);
        row.AddChild(new Label { Text = $"Studied {entry.Progress}", ThemeTypeVariation = "StatusLabel", SizeFlagsVertical = SizeFlags.ShrinkCenter });
        if (_findMonster(entry.MonsterId) is { } template)
        {
            var open = new Button { Text = "Open", SizeFlagsVertical = SizeFlags.ShrinkCenter };
            open.Pressed += () => OpenSheet(entry.MonsterId, template);
            row.AddChild(open);
        }

        panel.AddChild(row);
        return panel;
    }

    /// <summary>The monster's portrait; a monster without a sprite gets an empty frame so every name lines up.</summary>
    private Control CreatePortrait(BestiaryEntry entry)
    {
        var portrait = new MonsterPortrait(PortraitSize) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        portrait.Display(_findMonster(entry.MonsterId)?.Sprite);
        return portrait;
    }

    private void OpenSheet(string monsterId, MonsterTemplate template)
    {
        _viewingSheet = true;
        Hide();
        _monsterSheet.Open(_application.GetMonsterSheet(monsterId, template), template.Sprite);
    }

    internal static string TierLabel(BestiaryTier tier) => tier switch
    {
        BestiaryTier.Attributes => "Attributes",
        BestiaryTier.Skills => "Skills",
        BestiaryTier.Weaknesses => "Weaknesses",
        BestiaryTier.Everything => "Details",
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Unknown bestiary tier.")
    };
}
