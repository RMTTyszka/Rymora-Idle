using Godot;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation.PartyBoard;

/// <summary>What a hero tamed: their fighting animal or their mount.</summary>
internal enum TamedKind
{
    Animal,
    Mount
}

/// <summary>A creature a hero tamed, shown on their card. Drag it onto another hero to hand it over.</summary>
internal sealed partial class TamedTag : PanelContainer
{
    private readonly Creature _owner;
    private readonly TamedKind _kind;
    private readonly string _name;

    private TamedTag(Creature owner, TamedKind kind, string name, string text)
    {
        _owner = owner;
        _kind = kind;
        _name = name;
        ThemeTypeVariation = "ActivityRow";
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.Drag;
        AddChild(new Label { Text = text, ThemeTypeVariation = "SecondaryLabel" });
    }

    public static TamedTag ForAnimal(Creature owner, TamedAnimal animal) => new(owner, TamedKind.Animal, animal.Creature.Name,
        $"{animal.Creature.Name} · {EnumLabels.SexOf(animal.Creature)} · Level {animal.Level} · {EnumLabels.Words(animal.Terrain)}");

    public static TamedTag ForMount(Creature owner, Creature mount) => new(owner, TamedKind.Mount, mount.Name, $"Mount · {mount.Name} · {EnumLabels.SexOf(mount)}");

    public override Variant _GetDragData(Vector2 atPosition)
    {
        SetDragPreview(new Label { Text = _name });
        return PartyColumn.TamedDragPayload(_kind, _owner);
    }
}
