using System;
using Godot;
using RymoraLandOfHeroes.Core.Hero;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation.PartyBoard;

/// <summary>One party on the board. It accepts any dropped hero and reports it; the board decides whether the move happens.</summary>
internal sealed partial class PartyColumn : PanelContainer
{
    private static readonly Color HighlightBorder = new(0.784f, 0.666f, 0.434f);
    private static readonly Color HighlightFill = new(0.129f, 0.155f, 0.151f);

    private readonly VBoxContainer _heroes = new();
    private bool _highlighted;

    public PartyColumn(GameParty party, string location)
    {
        PartyId = party.Id;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        CustomMinimumSize = new Vector2(0, 240);

        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 12);
        content.AddChild(BuildHeader(party, location));
        content.AddChild(new HSeparator());
        _heroes.AddThemeConstantOverride("separation", 10);
        content.AddChild(_heroes);
        AddChild(content);

        if (!party.HasHero)
        {
            _heroes.AddChild(BuildEmptySlot());
        }
    }

    public string PartyId { get; }

    internal event Action<string>? HeroDropped;

    /// <summary>A tamed creature was dropped on a hero: what it is, the id of the hero who owns it, then the id of the one who gets it.</summary>
    internal event Action<TamedKind, string, string>? TamedDropped;

    private const char TamedSeparator = ':';

    public static Variant DragPayload(Creature hero) => hero.Id;

    public static Variant TamedDragPayload(TamedKind kind, Creature owner) => $"{kind}{TamedSeparator}{owner.Id}";

    /// <summary>What tamed creature <paramref name="data"/> carries, or null when it carries a hero.</summary>
    public static TamedKind? TamedKindOf(Variant data) =>
        data.VariantType == Variant.Type.String && data.AsString().Split(TamedSeparator, 2) is [var kind, _]
        && Enum.TryParse<TamedKind>(kind, out var parsed) ? parsed : null;

    public void DropTamed(Variant data, string receiverId)
    {
        SetHighlighted(false);
        if (TamedKindOf(data) is { } kind)
        {
            TamedDropped?.Invoke(kind, data.AsString().Split(TamedSeparator, 2)[1], receiverId);
        }
    }

    public HeroCard AddHero(Creature hero, bool isLeader, Button? makeLeader)
    {
        if (makeLeader is not null)
        {
            ForwardDrops(makeLeader);
        }

        var card = new HeroCard(hero, this, isLeader, makeLeader);
        _heroes.AddChild(card);
        return card;
    }

    public bool CanDrop(Vector2 atPosition, Variant data)
    {
        var accepts = data.VariantType == Variant.Type.String && TamedKindOf(data) is null;
        SetHighlighted(accepts);
        return accepts;
    }

    public void Drop(Vector2 atPosition, Variant data)
    {
        SetHighlighted(false);
        HeroDropped?.Invoke(data.AsString());
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) => CanDrop(atPosition, data);

    public override void _DropData(Vector2 atPosition, Variant data) => Drop(atPosition, data);

    public override void _Notification(int what)
    {
        if (what is (int)NotificationMouseExit or (int)NotificationDragEnd)
        {
            SetHighlighted(false);
        }
    }

    /// <summary>Buttons swallow mouse input, so a hero dropped on one would never reach the column without this.</summary>
    private void ForwardDrops(Control control) => control.SetDragForwarding(
        default,
        Callable.From<Vector2, Variant, bool>(CanDrop),
        Callable.From<Vector2, Variant>(Drop));

    private void SetHighlighted(bool highlighted)
    {
        if (_highlighted == highlighted)
        {
            return;
        }

        _highlighted = highlighted;
        if (!highlighted)
        {
            RemoveThemeStyleboxOverride("panel");
            return;
        }

        var style = (StyleBoxFlat)GetThemeStylebox("panel").Duplicate();
        style.BgColor = HighlightFill;
        style.BorderColor = HighlightBorder;
        style.SetBorderWidthAll(2);
        AddThemeStyleboxOverride("panel", style);
    }

    private static VBoxContainer BuildHeader(GameParty party, string location)
    {
        var header = new VBoxContainer();
        header.AddThemeConstantOverride("separation", 2);
        header.AddChild(new Label { Text = PartyBoardLabels.Title(party), ThemeTypeVariation = "SectionTitle" });
        header.AddChild(new Label { Text = location, ThemeTypeVariation = "SecondaryLabel", Visible = party.HasHero });
        var activity = PartyBoardLabels.Activity(party);
        header.AddChild(new Label
        {
            Text = activity,
            ThemeTypeVariation = "WarningLabel",
            Visible = activity.Length > 0
        });
        return header;
    }

    private static PanelContainer BuildEmptySlot()
    {
        var slot = new PanelContainer { ThemeTypeVariation = "ActivityRow", CustomMinimumSize = new Vector2(0, 96) };
        slot.AddChild(new Label
        {
            Text = "No heroes",
            ThemeTypeVariation = "SecondaryLabel",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        });
        return slot;
    }
}
