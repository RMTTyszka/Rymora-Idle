using System;
using System.Collections.Generic;
using Godot;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>One row of a <see cref="MapActionMenu"/>: what the player can do at the clicked tile.</summary>
internal readonly record struct MapActionChoice(string Title, string? Detail, Action Pick, bool Enabled = true);

/// <summary>
/// Small popup that opens beside a click on the travel map and lists what the party can do at that tile.
/// Picking a row closes the popup and runs the row's action.
/// </summary>
internal sealed partial class MapActionMenu : PopupPanel
{
    private const int MinimumWidth = 260;

    private readonly Label _title = new() { ThemeTypeVariation = "HeroName" };
    private readonly Label _status = new()
    {
        ThemeTypeVariation = "SecondaryLabel",
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        CustomMinimumSize = new Vector2(MinimumWidth, 0)
    };
    private readonly VBoxContainer _rows = new();

    public MapActionMenu()
    {
        var margin = new MarginContainer();
        foreach (var side in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" })
        {
            margin.AddThemeConstantOverride(side, 10);
        }

        var content = new VBoxContainer { CustomMinimumSize = new Vector2(MinimumWidth, 0) };
        content.AddThemeConstantOverride("separation", 6);
        content.AddChild(_title);
        content.AddChild(_status);
        content.AddChild(new HSeparator());
        content.AddChild(_rows);
        margin.AddChild(content);
        AddChild(margin);
    }

    /// <summary>Shows the menu with its top-left corner at <paramref name="screenPosition"/>; the window keeps it inside the screen.</summary>
    internal void Open(string title, string status, IReadOnlyList<MapActionChoice> choices, Vector2I screenPosition)
    {
        AddThemeStyleboxOverride("panel", GetThemeStylebox("panel", "PanelContainer"));
        _title.Text = title;
        _status.Text = status;
        _status.Visible = status.Length > 0;
        foreach (var row in _rows.GetChildren())
        {
            _rows.RemoveChild(row);
            row.QueueFree();
        }

        foreach (var choice in choices)
        {
            _rows.AddChild(CreateRow(choice));
        }

        Size = Vector2I.Zero;
        Popup(new Rect2I(screenPosition, Vector2I.Zero));
    }

    private Button CreateRow(MapActionChoice choice)
    {
        var button = new Button
        {
            Text = choice.Detail is null ? choice.Title : $"{choice.Title}  ·  {choice.Detail}",
            Alignment = HorizontalAlignment.Left,
            Disabled = !choice.Enabled,
            CustomMinimumSize = new Vector2(0, 36)
        };
        button.Pressed += () =>
        {
            Hide();
            choice.Pick();
        };
        return button;
    }
}
