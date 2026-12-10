using Godot;
using RymoraLandOfHeroes.Core.Combat;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// Shows how far a combatant is into casting a power, with the power's name over the bar.
/// It keeps its height while nobody is casting, so the combatant panels do not jump when a cast begins or is cancelled.
/// </summary>
public partial class CastingBar : ProgressBar
{
    private const float BarHeight = 20;
    private const int NameFontSize = 13;

    private readonly Label _powerName = new();

    public CastingBar()
    {
        ThemeTypeVariation = "CastBar";
        MaxValue = 1;
        Step = 0;
        ShowPercentage = false;
        CustomMinimumSize = new Vector2(0, BarHeight);
        MouseFilter = MouseFilterEnum.Pass;

        _powerName.SetAnchorsPreset(LayoutPreset.FullRect);
        _powerName.HorizontalAlignment = HorizontalAlignment.Center;
        _powerName.VerticalAlignment = VerticalAlignment.Center;
        _powerName.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _powerName.MouseFilter = MouseFilterEnum.Ignore;
        _powerName.AddThemeFontSizeOverride("font_size", NameFontSize);
        AddChild(_powerName);
    }

    /// <summary>Follows the cast of the combatant, or empties the bar when it is not casting.</summary>
    internal void Follow(CombatPowerCast? cast, string? powerName)
    {
        Value = cast?.Progress ?? 0;
        _powerName.Text = cast is null ? string.Empty : powerName;
        TooltipText = cast is null ? string.Empty : $"Casting {powerName} on {cast.Target.Creature.Name}";
    }
}
