using Godot;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.GodotAdapter.Presentation;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation.PartyBoard;

/// <summary>The animal a hero keeps, shown on their card. Drag it onto another hero to hand it over.</summary>
internal sealed partial class AnimalTag : PanelContainer
{
    private readonly Creature _owner;

    public AnimalTag(Creature owner, TamedAnimal animal)
    {
        _owner = owner;
        ThemeTypeVariation = "ActivityRow";
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.Drag;
        AddChild(new Label
        {
            Text = $"{animal.Creature.Name} · Level {animal.Level} · {EnumLabels.Words(animal.Terrain)}",
            ThemeTypeVariation = "SecondaryLabel"
        });
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        SetDragPreview(new Label { Text = $"{_owner.Companion?.Creature.Name}" });
        return PartyColumn.AnimalDragPayload(_owner);
    }
}
