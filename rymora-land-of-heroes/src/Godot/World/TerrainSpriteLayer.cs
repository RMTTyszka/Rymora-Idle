using System.Collections.Generic;
using Godot;
using RymoraLandOfHeroes.GodotAdapter.Content;

namespace RymoraLandOfHeroes.GodotAdapter.World;

/// <summary>
/// Draws the sprites linked to each terrain on top of the terrain tiles: one sprite per tile, picked from the
/// terrain's list. The pick depends only on the tile position, so a tile shows the same sprite on every run.
/// </summary>
internal sealed partial class TerrainSpriteLayer : Node2D
{
    private const float FillRatio = 0.85f;

    private readonly Dictionary<string, Texture2D?> _textures = new();

    public static TerrainSpriteLayer Create(TileMapLayer terrain, TerrainTileCatalog terrainTiles)
    {
        var layer = new TerrainSpriteLayer { YSortEnabled = true, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
        layer.AddSprites(terrain, terrainTiles);
        return layer;
    }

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

    private void AddSprites(TileMapLayer terrain, TerrainTileCatalog terrainTiles)
    {
        var box = (Vector2)terrain.TileSet.TileSize * FillRatio;
        foreach (var cell in terrain.GetUsedCells())
        {
            var sprites = terrainTiles.GetByAtlasCoords(terrain.GetCellAtlasCoords(cell)).Sprites;
            if (sprites.Count == 0 || LoadTexture(sprites[PickIndex(cell, sprites.Count)]) is not { } texture)
            {
                continue;
            }

            var size = texture.GetSize();
            AddChild(new Sprite2D
            {
                Texture = texture,
                Position = terrain.MapToLocal(cell),
                Scale = Vector2.One * Mathf.Min(box.X / size.X, box.Y / size.Y)
            });
        }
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
            GD.PushWarning($"Terrain sprite not found: {path}.");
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
