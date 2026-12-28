using System;
using System.Collections.Generic;
using Godot;
using RymoraLandOfHeroes.Core.Automation;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>Lets the player add an Empty backpack step to the macro being recorded; nothing is thrown away here.</summary>
internal sealed partial class EmptyBackpackStepPanel : PanelContainer
{
    /// <summary>The player asked for a step that throws away the stacks matching all of these conditions.</summary>
    internal event Action<IReadOnlyList<BackpackCondition>>? StepRequested;

    public EmptyBackpackStepPanel()
    {
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 10);
        content.AddChild(new Label { Text = BackpackLabels.StepTitle, ThemeTypeVariation = "SectionTitle" });
        var fields = new BackpackConditionFields();
        content.AddChild(fields);
        var add = new Button { Text = "Add step", SizeFlagsHorizontal = SizeFlags.ShrinkBegin, Disabled = true };
        fields.Changed += () => add.Disabled = !fields.HasAny;
        add.Pressed += () => StepRequested?.Invoke(fields.Conditions());
        content.AddChild(add);
        AddChild(content);
    }
}
