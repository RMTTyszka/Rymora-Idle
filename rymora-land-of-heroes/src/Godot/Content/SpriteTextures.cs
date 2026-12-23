using System.Collections.Generic;
using Godot;

namespace RymoraLandOfHeroes.GodotAdapter.Content;

/// <summary>
/// Loads the images of sprites once and keeps them. Sprites are drawn much smaller than their files, so each one gets
/// mipmaps to stay sharp instead of jagged.
/// </summary>
internal static class SpriteTextures
{
    private static readonly Dictionary<string, Texture2D?> Cache = new();

    /// <summary>The image at <paramref name="path"/>, or null (with a warning, once) when the file is missing.</summary>
    public static Texture2D? Load(string path)
    {
        if (Cache.TryGetValue(path, out var cached))
        {
            return cached;
        }

        var texture = ResourceLoader.Exists(path) ? WithMipmaps(ResourceLoader.Load<Texture2D>(path)) : null;
        if (texture is null)
        {
            GD.PushWarning($"Sprite not found: {path}.");
        }

        Cache[path] = texture;
        return texture;
    }

    private static Texture2D? WithMipmaps(Texture2D? source)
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
