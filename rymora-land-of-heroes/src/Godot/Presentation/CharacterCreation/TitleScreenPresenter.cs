using System.Collections.Generic;
using Godot;
using RymoraLandOfHeroes.Core.CharacterCreation;
using RymoraLandOfHeroes.GodotAdapter.Bootstrap;
using RymoraLandOfHeroes.GodotAdapter.Content;
using RymoraLandOfHeroes.GodotAdapter.Data;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

public partial class TitleScreenPresenter : Control
{
    private JsonSaveStore _saveStore = null!;
    private Control _menu = null!;
    private CharacterCreationPresenter _creation = null!;
    private ConfirmationDialog _replaceSave = null!;
    private Button _continue = null!;

    public override void _Ready()
    {
        var content = JsonGameContentLoader.LoadDefault();
        _saveStore = new JsonSaveStore(ProjectSettings.GlobalizePath(SaveLocations.HeroDashboard));
        _menu = GetNode<Control>("%Menu");
        _creation = GetNode<CharacterCreationPresenter>("%CharacterCreation");
        _replaceSave = GetNode<ConfirmationDialog>("%ReplaceSaveDialog");
        _continue = GetNode<Button>("%ContinueButton");

        GetNode<Button>("%NewGameButton").Pressed += OnNewGame;
        _continue.Pressed += () => GetTree().ChangeSceneToFile(GameScenes.HeroDashboardGame);
        _replaceSave.Confirmed += OpenCreation;
        _creation.Bind(content);
        _creation.Started += OnStarted;
        _creation.Closed += ShowMenu;
        ShowMenu();
    }

    private void ShowMenu()
    {
        _menu.Show();
        _continue.Disabled = !_saveStore.Exists();
    }

    private void OnNewGame()
    {
        if (_saveStore.Exists())
        {
            _replaceSave.PopupCentered();
            return;
        }

        OpenCreation();
    }

    private void OpenCreation()
    {
        _menu.Hide();
        _creation.Open();
    }

    private void OnStarted(IReadOnlyList<HeroDraft> heroes)
    {
        PendingNewGame.Set(heroes);
        GetTree().ChangeSceneToFile(GameScenes.HeroDashboardGame);
    }
}
