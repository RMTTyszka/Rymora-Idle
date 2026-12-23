namespace RymoraLandOfHeroes.Core.World;

/// <summary>
/// An image the map draws on a tile: the <c>res://</c> path and a scale. A scale of 1 is the size the map fits the image
/// to; the map clips whatever goes past the tile.
/// </summary>
public sealed record SpriteDefinition
{
    public const double MinScale = 0.25;
    public const double MaxScale = 3.0;

    public SpriteDefinition(string path, double scale = 1.0)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("A sprite needs a path.", nameof(path));
        }

        if (double.IsNaN(scale) || scale < MinScale || scale > MaxScale)
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, $"A sprite scale goes from {MinScale} to {MaxScale}.");
        }

        Path = path;
        Scale = scale;
    }

    public string Path { get; }

    public double Scale { get; }
}
