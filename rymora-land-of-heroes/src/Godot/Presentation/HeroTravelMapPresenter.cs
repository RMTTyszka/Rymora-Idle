using System;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.World;
using RymoraLandOfHeroes.GodotAdapter.Content;
using RymoraLandOfHeroes.GodotAdapter.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

public partial class HeroTravelMapPresenter : PanelContainer
{
    private GameApplication _application = null!;
    private Func<TilePosition, string> _locationName = null!;
    private Func<TilePosition, bool> _startTravel = null!;
    private Control _canvas = null!;
    private TileMapLayer _terrain = null!;
    private MapSpriteLayer _sprites = null!;
    private Button _confirm = null!;
    private Label _selection = null!;
    private Rect2 _mapBounds;
    private GameParty? _party;
    private TilePosition? _origin;
    private TilePosition? _actualPosition;
    private TilePosition? _destination;
    private bool _canTravel;
    private bool _isDefeated;
    private bool _drafting;

    internal event Action? Closed;

    internal void Bind(GameApplication application, TileMapLayer terrain, TerrainTileCatalog terrainTiles,
        Func<TilePosition, string> locationName, Func<TilePosition, bool> startTravel)
    {
        _application = application;
        _locationName = locationName;
        _startTravel = startTravel;
        _canvas = GetNode<Control>("%TravelMapCanvas");
        _confirm = GetNode<Button>("%TravelMapConfirm");
        _selection = GetNode<Label>("%TravelMapSelection");
        GetNode<Button>("%TravelMapBack").Pressed += Close;
        _confirm.Pressed += ConfirmTravel;

        _terrain = new TileMapLayer
        {
            TileSet = terrain.TileSet,
            NavigationEnabled = false,
            CollisionEnabled = false,
            OcclusionEnabled = false,
            ShowBehindParent = true
        };
        var tileSize = (Vector2)terrain.TileSet.TileSize;
        foreach (var cell in terrain.GetUsedCells())
        {
            _terrain.SetCell(cell, terrain.GetCellSourceId(cell), terrain.GetCellAtlasCoords(cell), terrain.GetCellAlternativeTile(cell));
            var bounds = new Rect2(terrain.MapToLocal(cell) - tileSize / 2, tileSize);
            _mapBounds = _mapBounds.HasArea() ? _mapBounds.Merge(bounds) : bounds;
        }
        _sprites = MapSpriteLayer.Create(terrain, terrainTiles,
            application.World.Tiles.Select(tile => tile.Place).OfType<PlaceDefinition>());
        _terrain.AddChild(_sprites);
        _canvas.AddChild(_terrain);
        _canvas.Resized += FitMap;
        _canvas.Draw += DrawMarkers;
        _canvas.GuiInput += SelectDestination;
    }

    internal void Open()
    {
        _party = null;
        _origin = null;
        _destination = null;
        RefreshSelection();
        Show();
        FitMap();
    }

    internal void Sync(GameParty party, TilePosition origin, bool canTravel, bool drafting)
    {
        if (!Visible || (_party == party && _origin == origin && _actualPosition == party.Position
            && _canTravel == canTravel && _isDefeated == party.IsDefeated && _drafting == drafting))
        {
            return;
        }

        _party = party;
        _origin = origin;
        _actualPosition = party.Position;
        _canTravel = canTravel;
        _isDefeated = party.IsDefeated;
        _drafting = drafting;
        _confirm.Text = drafting ? "Add travel" : "Travel";
        _sprites.ShowKnownPlaces(position => _application.KnowsPlace(party.Id, position));
        RefreshSelection();
        _canvas.QueueRedraw();
    }

    private void FitMap()
    {
        if (!_mapBounds.HasArea())
        {
            return;
        }

        var available = (_canvas.Size - new Vector2(24, 24)).Max(Vector2.One);
        var scale = Mathf.Min(available.X / _mapBounds.Size.X, available.Y / _mapBounds.Size.Y);
        _terrain.Scale = Vector2.One * scale;
        _terrain.Position = _canvas.Size / 2 - _mapBounds.GetCenter() * scale;
        _canvas.QueueRedraw();
    }

    private void SelectDestination(InputEvent input)
    {
        if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click)
        {
            return;
        }

        var cell = _terrain.LocalToMap(_terrain.Transform.AffineInverse() * click.Position);
        if (_terrain.GetCellSourceId(cell) == -1)
        {
            return;
        }

        _destination = new TilePosition(cell.X, cell.Y);
        RefreshSelection();
        _canvas.QueueRedraw();
        _canvas.AcceptEvent();
    }

    private void RefreshSelection()
    {
        _confirm.Disabled = true;
        if (_destination is not { } destination || _party is not { } party)
        {
            _selection.Text = "";
            return;
        }

        var label = $"{_locationName(destination)} ({destination.X}, {destination.Y})";
        if (destination == _origin && party.HasHero)
        {
            _selection.Text = $"{label} · {(_drafting ? "Planned location" : "Current location")}";
            return;
        }

        if (!_application.World.IsWalkable(destination))
        {
            _selection.Text = $"{label} · Blocked";
            return;
        }

        var canReach = _drafting || (party.HasHero && (!party.IsDefeated || (_application.KnowsPlace(party.Id, destination)
            && _application.World.HasChurch(destination))));
        var route = canReach ? _application.PreviewTravelActivity(party.Id, destination) : null;
        _selection.Text = route is null ? $"{label} · No route" : $"{label} · {route.TravelDuration:0.#} s";
        _confirm.Disabled = !_canTravel || route is null;
    }

    private void DrawMarkers()
    {
        var radius = Mathf.Clamp(12 * _terrain.Scale.X, 2, 9);
        foreach (var tile in _application.World.Tiles)
        {
            if (tile.IsBlocked)
            {
                var center = ToCanvasPosition(tile.Position);
                var offset = Vector2.One * radius;
                _canvas.DrawLine(center - offset, center + offset, Colors.Black, 2, true);
                offset.X = -offset.X;
                _canvas.DrawLine(center - offset, center + offset, Colors.Black, 2, true);
            }
            else if (tile.Place is not null && _party is { } party && _application.KnowsPlace(party.Id, tile.Position)
                && !_sprites.ShowsPlaceSprite(tile.Position))
            {
                _canvas.DrawCircle(ToCanvasPosition(tile.Position), radius, Colors.Gold, true, -1, true);
            }
        }

        if (_party is { HasHero: true } selected)
        {
            var center = ToCanvasPosition(selected.Position);
            _canvas.DrawCircle(center, radius + 2, Colors.Black, true, -1, true);
            _canvas.DrawCircle(center, radius, Colors.White, true, -1, true);
        }

        if (_drafting && _origin is { } origin && origin != _actualPosition)
        {
            _canvas.DrawCircle(ToCanvasPosition(origin), radius + 4, Colors.LightSkyBlue, false, 2, true);
        }

        if (_destination is { } destination)
        {
            var color = _confirm.Disabled ? Colors.LightGray : Colors.LightSkyBlue;
            _canvas.DrawCircle(ToCanvasPosition(destination), radius + 5, color, false, 2, true);
        }
    }

    private Vector2 ToCanvasPosition(TilePosition position) =>
        _terrain.Transform * _terrain.MapToLocal(new Vector2I(position.X, position.Y));

    private void ConfirmTravel()
    {
        if (!_confirm.Disabled && _destination is { } destination && _startTravel(destination))
        {
            Close();
        }
    }

    private void Close()
    {
        Hide();
        Closed?.Invoke();
    }
}
