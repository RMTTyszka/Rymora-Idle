using System;
using System.Collections.Generic;
using Godot;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>One row of a <see cref="PickerModal"/>. A null <see cref="Id"/> stands for "no choice" (for example "All heroes").</summary>
internal readonly record struct PickerChoice(string? Id, string Title, string? Detail = null, bool Enabled = true);

/// <summary>
/// Reusable modal that lists choices and reports the one the player clicks. It replaces inline selector fields,
/// so screens only show a button with the current choice.
/// </summary>
internal sealed partial class PickerModal : AcceptDialog
{
    private static readonly Vector2I PopupSize = new(380, 340);

    private readonly ItemList _list = new()
    {
        SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        AllowReselect = true,
        TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
    };

    private IReadOnlyList<PickerChoice> _choices = [];
    private Action<string?>? _picked;

    public PickerModal()
    {
        Exclusive = true;
        Unresizable = true;
        GetOkButton().Hide();
        AddCancelButton("Cancel");
        AddChild(_list);
        _list.ItemSelected += OnItemSelected;
    }

    /// <summary>Shows <paramref name="choices"/> with <paramref name="selectedId"/> highlighted; <paramref name="picked"/> receives the clicked id.</summary>
    internal void Open(string title, IReadOnlyList<PickerChoice> choices, string? selectedId, Action<string?> picked)
    {
        Title = title;
        _choices = choices;
        _picked = picked;
        _list.Clear();
        for (var i = 0; i < choices.Count; i++)
        {
            var choice = choices[i];
            _list.AddItem(choice.Detail is null ? choice.Title : $"{choice.Title}  ·  {choice.Detail}");
            _list.SetItemDisabled(i, !choice.Enabled);
            if (choice.Id == selectedId)
            {
                _list.Select(i);
            }
        }

        PopupCentered(PopupSize);
    }

    /// <summary>Like <see cref="Open"/>, but a lone choice that can be picked is picked at once: there is nothing to decide.
    /// A choice that is not <see cref="PickerChoice.Enabled"/> shows greyed out and can't be clicked.</summary>
    internal void OpenUnlessSingle(string title, IReadOnlyList<PickerChoice> choices, Action<string?> picked)
    {
        if (choices is [{ Enabled: true }])
        {
            picked(choices[0].Id);
        }
        else if (choices.Count > 0)
        {
            Open(title, choices, selectedId: null, picked);
        }
    }

    private void OnItemSelected(long index)
    {
        var picked = _picked;
        var id = _choices[(int)index].Id;
        Hide();
        picked?.Invoke(id);
    }
}
