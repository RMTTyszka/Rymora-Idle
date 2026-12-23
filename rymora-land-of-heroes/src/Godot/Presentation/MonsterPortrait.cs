using Godot;
using RymoraLandOfHeroes.Core.World;
using RymoraLandOfHeroes.GodotAdapter.Content;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// A framed square showing a monster's sprite: the image fitted inside the frame, times the sprite's scale, and cut at
/// the frame's edge. Without a sprite the frame stays empty.
/// </summary>
internal sealed partial class MonsterPortrait : PanelContainer
{
    private static readonly Color FrameColor = new(0f, 0f, 0f, 0.25f);
    private const int FrameRadius = 6;

    private readonly float _size;
    private readonly Control _canvas = new() { MouseFilter = MouseFilterEnum.Ignore };

    public MonsterPortrait(int size)
    {
        _size = size;
        CustomMinimumSize = new Vector2(size, size);
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Ignore;
        var frame = new StyleBoxFlat { BgColor = FrameColor };
        frame.SetCornerRadiusAll(FrameRadius);
        AddThemeStyleboxOverride("panel", frame);
        AddChild(_canvas);
    }

    /// <summary>Whether an image is showing.</summary>
    public bool HasImage { get; private set; }

    public void Display(SpriteDefinition? sprite)
    {
        foreach (var child in _canvas.GetChildren())
        {
            _canvas.RemoveChild(child);
            child.QueueFree();
        }

        var texture = sprite is null ? null : SpriteTextures.Load(sprite.Path);
        HasImage = texture is not null;
        if (sprite is null || texture is null)
        {
            return;
        }

        var drawn = new Vector2(_size, _size) * (float)sprite.Scale;
        _canvas.AddChild(new TextureRect
        {
            Texture = texture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps,
            MouseFilter = MouseFilterEnum.Ignore,
            Size = drawn,
            Position = (new Vector2(_size, _size) - drawn) / 2
        });
    }
}
