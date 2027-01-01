using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.World;
using RymoraLandOfHeroes.GodotAdapter.Content;

namespace RymoraLandOfHeroes.GodotAdapter.World;

/// <summary>
/// Draws sprites on top of the terrain tiles, each cut at the edge of its tile: one sprite per tile, picked from the
/// terrain's list (the pick depends only on the tile position, so a tile shows the same sprite on every run), and the
/// sprite of each place that has one.
/// A place's sprite replaces the terrain sprite of its tile while <see cref="ShowKnownPlaces"/> says the place is known.
/// </summary>
internal sealed partial class MapSpriteLayer : Node2D
{
    private const float FillRatio = 0.85f;

    private readonly Dictionary<TilePosition, Polygon2D> _terrainSprites = new();
    private readonly Dictionary<TilePosition, Polygon2D> _placeSprites = new();
    private TileMapLayer _tiles = null!;
    private Polygon2D? _houseSprite;
    private TilePosition? _housePosition;

    public static MapSpriteLayer Create(TileMapLayer terrain, TerrainTileCatalog terrainTiles, IEnumerable<PlaceDefinition> places)
    {
        var layer = new MapSpriteLayer { YSortEnabled = true, TextureFilter = TextureFilterEnum.LinearWithMipmaps, _tiles = terrain };
        layer.AddTerrainSprites(terrain, terrainTiles);
        layer.AddPlaceSprites(terrain, places);
        return layer;
    }

    /// <summary>Shows the sprite of every known place instead of the terrain sprite under it; unknown places keep the terrain's.</summary>
    public void ShowKnownPlaces(Func<TilePosition, bool> isKnown)
    {
        foreach (var (position, sprite) in _placeSprites)
        {
            var known = isKnown(position);
            sprite.Visible = known;
            if (_terrainSprites.TryGetValue(position, out var terrainSprite))
            {
                terrainSprite.Visible = !known;
            }
        }
    }

    /// <summary>
    /// Shows the sprite of the player's house on its tile in place of the terrain sprite, or takes it away when the house has none
    /// (<paramref name="position"/> or <paramref name="sprite"/> null).
    /// </summary>
    public void ShowHouse(TilePosition? position, SpriteDefinition? sprite)
    {
        if (_housePosition is { } previous && _terrainSprites.TryGetValue(previous, out var covered))
        {
            covered.Visible = !ShowsPlaceSprite(previous);
        }

        _houseSprite?.QueueFree();
        _houseSprite = null;
        _housePosition = null;
        if (position is not { } tile || sprite is null)
        {
            return;
        }

        _houseSprite = AddSprite(_tiles, new Vector2I(tile.X, tile.Y), sprite);
        if (_houseSprite is null)
        {
            return;
        }

        _housePosition = tile;
        if (_terrainSprites.TryGetValue(tile, out var terrainSprite))
        {
            terrainSprite.Visible = false;
        }
    }

    /// <summary>Whether the sprite of the house is on the map right now.</summary>
    public bool ShowsHouseSprite => _houseSprite is not null;

    /// <summary>Whether the sprite of the place at <paramref name="position"/> is on the map right now.</summary>
    public bool ShowsPlaceSprite(TilePosition position) => _placeSprites.TryGetValue(position, out var sprite) && sprite.Visible;

    /// <summary>Index of the sprite a tile shows, stable for a given position and sprite count.</summary>
    internal static int PickIndex(Vector2I cell, int spriteCount)
    {
        unchecked
        {
            var mixed = (uint)cell.X * 0x9E3779B1u ^ (uint)cell.Y * 0x85EBCA6Bu;
            mixed ^= mixed >> 15;
            mixed *= 0x2C1B3C6Du;
            mixed ^= mixed >> 12;
            return (int)(mixed % (uint)spriteCount);
        }
    }

    private void AddTerrainSprites(TileMapLayer terrain, TerrainTileCatalog terrainTiles)
    {
        foreach (var cell in terrain.GetUsedCells())
        {
            var sprites = terrainTiles.GetByAtlasCoords(terrain.GetCellAtlasCoords(cell)).Sprites;
            if (sprites.Count == 0)
            {
                continue;
            }

            var sprite = AddSprite(terrain, cell, sprites[PickIndex(cell, sprites.Count)]);
            if (sprite is not null)
            {
                _terrainSprites[new TilePosition(cell.X, cell.Y)] = sprite;
            }
        }
    }

    private void AddPlaceSprites(TileMapLayer terrain, IEnumerable<PlaceDefinition> places)
    {
        foreach (var place in places)
        {
            if (place.Sprite is not { } definition
                || AddSprite(terrain, new Vector2I(place.Position.X, place.Position.Y), definition) is not { } sprite)
            {
                continue;
            }

            sprite.Visible = false;
            _placeSprites[place.Position] = sprite;
        }
    }

    /// <summary>
    /// Adds the sprite on a tile: the image fitted inside the tile, times the sprite's scale, and cut at the tile's edge.
    /// Returns null when the image is missing.
    /// </summary>
    private Polygon2D? AddSprite(TileMapLayer terrain, Vector2I cell, SpriteDefinition definition)
    {
        if (SpriteTextures.Load(definition.Path) is not { } texture)
        {
            return null;
        }

        var tileSize = (Vector2)terrain.TileSet.TileSize;
        var box = tileSize * FillRatio;
        var size = texture.GetSize();
        var factor = Mathf.Min(box.X / size.X, box.Y / size.Y) * (float)definition.Scale;
        var drawn = new Rect2(-size * factor / 2, size * factor);
        var visible = Geometry2D.IntersectPolygons(HexOutline(tileSize, terrain.TileSet.TileOffsetAxis), RectOutline(drawn));
        if (visible.Count == 0)
        {
            return null;
        }

        var outline = visible[0];
        var sprite = new Polygon2D
        {
            Texture = texture,
            Polygon = outline,
            UV = outline.Select(point => (point - drawn.Position) / factor).ToArray(),
            Position = terrain.MapToLocal(cell)
        };
        AddChild(sprite);
        return sprite;
    }

    private static Vector2[] RectOutline(Rect2 rect) =>
        [rect.Position, new(rect.End.X, rect.Position.Y), rect.End, new(rect.Position.X, rect.End.Y)];

    /// <summary>The hexagon of a tile, centered on its position: the TileSet's hex shape, a quarter of the side inset at each end.</summary>
    private static Vector2[] HexOutline(Vector2 tileSize, TileSet.TileOffsetAxisEnum offsetAxis)
    {
        Vector2[] unit = offsetAxis == TileSet.TileOffsetAxisEnum.Horizontal
            ? [new(0, -0.5f), new(0.5f, -0.25f), new(0.5f, 0.25f), new(0, 0.5f), new(-0.5f, 0.25f), new(-0.5f, -0.25f)]
            : [new(-0.5f, 0), new(-0.25f, -0.5f), new(0.25f, -0.5f), new(0.5f, 0), new(0.25f, 0.5f), new(-0.25f, 0.5f)];
        return unit.Select(point => point * tileSize).ToArray();
    }
}
