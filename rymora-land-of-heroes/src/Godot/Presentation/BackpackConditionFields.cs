using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Automation;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>The conditions a stack must meet, all of them, to be thrown away by an Empty backpack step.</summary>
internal sealed partial class BackpackConditionFields : GridContainer
{
    private readonly Dictionary<BackpackConditionKind, (CheckBox Enabled, SpinBox Value)> _rows = new();

    internal event Action? Changed;

    public BackpackConditionFields()
    {
        Columns = 2;
        AddThemeConstantOverride("h_separation", 24);
        AddThemeConstantOverride("v_separation", 8);
        foreach (var kind in Enum.GetValues<BackpackConditionKind>())
        {
            AddChild(BuildRow(kind));
        }
    }

    internal bool HasAny => _rows.Values.Any(row => row.Enabled.ButtonPressed);

    internal IReadOnlyList<BackpackCondition> Conditions() => _rows
        .Where(row => row.Value.Enabled.ButtonPressed)
        .Select(row => new BackpackCondition(row.Key, (float)row.Value.Value.Value))
        .ToArray();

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
        enabled.Toggled += _ => Changed?.Invoke();
        row.AddChild(enabled);
        row.AddChild(value);
        _rows.Add(kind, (enabled, value));
        return row;
    }
}
