using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Journal;
using RymoraLandOfHeroes.Core.World;
using RymoraLandOfHeroes.GodotAdapter.Content;
using RymoraLandOfHeroes.GodotAdapter.Data;
using RymoraLandOfHeroes.GodotAdapter.Presentation;
using RymoraLandOfHeroes.GodotAdapter.World;

namespace RymoraLandOfHeroes.GodotAdapter.Bootstrap;

public partial class Bootstrap : Node2D
{
    private GameApplication? _application;
    private HeroDashboardPresenter? _heroDashboard;
    private JsonSaveStore? _saveStore;
    private JsonlRollJournal? _rollJournal;
    private float _saveElapsed;

    public override void _Ready()
    {
        UseGameCulture();
        var terrainLayer = GetNode<TileMapLayer>("TerrainLayer");
        var regionLayer = GetNode<TileMapLayer>("RegionLayer");
        var zoneLayer = GetNode<TileMapLayer>("ZoneLayer");
        var worldAdapter = GetNode<WorldTileMapAdapter>("WorldTileMapAdapter");
        var macrosPresenter = GetNodeOrNull<MacrosPresenter>("UiLayer/MacrosModal");
        _heroDashboard = GetNode<HeroDashboardPresenter>("HeroDashboardLayer/HeroDashboard");

        var content = JsonGameContentLoader.LoadDefault();
        _saveStore = new JsonSaveStore(ProjectSettings.GlobalizePath(SaveLocations.HeroDashboard));

        regionLayer.Visible = false;
        zoneLayer.Visible = false;

        worldAdapter.Configure(content.TerrainTiles, content.Regions, content.Zones, content.Places, content.Materials,
            content.HazardMaterials, content.TileEncounters);
        worldAdapter.TerrainLayer = terrainLayer;
        worldAdapter.RegionLayer = regionLayer;
        worldAdapter.ZoneLayer = zoneLayer;
        var world = worldAdapter.CreateWorld();
        content.Creatures.ValidateEncounterLevels(world);
        var startPosition = content.Places.FirstOrDefault(place => place.IsStart)?.Position
            ?? worldAdapter.FindFirstPosition(TerrainType.Plain);
        var newGameHeroes = PendingNewGame.Take();
        var restored = newGameHeroes is not null ? null : _saveStore.TryLoad(save => SaveRestorer.Restore(
            save, world, content.Config, content.Creatures.CreateCreature, currentWeapons: content.Weapons.GetAllWeapons(), powers: content.Powers,
            currentMaterials: content.Materials.GetAllMaterials(), currentEquipment: content.OtherEquipment,
            recipes: content.Recipes, combatValues: content.CombatValues, effects: content.Effects, currentItems: content.Items, monsterDrops: content.Creatures,
            races: content.Creatures.Races, monsterOf: content.Creatures.Find, houseTypes: content.HouseTypes));
        foreach (var warning in _saveStore.LoadWarnings)
        {
            GD.PushWarning(warning);
        }

        if (newGameHeroes is null && restored is null)
        {
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, GameScenes.TitleScreen);
            return;
        }

        _application = restored
            ?? BootstrapCoreFactory.CreateHeroDashboardGame(world, startPosition, content, newGameHeroes!);
        if (_application.UI.SelectedPartyId is null)
        {
            _application.SelectParty(BootstrapCoreFactory.PartyId);
        }

        var journalDirectory = ProjectSettings.GlobalizePath(SaveLocations.RollJournals);
        if (newGameHeroes is not null)
        {
            JsonlRollJournal.DeleteAll(journalDirectory);
        }

        _rollJournal = new JsonlRollJournal(journalDirectory, DateTime.UtcNow);
        _application.RollJournal = _rollJournal;

        terrainLayer.Hide();
        GetNode<CanvasLayer>("UiLayer").Hide();
        _heroDashboard.Bind(_application, content, macrosPresenter, terrainLayer);
        if (newGameHeroes is not null)
        {
            _saveStore.Delete();
            SaveCurrentGame();
        }
    }

    public override void _Process(double delta)
    {
        if (_application is null || _heroDashboard is null)
        {
            return;
        }

        _application.Update((float)delta);
        _saveElapsed += (float)delta;
        if (_application.Config.Save.AutoSaveIntervalSeconds > 0
            && _saveElapsed >= _application.Config.Save.AutoSaveIntervalSeconds)
        {
            _saveElapsed = 0;
            SaveCurrentGame();
        }

        _heroDashboard.Sync();
    }

    public override void _Notification(int what)
    {
        if (what is (int)NotificationWMCloseRequest or (int)NotificationApplicationPaused)
        {
            SaveCurrentGame();
        }
    }

    public override void _ExitTree()
    {
        if (_rollJournal is null)
        {
            return;
        }

        _rollJournal.Dispose();
        if (_rollJournal.Failure is { } failure)
        {
            GD.PushWarning($"The roll journal stopped: {failure.Message}");
        }
    }

    /// <summary>A save that fails is reported and leaves the last good one in place; the game goes on and tries again at the next save.</summary>
    private void SaveCurrentGame()
    {
        if (_application is null || _saveStore is null)
        {
            return;
        }

        try
        {
            _saveStore.Save(_application.CreateSaveData(DateTimeOffset.UtcNow));
            GD.Print("Rymora game saved.");
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            GD.PushError($"The game could not be saved: {exception.Message}");
        }
    }

    /// <summary>The game is in English, so numbers read the same on every machine, such as "1,250.5".</summary>
    private static void UseGameCulture()
    {
        var culture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.CurrentCulture = culture;
    }
}
