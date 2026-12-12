using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>Shows how much a hero carries against what their Strength lets them carry, and how the weight affects them.</summary>
internal sealed class HeroLoadView
{
    private readonly Label _name = new()
    {
        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        ThemeTypeVariation = "SectionTitle",
        TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
    };
    private readonly Label _load = new() { ThemeTypeVariation = "SecondaryLabel" };
    private readonly ProgressBar _bar = new()
    {
        Step = 0,
        ShowPercentage = false,
        CustomMinimumSize = new Vector2(0, 8),
        MouseFilter = Control.MouseFilterEnum.Ignore
    };
    private readonly Label _status = new();
    private Encumbrance? _shownEncumbrance;

    public HeroLoadView()
    {
        Root.AddThemeConstantOverride("separation", 6);
        var heading = new HBoxContainer();
        heading.AddThemeConstantOverride("separation", 12);
        heading.AddChild(_name);
        heading.AddChild(_load);
        Root.AddChild(heading);
        Root.AddChild(_bar);
        Root.AddChild(_status);
    }

    public VBoxContainer Root { get; } = new();

    public void Sync(GameApplication application, Creature hero)
    {
        var capacity = application.GetCarryingCapacity(hero);
        var weight = hero.CarriedWeight;
        _name.Text = hero.Name;
        _load.Text = $"Load {Weight(weight)} / {Weight(capacity)}";
        _bar.MaxValue = capacity > 0 ? capacity : 1;
        _bar.Value = weight;
        ShowEncumbrance(application.GetEncumbrance(hero));
    }

    internal static string Weight(float weight) => $"{weight:0.#}";

    internal static string Describe(Encumbrance encumbrance) => encumbrance switch
    {
        Encumbrance.Slowed => "Slowed by weight",
        Encumbrance.Immobile => "Too heavy to move",
        _ => string.Empty
    };

    private void ShowEncumbrance(Encumbrance encumbrance)
    {
        if (_shownEncumbrance == encumbrance)
        {
            return;
        }

        _shownEncumbrance = encumbrance;
        _status.Visible = encumbrance != Encumbrance.Normal;
        _status.Text = Describe(encumbrance);
        _status.ThemeTypeVariation = encumbrance == Encumbrance.Immobile ? "DangerLabel" : "WarningLabel";
        _bar.ThemeTypeVariation = encumbrance switch
        {
            Encumbrance.Slowed => "AttackBar",
            Encumbrance.Immobile => "HealthBar",
            _ => string.Empty
        };
    }
}
