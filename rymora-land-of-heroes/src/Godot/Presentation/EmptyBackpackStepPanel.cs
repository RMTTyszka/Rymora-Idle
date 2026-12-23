using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Automation;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// Lets the player add an Empty backpack step to the macro being recorded: the conditions a stack must meet to be thrown
/// away when the macro runs. Emptying a backpack only exists as a macro step, so nothing is thrown away here.
/// </summary>
internal sealed partial class EmptyBackpackStepPanel : PanelContainer
{
    private readonly Dictionary<BackpackConditionKind, (CheckBox Enabled, SpinBox Value)> _rows = new();
    private readonly Button _add = new() { Text = "Add step", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };

    /// <summary>The player asked for a step that throws away the stacks matching all of these conditions.</summary>
    internal event Action<IReadOnlyList<BackpackCondition>>? StepRequested;

    public EmptyBackpackStepPanel()
    {
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 10);
        content.AddChild(new Label { Text = "Empty backpack step: throw away stacks that match all of these", ThemeTypeVariation = "SectionTitle" });
        var conditions = new GridContainer { Columns = 2 };
        conditions.AddThemeConstantOverride("h_separation", 24);
        conditions.AddThemeConstantOverride("v_separation", 8);
        foreach (var kind in Enum.GetValues<BackpackConditionKind>())
        {
            conditions.AddChild(BuildRow(kind));
        }

        content.AddChild(conditions);

        _add.Disabled = true;
        _add.Pressed += () => StepRequested?.Invoke(Conditions());
        content.AddChild(_add);
        AddChild(content);
    }

    private HBoxContainer BuildRow(BackpackConditionKind kind)
    {
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 12);
        var enabled = new CheckBox { Text = BackpackLabels.Condition(kind), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var value = new SpinBox
        {
            MinValue = 0,
            MaxValue = 1_000_000,
            Step = kind is BackpackConditionKind.WeightAbove or BackpackConditionKind.WeightBelow ? 0.5 : 1,
            CustomMinimumSize = new Vector2(140, 0)
        };
        enabled.Toggled += _ => _add.Disabled = Conditions().Count == 0;
        row.AddChild(enabled);
        row.AddChild(value);
        _rows.Add(kind, (enabled, value));
        return row;
    }

    private IReadOnlyList<BackpackCondition> Conditions() => _rows
        .Where(row => row.Value.Enabled.ButtonPressed)
        .Select(row => new BackpackCondition(row.Key, (float)row.Value.Value.Value))
        .ToArray();
}
