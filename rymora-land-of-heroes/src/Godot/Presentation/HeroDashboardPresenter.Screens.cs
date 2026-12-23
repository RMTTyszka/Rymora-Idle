using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// The dashboard is a fixed shell: the party menu on the left never goes away and the stage beside it shows either the
/// home (hero card, map, activities) or one screen opened from the menu or from a map action.
/// </summary>
public partial class HeroDashboardPresenter
{
    private readonly List<Button> _menuButtons = new();
    private Button? _activeMenuButton;

    /// <summary>Makes <paramref name="button"/> open <paramref name="screen"/> in the stage, replacing whatever the stage shows.</summary>
    private Button RegisterMenuScreen(string buttonPath, Control screen, Action open) =>
        RegisterMenuScreen(GetNode<Button>(buttonPath), screen, open);

    private Button RegisterMenuScreen(Button button, Control screen, Action open)
    {
        button.ToggleMode = true;
        _menuButtons.Add(button);
        button.Pressed += () =>
        {
            if (!screen.Visible)
            {
                LeaveOpenScreens();
                _activeMenuButton = button;
                OpenScreen(open);
            }

            SyncMenuSelection();
        };
        return button;
    }

    /// <summary>Puts a screen in the stage in place of the home; <paramref name="open"/> is the screen's own way of showing itself.</summary>
    private void OpenScreen(Action open)
    {
        _home.Hide();
        open();
        if (!_stage.GetChildren().OfType<Control>().Any(child => child.Visible))
        {
            ShowHome();
            return;
        }

        SyncMenuSelection();
    }

    /// <summary>Brings the home back to the stage, as the Back button of every screen does.</summary>
    private void ShowHome()
    {
        _activeMenuButton = null;
        _home.Show();
        SyncMenuSelection();
        Sync();
    }

    /// <summary>Hides the screen the stage shows, finishing any plan the map left waiting on it, before another one takes its place.</summary>
    private void LeaveOpenScreens()
    {
        foreach (var screen in _stage.GetChildren().OfType<Control>().Where(child => child != _home && child.Visible))
        {
            screen.Hide();
        }

        FinishMapPlan();
    }

    private void SyncMenuSelection()
    {
        foreach (var button in _menuButtons)
        {
            button.SetPressedNoSignal(button == _activeMenuButton);
        }
    }
}
