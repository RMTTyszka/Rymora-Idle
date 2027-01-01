using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.World;
using RymoraLandOfHeroes.GodotAdapter.Content;
using RymoraLandOfHeroes.GodotAdapter.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>Whether the party can go to a map tile, as the travel map and its action menu read it.</summary>
internal enum TileAccessKind { Here, Blocked, NoRoute, Reachable }

internal readonly record struct TileAccess(TileAccessKind Kind, float TravelSeconds = 0);

/// <summary>The travel map shown in the middle of the dashboard; a click on a tile is reported to the dashboard, which owns what happens next.</summary>
public partial class HeroTravelMapPresenter : PanelContainer
{
    private const int PlaceNameFontSize = 15;

    private GameApplication _application = null!;
    private Func<TilePosition, string> _locationName = null!;
    private Control _canvas = null!;
    private TileMapLayer _terrain = null!;
    private MapSpriteLayer _sprites = null!;
    private Label _selection = null!;
    private Rect2 _mapBounds;
    private GameParty? _party;
    private TilePosition? _origin;
    private TilePosition? _actualPosition;
    private TilePosition? _destination;
    private bool _isDefeated;
    private bool _drafting;
    private int _knownPlaces;
    private string _houseKey = string.Empty;
    private TilePosition[] _placePositions = [];

    /// <summary>A map tile was clicked; the position is where the click happened on the screen.</summary>
    internal event Action<TilePosition, Vector2I>? TileClicked;

    internal void Bind(GameApplication application, TileMapLayer terrain, TerrainTileCatalog terrainTiles,
        Func<TilePosition, string> locationName)
    {
        _application = application;
        _locationName = locationName;
        _canvas = GetNode<Control>("%TravelMapCanvas");
        _selection = GetNode<Label>("%TravelMapSelection");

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
        _placePositions = application.World.Tiles.Where(tile => tile.Place is not null).Select(tile => tile.Position).ToArray();
        _sprites = MapSpriteLayer.Create(terrain, terrainTiles,
            application.World.Tiles.Select(tile => tile.Place).OfType<PlaceDefinition>());
        _terrain.AddChild(_sprites);
        _canvas.AddChild(_terrain);
        _canvas.Resized += FitMap;
        _canvas.Draw += DrawMarkers;
        _canvas.GuiInput += SelectDestination;
    }

    internal void Sync(GameParty party, TilePosition origin, bool drafting)
    {
        var knownPlaces = KnownPlacesKey(party);
        var houseKey = HouseKey();
        if (!IsVisibleInTree() || (_party == party && _origin == origin && _actualPosition == party.Position
            && _isDefeated == party.IsDefeated && _drafting == drafting && _knownPlaces == knownPlaces && _houseKey == houseKey))
        {
            return;
        }

        _knownPlaces = knownPlaces;
        _houseKey = houseKey;
        _party = party;
        _origin = origin;
        _actualPosition = party.Position;
        _isDefeated = party.IsDefeated;
        _drafting = drafting;
        _sprites.ShowKnownPlaces(position => _application.KnowsPlace(party.Id, position));
        _sprites.ShowHouse(_application.House?.Position, _application.BuiltHouseType?.Sprite);
        RefreshSelection();
        _canvas.QueueRedraw();
    }

    /// <summary>Identifies what the map shows of the house, so the map is redrawn when it is started, finished or upgraded.</summary>
    private string HouseKey() => _application.House is { } house ? $"{house.Position}:{house.BuiltTypeId}" : string.Empty;

    /// <summary>Identifies the set of places the party knows, so the map is redrawn when it learns a new one.</summary>
    private int KnownPlacesKey(GameParty party)
    {
        var key = new HashCode();
        foreach (var position in _placePositions.Where(position => _application.KnowsPlace(party.Id, position)))
        {
            key.Add(position);
        }

        return key.ToHashCode();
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
        TileClicked?.Invoke(_destination.Value, (Vector2I)(_canvas.GetScreenTransform() * click.Position));
    }

    /// <summary>Tells whether the party shown can go to <paramref name="destination"/>, and how long the trip takes.</summary>
    internal TileAccess AccessTo(TilePosition destination)
    {
        if (_party is not { } party)
        {
            return new TileAccess(TileAccessKind.NoRoute);
        }

        if (destination == _origin && party.HasHero)
        {
            return new TileAccess(TileAccessKind.Here);
        }

        if (!_application.World.IsWalkable(destination))
        {
            return new TileAccess(TileAccessKind.Blocked);
        }

        var canReach = _drafting || (party.HasHero && (!party.IsDefeated || (_application.KnowsPlace(party.Id, destination)
            && _application.World.HasChurch(destination))));
        return canReach && _application.PreviewTravelActivity(party.Id, destination) is { } route
            ? new TileAccess(TileAccessKind.Reachable, route.TravelDuration)
            : new TileAccess(TileAccessKind.NoRoute);
    }

    private void RefreshSelection()
    {
        if (_destination is not { } destination || _party is null)
        {
            _selection.Text = "";
            return;
        }

        var label = $"{_locationName(destination)} ({destination.X}, {destination.Y})";
        var access = AccessTo(destination);
        _selection.Text = access.Kind switch
        {
            TileAccessKind.Here => $"{label} · {(_drafting ? "Planned location" : "Current location")}",
            TileAccessKind.Blocked => $"{label} · Blocked",
            TileAccessKind.NoRoute => $"{label} · No route",
            _ => $"{label} · {access.TravelSeconds:0.#} s"
        };
    }

    private void DrawMarkers()
    {
        var radius = Mathf.Clamp(12 * _terrain.Scale.X, 2, 9);
        var knownPlaces = new List<(string Name, Vector2 Center)>();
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
            else if (tile.Place is { } place && _party is { } party && _application.KnowsPlace(party.Id, tile.Position))
            {
                var center = ToCanvasPosition(tile.Position);
                if (!_sprites.ShowsPlaceSprite(tile.Position))
                {
                    _canvas.DrawCircle(center, radius, Colors.Gold, true, -1, true);
                }

                knownPlaces.Add((place.Name, center));
            }
        }

        if (_application.House is { } house)
        {
            var center = ToCanvasPosition(house.Position);
            if (!_sprites.ShowsHouseSprite)
            {
                _canvas.DrawCircle(center, radius, Colors.SandyBrown, true, -1, true);
            }

            knownPlaces.Add(("House", center));
        }

        foreach (var (name, center) in knownPlaces)
        {
            DrawPlaceName(name, center);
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
            var color = AccessTo(destination).Kind == TileAccessKind.Reachable ? Colors.LightSkyBlue : Colors.LightGray;
            _canvas.DrawCircle(ToCanvasPosition(destination), radius + 5, color, false, 2, true);
        }
    }

    /// <summary>Writes the name of a known place centered just under its tile, outlined so it reads over any terrain.</summary>
    private void DrawPlaceName(string name, Vector2 tileCenter)
    {
        var font = _canvas.GetThemeDefaultFont();
        var width = font.GetStringSize(name, HorizontalAlignment.Left, -1, PlaceNameFontSize).X;
        var baseline = tileCenter + new Vector2(-width / 2, _terrain.TileSet.TileSize.Y * _terrain.Scale.Y / 2 + PlaceNameFontSize);
        _canvas.DrawStringOutline(font, baseline, name, HorizontalAlignment.Left, -1, PlaceNameFontSize, 5, Colors.Black);
        _canvas.DrawString(font, baseline, name, HorizontalAlignment.Left, -1, PlaceNameFontSize, Colors.White);
    }

    private Vector2 ToCanvasPosition(TilePosition position) =>
        _terrain.Transform * _terrain.MapToLocal(new Vector2I(position.X, position.Y));
}
