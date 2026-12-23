using System;
using System.Collections.Generic;
using Godot;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.World;
using RymoraLandOfHeroes.GodotAdapter.Content;

namespace RymoraLandOfHeroes.GodotAdapter.World;

/// <summary>
/// Draws sprites on top of the terrain tiles: one sprite per tile, picked from the terrain's list (the pick depends only
/// on the tile position, so a tile shows the same sprite on every run), and the sprite of each place that has one.
/// A place's sprite replaces the terrain sprite of its tile while <see cref="ShowKnownPlaces"/> says the place is known.
/// </summary>
internal sealed partial class MapSpriteLayer : Node2D
{
    private const float FillRatio = 0.85f;

    private readonly Dictionary<string, Texture2D?> _textures = new();
    private readonly Dictionary<TilePosition, Sprite2D> _terrainSprites = new();
    private readonly Dictionary<TilePosition, Sprite2D> _placeSprites = new();

    public static MapSpriteLayer Create(TileMapLayer terrain, TerrainTileCatalog terrainTiles, IEnumerable<PlaceDefinition> places)
    {
        var layer = new MapSpriteLayer { YSortEnabled = true, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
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
            if (sprites.Count == 0 || LoadTexture(sprites[PickIndex(cell, sprites.Count)]) is not { } texture)
            {
                continue;
            }

            _terrainSprites[new TilePosition(cell.X, cell.Y)] = AddSprite(terrain, cell, texture);
        }
    }

    private void AddPlaceSprites(TileMapLayer terrain, IEnumerable<PlaceDefinition> places)
    {
        foreach (var place in places)
        {
            if (place.Sprite is not { } path || LoadTexture(path) is not { } texture)
            {
                continue;
            }

            var sprite = AddSprite(terrain, new Vector2I(place.Position.X, place.Position.Y), texture);
            sprite.Visible = false;
            _placeSprites[place.Position] = sprite;
        }
    }

    private Sprite2D AddSprite(TileMapLayer terrain, Vector2I cell, Texture2D texture)
    {
        var box = (Vector2)terrain.TileSet.TileSize * FillRatio;
        var size = texture.GetSize();
        var sprite = new Sprite2D
        {
            Texture = texture,
            Position = terrain.MapToLocal(cell),
            Scale = Vector2.One * Mathf.Min(box.X / size.X, box.Y / size.Y)
        };
        AddChild(sprite);
        return sprite;
    }

    private Texture2D? LoadTexture(string path)
    {
        if (_textures.TryGetValue(path, out var cached))
        {
            return cached;
        }

        var texture = ResourceLoader.Exists(path) ? CreateMipmappedTexture(ResourceLoader.Load<Texture2D>(path)) : null;
        if (texture is null)
        {
            GD.PushWarning($"Map sprite not found: {path}.");
        }

        _textures[path] = texture;
        return texture;
    }

    // The sprites are drawn much smaller than their files, so they need mipmaps to stay sharp instead of jagged.
    private static Texture2D? CreateMipmappedTexture(Texture2D? source)
    {
        var image = source?.GetImage();
        if (image is null)
        {
            return null;
        }

        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
