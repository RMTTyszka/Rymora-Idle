using System;
using System.Collections.Generic;
using Godot;
using RymoraLandOfHeroes.Core.Automation;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>Asks the conditions of an Empty backpack step for the plan being drafted.</summary>
internal sealed partial class EmptyBackpackDialog : ConfirmationDialog
{
    /// <summary>The player asked for a step that throws away the stacks matching all of these conditions.</summary>
    internal event Action<IReadOnlyList<BackpackCondition>>? StepRequested;

    public EmptyBackpackDialog()
    {
        Title = BackpackLabels.StepTitle;
        OkButtonText = "Add";
        Exclusive = true;
        Unresizable = true;
        var fields = new BackpackConditionFields();
        AddChild(fields);
        GetOkButton().Disabled = true;
        fields.Changed += () => GetOkButton().Disabled = !fields.HasAny;
        Confirmed += () => StepRequested?.Invoke(fields.Conditions());
    }
}
