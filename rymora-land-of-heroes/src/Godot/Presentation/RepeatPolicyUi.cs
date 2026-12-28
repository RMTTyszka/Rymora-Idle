using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

internal static class RepeatPolicyUi
{
    public static void Configure(OptionButton? mode)
    {
        if (mode is null || mode.ItemCount > 0)
        {
            return;
        }

        Offer(mode, Enum.GetValues<RepeatMode>());
        mode.Select(mode.GetItemIndex((int)RepeatMode.Once));
    }

    /// <summary>Lists only <paramref name="modes"/>, the ways an action can repeat.</summary>
    public static void Offer(OptionButton mode, IEnumerable<RepeatMode> modes)
    {
        mode.Clear();
        foreach (var repeatMode in modes.OrderBy(Label, DisplayOrder.NameComparer))
        {
            mode.AddItem(Label(repeatMode), (int)repeatMode);
        }
    }

    public static bool TryRead(OptionButton? mode, LineEdit? value, out RepeatPolicy repeat)
    {
        repeat = RepeatPolicy.Once;
        var selectedMode = GetSelectedMode(mode);
        switch (selectedMode)
        {
            case RepeatMode.Once:
                repeat = RepeatPolicy.Once;
                return true;
            case RepeatMode.Forever:
                repeat = RepeatPolicy.Forever;
                return true;
            case RepeatMode.Count:
                return TryReadCount(value?.Text, out repeat);
            case RepeatMode.Duration:
                return TryReadDuration(value?.Text, out repeat);
            default:
                GD.Print($"Unknown repeat mode: {selectedMode}.");
                return false;
        }
    }

    private static string Label(RepeatMode mode) => mode switch
    {
        RepeatMode.Once => "Once",
        RepeatMode.Forever => "Forever",
        RepeatMode.Count => "By count",
        RepeatMode.Duration => "By time",
        _ => mode.ToString()
    };

    public static string Describe(RepeatPolicy repeat) => repeat.Mode switch
    {
        RepeatMode.Once => "once",
        RepeatMode.Forever => "forever",
        RepeatMode.Count => $"{repeat.RepeatCount} times",
        RepeatMode.Duration => $"{repeat.Seconds:0.##} s",
        _ => repeat.Mode.ToString()
    };

    public static void Write(OptionButton? mode, LineEdit? value, RepeatPolicy repeat)
    {
        if (mode is not null)
        {
            for (var i = 0; i < mode.ItemCount; i++)
            {
                if (mode.GetItemId(i) == (int)repeat.Mode)
                {
                    mode.Select(i);
                    break;
                }
            }
        }

        if (value is null)
        {
            return;
        }

        value.Text = repeat.Mode switch
        {
            RepeatMode.Count => repeat.RepeatCount?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            RepeatMode.Duration => repeat.Seconds?.ToString("0.##", CultureInfo.InvariantCulture) ?? string.Empty,
            _ => string.Empty
        };
    }

    public static string Format(RepeatPolicy repeat)
    {
        return repeat.Mode switch
        {
            RepeatMode.Count => repeat.RepeatCount?.ToString(CultureInfo.InvariantCulture) ?? "count",
            RepeatMode.Duration => $"{repeat.Seconds?.ToString("0.##", CultureInfo.InvariantCulture)}s",
            _ => repeat.Mode.ToString()
        };
    }

    private static RepeatMode GetSelectedMode(OptionButton? mode)
    {
        if (mode is null || mode.Selected < 0)
        {
            return RepeatMode.Once;
        }

        return (RepeatMode)mode.GetItemId(mode.Selected);
    }

    private static bool TryReadCount(string? text, out RepeatPolicy repeat)
    {
        repeat = RepeatPolicy.Once;
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) || count <= 0)
        {
            GD.Print("Count repeat requires a positive whole number.");
            return false;
        }

        repeat = RepeatPolicy.Count(count);
        return true;
    }

    private static bool TryReadDuration(string? text, out RepeatPolicy repeat)
    {
        repeat = RepeatPolicy.Once;
        if ((!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
             && !float.TryParse(text, NumberStyles.Float, CultureInfo.GetCultureInfo("pt-BR"), out seconds))
            || !float.IsFinite(seconds)
            || seconds <= 0)
        {
            GD.Print("Duration repeat requires positive seconds.");
            return false;
        }

        repeat = RepeatPolicy.Duration(seconds);
        return true;
    }
}
