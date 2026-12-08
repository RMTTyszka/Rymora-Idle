using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// Lets the player choose what to throw away from every backpack of the group: the stacks that satisfy all the marked
/// conditions, except locked ones. Shows what would go before anything is thrown away.
/// </summary>
public partial class HeroEmptyBackpackPresenter : PanelContainer
{
    internal event Action? Closed;

    private readonly Dictionary<BackpackConditionKind, ConditionRow> _rows = new();
    private GameApplication _application = null!;
    private Func<TilePosition, string> _locationName = null!;
    private Label _title = null!;
    private Label _preview = null!;
    private Button _confirm = null!;

    internal void Bind(GameApplication application, Func<TilePosition, string> locationName)
    {
        _application = application;
        _locationName = locationName;
        _title = GetNode<Label>("Content/Header/EmptyTitle");
        _preview = GetNode<Label>("%EmptyPreview");
        _confirm = GetNode<Button>("%EmptyConfirm");
        BuildConditions(GetNode<VBoxContainer>("%EmptyConditions"));
        GetNode<Button>("%EmptyBack").Pressed += Close;
        _confirm.Pressed += EmptyBackpack;
    }

    internal void Open()
    {
        if (_application.Parties.Selected is null)
        {
            return;
        }

        _title.Text = $"Empty backpack · {_locationName(_application.Parties.Selected.Position)}";
        foreach (var row in _rows.Values)
        {
            row.Enabled.ButtonPressed = false;
        }

        Show();
        Sync();
    }

    internal void Sync()
    {
        if (!Visible || _application.Parties.Selected is not { } party)
        {
            return;
        }

        var conditions = Conditions();
        var plan = conditions.Count == 0 ? [] : PlanFor(party, conditions, _application.PlayTimeSeconds);
        _preview.Text = conditions.Count == 0
            ? "Mark at least one condition."
            : plan.Count == 0 ? "Nothing matches." : string.Join("\n", plan);
        _confirm.Disabled = plan.Count == 0 || party.IsInCombat || party.IsTraveling;
    }

    private static IReadOnlyList<string> PlanFor(GameParty party, IReadOnlyList<BackpackCondition> conditions, double playTimeSeconds) =>
        party.Members
            .SelectMany(hero => BackpackEmptying.Plan(hero.Inventory, conditions, playTimeSeconds)
                .Select(discard => $"{hero.Name}  ·  {HeroDashboardPresenter.ItemName(discard.Item)}  ×{discard.Quantity:N0}"))
            .ToArray();

    private IReadOnlyList<BackpackCondition> Conditions() => _rows
        .Where(row => row.Value.Enabled.ButtonPressed)
        .Select(row => new BackpackCondition(row.Key, (float)row.Value.Value.Value))
        .ToArray();

    private void EmptyBackpack()
    {
        if (_application.Parties.Selected is { } party && _application.EmptyBackpack(party.Id, Conditions()))
        {
            Sync();
        }
    }

    private void Close()
    {
        Hide();
        Closed?.Invoke();
    }

    private void BuildConditions(VBoxContainer list)
    {
        foreach (var kind in Enum.GetValues<BackpackConditionKind>())
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);
            var enabled = new CheckBox { Text = BackpackLabels.Condition(kind), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            var value = new SpinBox
            {
                MinValue = 0,
                MaxValue = 1_000_000,
                Step = kind is BackpackConditionKind.WeightAbove or BackpackConditionKind.WeightBelow ? 0.5 : 1,
                CustomMinimumSize = new Vector2(140, 0)
            };
            enabled.Toggled += _ => Sync();
            value.ValueChanged += _ => Sync();
            row.AddChild(enabled);
            row.AddChild(value);
            list.AddChild(row);
            _rows.Add(kind, new ConditionRow(enabled, value));
        }
    }

    private sealed record ConditionRow(CheckBox Enabled, SpinBox Value);
}
