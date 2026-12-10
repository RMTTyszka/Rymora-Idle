using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>An option button that offers a list of choices after a disabled placeholder, which stands for no choice made.</summary>
internal sealed class ChoiceButton<T>
    where T : class
{
    private const int PlaceholderIndex = 0;

    private readonly OptionButton _button;
    private readonly IReadOnlyList<T> _choices;

    public ChoiceButton(OptionButton button, string placeholder, IEnumerable<T> choices, Func<T, string> label, Action<T> chosen)
    {
        _button = button;
        _choices = choices.ToArray();
        _button.Clear();
        _button.AddItem(placeholder);
        _button.SetItemDisabled(PlaceholderIndex, true);
        foreach (var choice in _choices)
        {
            _button.AddItem(label(choice));
        }

        _button.ItemSelected += index => chosen(_choices[(int)index - 1]);
    }

    public void Select(T? choice)
    {
        var index = choice is null ? -1 : _choices.ToList().IndexOf(choice);
        _button.Selected = PlaceholderIndex + 1 + index;
    }
}
