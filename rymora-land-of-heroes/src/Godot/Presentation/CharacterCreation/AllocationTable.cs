using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// A grid with one row per stat showing its base points, the race modifier, the points the player distributed with the
/// minus and plus buttons, and the total. Rows fill the grid in groups, so a long list can run in several columns.
/// </summary>
internal sealed class AllocationTable<TStat>
    where TStat : struct, Enum
{
    private const int GroupSpacing = 24;
    private const int NameWidth = 130;
    private const int NumberWidth = 44;
    private const int StepWidth = 36;
    private const int CellSpacing = 6;

    private readonly Dictionary<TStat, Row> _rows = new();
    private readonly Action _changed;
    private readonly Func<TStat, string> _label;
    private readonly bool _showRace;
    private PointAllocation<TStat>? _allocation;

    private sealed record Row(Label Base, Label Race, Label Points, Label Total, Button Minus, Button Plus);

    /// <param name="groupsPerRow">How many stats sit side by side.</param>
    /// <param name="showRace">Whether each row has a race modifier column.</param>
    /// <param name="changed">Called after a point moves, so the screen can refresh.</param>
    public AllocationTable(GridContainer grid, Func<TStat, string> label, int groupsPerRow, bool showRace, Action changed)
    {
        _label = label;
        _showRace = showRace;
        _changed = changed;
        var cellsPerGroup = showRace ? 7 : 6;
        grid.Columns = groupsPerRow * cellsPerGroup + (groupsPerRow - 1);
        grid.AddThemeConstantOverride("h_separation", CellSpacing);
        grid.AddThemeConstantOverride("v_separation", CellSpacing);

        for (var group = 0; group < groupsPerRow; group++)
        {
            AddHeader(grid);
            AddGroupSpacer(grid, group, groupsPerRow);
        }

        var stats = Enum.GetValues<TStat>();
        for (var first = 0; first < stats.Length; first += groupsPerRow)
        {
            for (var group = 0; group < groupsPerRow; group++)
            {
                if (first + group < stats.Length)
                {
                    AddRow(grid, stats[first + group]);
                }
                else
                {
                    for (var cell = 0; cell < cellsPerGroup; cell++)
                    {
                        grid.AddChild(new Control());
                    }
                }

                AddGroupSpacer(grid, group, groupsPerRow);
            }
        }
    }

    /// <param name="allocation">The points the player distributes; the buttons change it.</param>
    /// <param name="basePoints">The points every stat starts with.</param>
    /// <param name="raceModifier">The race points of a stat, or null for stats without race modifiers.</param>
    /// <param name="totals">The points each stat comes to once everything is added.</param>
    public void Refresh(PointAllocation<TStat> allocation, float basePoints, Func<TStat, float>? raceModifier, StatBlock<TStat> totals)
    {
        _allocation = allocation;
        foreach (var (stat, row) in _rows)
        {
            row.Base.Text = FormatPoints(basePoints);
            row.Race.Text = raceModifier is null ? string.Empty : FormatModifier(raceModifier(stat));
            row.Points.Text = allocation[stat].ToString(CultureInfo.InvariantCulture);
            row.Total.Text = FormatPoints(totals[stat].Points);
            row.Minus.Disabled = !allocation.CanRemove(stat);
            row.Plus.Disabled = !allocation.CanAdd(stat);
        }
    }

    private static void AddGroupSpacer(GridContainer grid, int group, int groupsPerRow)
    {
        if (group < groupsPerRow - 1)
        {
            grid.AddChild(new Control { CustomMinimumSize = new Vector2(GroupSpacing, 0) });
        }
    }

    private void AddHeader(GridContainer grid)
    {
        grid.AddChild(Cell(string.Empty, NameWidth, "SecondaryLabel"));
        grid.AddChild(Cell("Base", NumberWidth, "SecondaryLabel"));
        if (_showRace)
        {
            grid.AddChild(Cell("Race", NumberWidth, "SecondaryLabel"));
        }

        grid.AddChild(new Control { CustomMinimumSize = new Vector2(StepWidth, 0) });
        grid.AddChild(Cell("Points", NumberWidth, "SecondaryLabel"));
        grid.AddChild(new Control { CustomMinimumSize = new Vector2(StepWidth, 0) });
        grid.AddChild(Cell("Total", NumberWidth, "SecondaryLabel"));
    }

    private void AddRow(GridContainer grid, TStat stat)
    {
        grid.AddChild(new Label { Text = _label(stat), CustomMinimumSize = new Vector2(NameWidth, 0) });
        var basePoints = Cell(string.Empty, NumberWidth, "SecondaryLabel");
        grid.AddChild(basePoints);
        var race = Cell(string.Empty, NumberWidth, "SecondaryLabel");
        if (_showRace)
        {
            grid.AddChild(race);
        }

        var minus = Step("-", () => _allocation?.TryRemove(stat));
        grid.AddChild(minus);
        var points = Cell(string.Empty, NumberWidth, null);
        grid.AddChild(points);
        var plus = Step("+", () => _allocation?.TryAdd(stat));
        grid.AddChild(plus);
        var total = Cell(string.Empty, NumberWidth, "StatusLabel");
        grid.AddChild(total);
        _rows.Add(stat, new Row(basePoints, race, points, total, minus, plus));
    }

    private Button Step(string text, Func<bool?> move)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(StepWidth, 0) };
        button.Pressed += () =>
        {
            move();
            _changed();
        };
        return button;
    }

    private static Label Cell(string text, int width, string? variation) => new()
    {
        Text = text,
        CustomMinimumSize = new Vector2(width, 0),
        HorizontalAlignment = HorizontalAlignment.Center,
        ThemeTypeVariation = variation ?? string.Empty
    };

    private static string FormatPoints(float points) => points.ToString("0.#", CultureInfo.InvariantCulture);

    private static string FormatModifier(float modifier) =>
        modifier == 0 ? string.Empty : modifier.ToString("+0.#;-0.#", CultureInfo.InvariantCulture);
}
