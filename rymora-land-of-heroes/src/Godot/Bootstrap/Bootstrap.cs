using System;
using System.Globalization;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;
using RymoraLandOfHeroes.GodotAdapter.Content;
using RymoraLandOfHeroes.GodotAdapter.Data;
using RymoraLandOfHeroes.GodotAdapter.Presentation;
using RymoraLandOfHeroes.GodotAdapter.World;

namespace RymoraLandOfHeroes.GodotAdapter.Bootstrap;

public partial class Bootstrap : Node2D
{
    private enum ContextAction
    {
        Move = 1,
        Mine = 2,
        CutWood = 3,
        Hunt = 4,
        Fish = 5,
        GatherHerbs = 6,
        Prospect = 7
    }

    private GameApplication? _application;
    private WorldTileMapAdapter? _worldAdapter;
    private PartyPresenter? _partyPresenter;
    private CombatPresenter? _combatPresenter;
    private HudPresenter? _hudPresenter;
    private MacrosPresenter? _macrosPresenter;
    private HeroDashboardPresenter? _heroDashboard;
    private JsonSaveStore? _saveStore;
    private Button? _macrosButton;
    private PopupMenu? _contextMenu;
    private GameContent? _content;
    private MaterialItem? _startupMineMaterial;
    private TilePosition _contextMenuTarget;
    private CombatInstance? _observedCombat;
    private bool _miningLogged;
    private bool _wasInCombat;
    private float _elapsed;
    private float _saveElapsed;

    public override void _Ready()
    {
        UseGameCulture();
        var terrainLayer = GetNode<TileMapLayer>("TerrainLayer");
        var regionLayer = GetNode<TileMapLayer>("RegionLayer");
        var zoneLayer = GetNode<TileMapLayer>("ZoneLayer");
        var demoMapBuilder = GetNode<DemoTileMapBuilder>("DemoTileMapBuilder");
        _worldAdapter = GetNode<WorldTileMapAdapter>("WorldTileMapAdapter");
        _partyPresenter = GetNode<PartyPresenter>("PartyPresenter");
        _combatPresenter = GetNode<CombatPresenter>("CombatLayer/CombatPresenter");
        _hudPresenter = GetNode<HudPresenter>("UiLayer/Hud");
        _macrosPresenter = GetNodeOrNull<MacrosPresenter>("UiLayer/MacrosModal");
        _macrosButton = GetNodeOrNull<Button>("UiLayer/MenuRail/Rows/MacrosButton");
        _heroDashboard = GetNodeOrNull<HeroDashboardPresenter>("HeroDashboardLayer/HeroDashboard");
        _contextMenu = GetNode<PopupMenu>("UiLayer/ContextMenu");
        _contextMenu.IdPressed += OnContextMenuIdPressed;
        if (_macrosButton is not null)
        {
            _macrosButton.Pressed += OpenMacrosModal;
        }

        if (_macrosPresenter is not null)
        {
            _macrosPresenter.Closed += OnMacrosModalClosed;
        }

        _content = JsonGameContentLoader.LoadDefault();
        var savePath = _heroDashboard is null ? "user://saves/save-1.json" : "user://saves/heroes-v1.json";
        _saveStore = new JsonSaveStore(ProjectSettings.GlobalizePath(savePath));

        regionLayer.Visible = false;
        zoneLayer.Visible = false;

        demoMapBuilder.Configure(_content.TerrainTiles, _content.Regions, _content.Zones);
        demoMapBuilder.TerrainLayer = terrainLayer;
        demoMapBuilder.RegionLayer = regionLayer;
        demoMapBuilder.ZoneLayer = zoneLayer;
        demoMapBuilder.BuildIfEmpty();

        _worldAdapter.Configure(_content.TerrainTiles, _content.Regions, _content.Zones, _content.Places, _content.Materials, _content.OreTables,
            _content.HazardMaterials);
        _worldAdapter.TerrainLayer = terrainLayer;
        _worldAdapter.RegionLayer = regionLayer;
        _worldAdapter.ZoneLayer = zoneLayer;
        var world = _worldAdapter.CreateWorld();
        _content.Creatures.ValidateEncounterLevels(world);
        var startPosition = _content.Places.FirstOrDefault(place => place.IsStart)?.Position
            ?? _worldAdapter.FindFirstPosition(TerrainType.Plain);
        var dashboardHome = _heroDashboard is null ? startPosition : world.FindNearestSafeSpotPosition(startPosition);
        var content = _content;
        var restored = _saveStore.TryLoad(save => SaveRestorer.Restore(
            save, world, content.Config, content.Creatures.CreateCreature, currentWeapons: content.Weapons.GetAllWeapons(), powers: content.Powers,
            currentMaterials: content.Materials.GetAllMaterials(), currentEquipment: content.OtherEquipment,
            recipes: content.Recipes));
        foreach (var warning in _saveStore.LoadWarnings)
        {
            GD.PushWarning(warning);
        }

        var saveLoaded = restored is not null;
        _application = restored
            ?? (_heroDashboard is not null
                ? BootstrapCoreFactory.CreateHeroDashboardGame(world, dashboardHome, _content)
                : BootstrapCoreFactory.CreateApplication(world, startPosition, _content));
        if (_application.UI.SelectedPartyId is null)
        {
            _application.SelectParty(BootstrapCoreFactory.PartyId);
        }

        if (_heroDashboard is not null)
        {
            terrainLayer.Hide();
            GetNode<CanvasLayer>("UiLayer").Hide();
            _heroDashboard.Bind(_application, _content, _macrosPresenter);
            return;
        }

        var queued = false;
        if (!saveLoaded && _worldAdapter.GetMaterialForAction(
            startPosition, PartyActionType.Mine, _content.Materials) is { } material)
        {
            _startupMineMaterial = material;
            queued = _application.EnqueueAction(
                BootstrapCoreFactory.PartyId,
                new PartyActionRequest(
                    PartyActionType.Mine,
                    PartyActionEndType.ByCount,
                    _application.Config.Collection.MiningActionTime,
                    LimitCount: 1,
                    ItemName: material.Name,
                    ItemLevel: material.Level,
                    ItemWeight: material.Weight));
        }

        _partyPresenter.Sync(_application.Parties.Get(BootstrapCoreFactory.PartyId), _worldAdapter);
        _macrosPresenter?.Bind(_application, _application.Parties.Get(BootstrapCoreFactory.PartyId));

        GD.Print($"Rymora Godot bootstrap ready. World from TileMapLayer. Save loaded: {saveLoaded}. Mine queued: {queued}.");
    }

    public override void _Process(double delta)
    {
        if (_application is null || _worldAdapter is null || _partyPresenter is null || _combatPresenter is null || _hudPresenter is null)
        {
            return;
        }

        _elapsed += (float)delta;
        _application.Update((float)delta);
        _saveElapsed += (float)delta;
        if (_application.Config.Save.AutoSaveIntervalSeconds > 0
            && _saveElapsed >= _application.Config.Save.AutoSaveIntervalSeconds)
        {
            SaveCurrentGame();
            _saveElapsed = 0;
        }

        if (_heroDashboard is not null)
        {
            _heroDashboard.Sync();
            return;
        }

        var party = _application.Parties.Get(BootstrapCoreFactory.PartyId);
        _partyPresenter.Sync(party, _worldAdapter);
        _hudPresenter.Sync(_application, party);
        _macrosPresenter?.Bind(_application, party);
        SyncCombatOverlay(party.IsInCombat);

        if (_startupMineMaterial is null)
        {
            return;
        }

        var quantity = party.Members.Sum(hero => hero.Inventory.GetQuantity(_startupMineMaterial.Name, _startupMineMaterial.Level));
        if (_miningLogged || quantity <= 0)
        {
            return;
        }

        _miningLogged = true;
        GD.Print($"Rymora Core loop OK. {_startupMineMaterial.Name}={quantity}. Elapsed={_elapsed:0.00}s.");
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
        {
            SaveCurrentGame();
        }
    }

    private void SaveCurrentGame()
    {
        if (_application is null || _saveStore is null)
        {
            return;
        }

        _saveStore.Save(_application.CreateSaveData(DateTimeOffset.UtcNow));
        GD.Print("Rymora game saved.");
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_heroDashboard is not null || _application is null || _worldAdapter is null || @event is not InputEventMouseButton mouseButton)
        {
            return;
        }

        if (!mouseButton.Pressed)
        {
            return;
        }

        if (_application.Parties.Get(BootstrapCoreFactory.PartyId).IsInCombat)
        {
            return;
        }

        if (mouseButton.ButtonIndex == MouseButton.Right)
        {
            ShowContextMenu(mouseButton);
            return;
        }

        if (mouseButton.ButtonIndex != MouseButton.Left)
        {
            return;
        }

        if (_application.Parties.Get(BootstrapCoreFactory.PartyId).Automation.Recording is not null)
        {
            return;
        }

        EnqueueTravel(_worldAdapter.ToTilePosition(GetGlobalMousePosition()), clearQueue: true);
    }

    private void ShowContextMenu(InputEventMouseButton mouseButton)
    {
        if (_application is null || _worldAdapter is null || _contextMenu is null)
        {
            return;
        }

        _contextMenuTarget = _worldAdapter.ToTilePosition(GetGlobalMousePosition());
        _contextMenu.Clear();

        if (_worldAdapter.HasTile(_contextMenuTarget))
        {
            var terrain = _application.World.GetTerrain(_contextMenuTarget);
            if (terrain.IsWalkable)
            {
                _contextMenu.AddItem("Move", (int)ContextAction.Move);
            }

            if (_application.World.GetMiningTable(_contextMenuTarget) is not null)
            {
                _contextMenu.AddItem("Mine", (int)ContextAction.Mine);
            }

            if (terrain.AllowsWoodcutting)
            {
                _contextMenu.AddItem("Cut Wood", (int)ContextAction.CutWood);
            }

            AddHazardGatheringItem("Hunt", ContextAction.Hunt, PartyActionType.Hunt);
            AddHazardGatheringItem("Fish", ContextAction.Fish, PartyActionType.Fish);
            AddHazardGatheringItem("Gather Herbs", ContextAction.GatherHerbs, PartyActionType.GatherHerbs);
            AddHazardGatheringItem("Prospect", ContextAction.Prospect, PartyActionType.Prospect);
        }

        _contextMenu.Position = new Vector2I((int)mouseButton.Position.X, (int)mouseButton.Position.Y);
        _contextMenu.Popup();
    }

    private void AddHazardGatheringItem(string label, ContextAction contextAction, PartyActionType action)
    {
        if (_application!.World.GetHazardMaterials(_contextMenuTarget, action).Count > 0)
        {
            _contextMenu!.AddItem(label, (int)contextAction);
        }
    }

    private void OpenMacrosModal()
    {
        _hudPresenter?.Hide();
        _macrosPresenter?.Show();
    }

    private void OnMacrosModalClosed()
    {
        _hudPresenter?.Show();
    }

    private void OnContextMenuIdPressed(long id)
    {
        var action = (ContextAction)id;
        if (_application?.Parties.Get(BootstrapCoreFactory.PartyId).Automation.Recording is not null)
        {
            RecordContextAction(action);
            return;
        }

        switch (action)
        {
            case ContextAction.Move:
                EnqueueTravel(_contextMenuTarget, clearQueue: true);
                break;
            case ContextAction.Mine or ContextAction.CutWood or ContextAction.Hunt or ContextAction.Fish or ContextAction.GatherHerbs or ContextAction.Prospect:
                EnqueueGather(_contextMenuTarget, ToGatheringAction(action).ActionType);
                break;
        }
    }

    private void RecordContextAction(ContextAction action)
    {
        if (_application is null || _worldAdapter is null || _content is null || !_worldAdapter.HasTile(_contextMenuTarget))
        {
            return;
        }

        switch (action)
        {
            case ContextAction.Move:
                _application.RecordMoveAction(BootstrapCoreFactory.PartyId, _contextMenuTarget);
                GD.Print($"Recorded MoveTo ({_contextMenuTarget.X}, {_contextMenuTarget.Y}).");
                break;
            case ContextAction.Mine or ContextAction.CutWood or ContextAction.Hunt or ContextAction.Fish or ContextAction.GatherHerbs or ContextAction.Prospect:
                RecordGatherAction(ToGatheringAction(action));
                break;
        }
    }

    private static GatheringAction ToGatheringAction(ContextAction action) => action switch
    {
        ContextAction.Mine => GatheringAction.Mining,
        ContextAction.CutWood => GatheringAction.Woodcutting,
        ContextAction.Hunt => GatheringAction.Hunting,
        ContextAction.Fish => GatheringAction.Fishing,
        ContextAction.GatherHerbs => GatheringAction.HerbGathering,
        ContextAction.Prospect => GatheringAction.Prospecting,
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Context action does not gather materials.")
    };

    /// <summary>
    /// Whether <paramref name="action"/> can collect on <paramref name="target"/>, and the material the player collects
    /// there when the tile does not decide it on every cycle.
    /// </summary>
    private bool TryGetGatheringTarget(TilePosition target, PartyActionType action, out MaterialItem? material)
    {
        material = null;
        if (_application!.World.DecidesGatheredMaterial(action))
        {
            return _application.World.GetGatheringMaterials(target, action) is { Count: > 0 };
        }

        material = _worldAdapter!.GetMaterialForAction(target, action, _content!.Materials);
        return material is not null;
    }

    private void RecordGatherAction(GatheringAction gathering)
    {
        if (_application is null || _worldAdapter is null || _content is null)
        {
            return;
        }

        if (!TryGetGatheringTarget(_contextMenuTarget, gathering.ActionType, out var material))
        {
            GD.Print($"Cannot record {gathering.MacroKind}. Tile has no material.");
            return;
        }

        _application.RecordGatherAction(
            BootstrapCoreFactory.PartyId,
            _contextMenuTarget,
            gathering.MacroKind,
            material?.Name,
            material?.Level,
            material?.Weight,
            material?.Id);
        GD.Print($"Recorded {gathering.MacroKind} at ({_contextMenuTarget.X}, {_contextMenuTarget.Y}).");
    }

    private bool EnqueueTravel(TilePosition destination, bool clearQueue)
    {
        if (_application is null)
        {
            return false;
        }

        var party = _application.Parties.Get(BootstrapCoreFactory.PartyId);
        var isWalkable = _application.World.IsWalkable(destination);
        var path = _application.World.FindPath(party.Position, destination);
        if (!isWalkable || (path.Count == 0 && party.Position != destination))
        {
            GD.Print($"Travel rejected. Current=({party.Position.X}, {party.Position.Y}). Destination=({destination.X}, {destination.Y}). Walkable={isWalkable}. Path={path.Count}.");
            return false;
        }

        if (clearQueue)
        {
            _application.ClearActionQueueForManualAction(BootstrapCoreFactory.PartyId);
        }

        var queued = _application.EnqueueAction(
            BootstrapCoreFactory.PartyId,
            new PartyActionRequest(
                PartyActionType.Travel,
                PartyActionEndType.ByCount,
                _application.Config.Travel.ActionTime,
                Destination: destination));

        var status = queued ? "queued" : "rejected";
        GD.Print($"Travel {status}. Current=({party.Position.X}, {party.Position.Y}). Destination=({destination.X}, {destination.Y}). Path={path.Count}.");
        return queued;
    }

    private void EnqueueGather(
        TilePosition target,
        PartyActionType actionType)
    {
        if (_application is null || _worldAdapter is null || _content is null || !_worldAdapter.HasTile(target))
        {
            return;
        }

        if (!GatheringAction.For(actionType).IsAllowedOn(_application.World.GetTerrain(target)))
        {
            GD.Print($"{actionType} rejected. Tile=({target.X}, {target.Y}).");
            return;
        }

        if (!TryGetGatheringTarget(target, actionType, out var material))
        {
            GD.Print($"{actionType} rejected. Tile has no material. Tile=({target.X}, {target.Y}).");
            return;
        }

        var party = _application.Parties.Get(BootstrapCoreFactory.PartyId);
        var path = _application.World.FindPath(party.Position, target);
        if (party.Position != target && path.Count == 0)
        {
            GD.Print($"{actionType} rejected. No path to ({target.X}, {target.Y}).");
            return;
        }

        _application.ClearActionQueueForManualAction(BootstrapCoreFactory.PartyId);
        if (party.Position != target && !EnqueueTravel(target, clearQueue: false))
        {
            return;
        }

        var queued = _application.EnqueueAction(
            BootstrapCoreFactory.PartyId,
            new PartyActionRequest(
                actionType,
                PartyActionEndType.ByCount,
                _application.Config.Collection.GetGatheringActionTime(actionType),
                LimitCount: 1,
                ItemName: material?.Name,
                ItemLevel: material?.Level,
                ItemWeight: material?.Weight));

        var status = queued ? "queued" : "rejected";
        GD.Print($"{actionType} {status}. Target=({target.X}, {target.Y}).");
    }

    private void SyncCombatOverlay(bool isInCombat)
    {
        if (_application is null || _combatPresenter is null)
        {
            return;
        }

        if (isInCombat && _application.ActiveCombats.TryGetValue(BootstrapCoreFactory.PartyId, out var combat))
        {
            ObserveCombat(combat);
            _combatPresenter.Sync(combat);
            _wasInCombat = true;
            return;
        }

        _combatPresenter.Sync(null);
        StopObservingCombat();
        if (_wasInCombat)
        {
            _wasInCombat = false;
            GD.Print("Combat finished. Returned to map.");
        }
    }

    private void ObserveCombat(CombatInstance combat)
    {
        if (ReferenceEquals(_observedCombat, combat))
        {
            return;
        }

        StopObservingCombat();
        _observedCombat = combat;
        _observedCombat.OnEvent += OnCombatEvent;
        _combatPresenter?.ClearHistory();
        GD.Print("Encounter started. Combat screen active.");
    }

    private void StopObservingCombat()
    {
        if (_observedCombat is null)
        {
            return;
        }

        _observedCombat.OnEvent -= OnCombatEvent;
        _observedCombat = null;
    }

    private void OnCombatEvent(CombatEvent combatEvent)
    {
        _combatPresenter?.AddEvent(combatEvent);
        GD.Print($"Combat {combatEvent.Type}: {combatEvent.Source.Creature.Name} -> {combatEvent.Target.Creature.Name}, dmg={combatEvent.Damage:0.0}.");
    }

    /// <summary>The game is in English, so numbers read the same on every machine, such as "1,250.5".</summary>
    private static void UseGameCulture()
    {
        var culture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.CurrentCulture = culture;
    }
}
