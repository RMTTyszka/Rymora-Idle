using System;
using Godot;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation.PartyBoard;

/// <summary>A hero inside a party column. Any hero can be picked up; the drop target decides whether the move is allowed.</summary>
internal sealed partial class HeroCard : PanelContainer
{
    private const float PreviewWidth = 200;

    private readonly Creature _hero;
    private readonly PartyColumn _column;
    private readonly Label _life = new() { ThemeTypeVariation = "SecondaryLabel" };
    private readonly ProgressBar _lifeBar = new()
    {
        ThemeTypeVariation = "HealthBar",
        ShowPercentage = false,
        Step = 0,
        CustomMinimumSize = new Vector2(0, 8)
    };

    public HeroCard(Creature hero, PartyColumn column, bool isLeader, Button? makeLeader)
    {
        _hero = hero;
        _column = column;
        ThemeTypeVariation = "ActivityRow";
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.Drag;

        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 6);
        rows.AddChild(BuildHeading(isLeader, makeLeader));
        rows.AddChild(new Label { Text = $"Level {hero.Level}", ThemeTypeVariation = "SecondaryLabel" });
        rows.AddChild(_lifeBar);
        rows.AddChild(_life);
        if (hero.Companion is { } animal)
        {
            rows.AddChild(TamedTag.ForAnimal(hero, animal));
        }

        if (hero.Mount is { } mount)
        {
            rows.AddChild(TamedTag.ForMount(hero, mount));
        }
        AddChild(rows);
        SyncLife();
    }

    public string HeroId => _hero.Id;

    public void SyncLife()
    {
        _lifeBar.MaxValue = _hero.MaxLife;
        _lifeBar.Value = _hero.Life;
        _life.Text = _hero.IsAlive ? $"Life {_hero.Life:0.#} / {_hero.MaxLife:0.#}" : "Fallen";
        _life.ThemeTypeVariation = _hero.IsAlive ? "SecondaryLabel" : "DangerLabel";
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        SetDragPreview(BuildPreview());
        return PartyColumn.DragPayload(_hero);
    }

    /// <summary>A hero dropped here moves to this party; an animal or a mount dropped here goes to this hero when they have none.</summary>
    public override bool _CanDropData(Vector2 atPosition, Variant data) => PartyColumn.TamedKindOf(data) switch
    {
        TamedKind.Animal => _hero.Companion is null,
        TamedKind.Mount => _hero.Mount is null,
        _ => _column.CanDrop(atPosition, data)
    };

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (PartyColumn.TamedKindOf(data) is not null)
        {
            _column.DropTamed(data, _hero.Id);
        }
        else
        {
            _column.Drop(atPosition, data);
        }
    }

    private HBoxContainer BuildHeading(bool isLeader, Button? makeLeader)
    {
        var heading = new HBoxContainer();
        heading.AddThemeConstantOverride("separation", 8);
        heading.AddChild(new Label { Text = _hero.Name, ThemeTypeVariation = "SectionTitle", SizeFlagsHorizontal = SizeFlags.ExpandFill });
        if (isLeader)
        {
            heading.AddChild(new Label { Text = "Leader", ThemeTypeVariation = "StatusLabel" });
        }
        else if (makeLeader is not null)
        {
            heading.AddChild(makeLeader);
        }

        return heading;
    }

    private Control BuildPreview()
    {
        var card = new PanelContainer
        {
            Theme = FindTheme(),
            CustomMinimumSize = new Vector2(PreviewWidth, 0),
            Modulate = new Color(1, 1, 1, 0.92f),
            Position = new Vector2(-PreviewWidth / 2, -22)
        };
        card.AddChild(new Label { Text = _hero.Name, ThemeTypeVariation = "SectionTitle" });
        var anchor = new Control();
        anchor.AddChild(card);
        return anchor;
    }

    private Theme? FindTheme()
    {
        for (var node = (Node)this; node is not null; node = node.GetParent())
        {
            if (node is Control { Theme: { } theme })
            {
                return theme;
            }
        }

        return null;
    }
}
