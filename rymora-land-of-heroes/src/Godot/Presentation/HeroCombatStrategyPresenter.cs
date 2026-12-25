using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// Edits one hero's combat strategy. The power, condition and value pickers only offer what that hero knows.
/// </summary>
public partial class HeroCombatStrategyPresenter : PanelContainer
{
    internal event Action? Closed;

    private GameApplication _application = null!;
    private Creature[] _heroes = [];
    private PowerDefinition[] _knownPowers = [];
    private CombatRuleCondition[] _knownConditions = [];
    private CombatRuleValue[] _knownValues = [];
    private (string Id, string Name)[] _items = [];
    private Creature? _selectedHero;
    private int _editingIndex = -1;
    private Button _heroButton = null!;
    private readonly PickerModal _heroPicker = new();
    private ItemList _rules = null!;
    private Label _empty = null!;
    private Button _new = null!;
    private Button _up = null!;
    private Button _down = null!;
    private Button _delete = null!;
    private PanelContainer _editor = null!;
    private PanelContainer _lockedPanel = null!;
    private Label _locked = null!;
    private Label _title = null!;
    private OptionButton _power = null!;
    private VBoxContainer _itemField = null!;
    private OptionButton _item = null!;
    private OptionButton _target = null!;
    private OptionButton _condition = null!;
    private VBoxContainer _valueField = null!;
    private OptionButton _value = null!;
    private Button _apply = null!;

    private bool CanBuildRules => _knownPowers.Length > 0 && _knownConditions.Length > 0;

    internal void Bind(GameApplication application)
    {
        _application = application;
        _heroButton = GetNode<Button>("%StrategyHero");
        _rules = GetNode<ItemList>("%StrategyRules");
        _empty = GetNode<Label>("%StrategyEmpty");
        _new = GetNode<Button>("%StrategyNew");
        _up = GetNode<Button>("%StrategyUp");
        _down = GetNode<Button>("%StrategyDown");
        _delete = GetNode<Button>("%StrategyDelete");
        _editor = GetNode<PanelContainer>("%StrategyEditor");
        _lockedPanel = GetNode<PanelContainer>("%StrategyLockedPanel");
        _locked = GetNode<Label>("%StrategyLocked");
        _title = GetNode<Label>("%StrategyEditorTitle");
        _power = GetNode<OptionButton>("%StrategyPower");
        _itemField = GetNode<VBoxContainer>("%StrategyItemField");
        _item = GetNode<OptionButton>("%StrategyItem");
        _target = GetNode<OptionButton>("%StrategyTarget");
        _condition = GetNode<OptionButton>("%StrategyCondition");
        _valueField = GetNode<VBoxContainer>("%StrategyValueField");
        _value = GetNode<OptionButton>("%StrategyValue");
        _apply = GetNode<Button>("%StrategyApply");

        _heroButton.Pressed += OpenHeroPicker;
        AddChild(_heroPicker);
        _rules.ItemSelected += index => ShowRule((int)index);
        _power.ItemSelected += _ =>
        {
            PopulateItems();
            PopulateTargets();
            PopulateConditions();
        };
        _target.ItemSelected += _ => PopulateConditions();
        _condition.ItemSelected += _ => PopulateValues();
        _new.Pressed += () =>
        {
            _rules.DeselectAll();
            ShowRule(-1);
            _power.GrabFocus();
        };
        _up.Pressed += () => MoveRule(-1);
        _down.Pressed += () => MoveRule(1);
        _delete.Pressed += DeleteRule;
        _apply.Pressed += ApplyRule;
        GetNode<Button>("%StrategyBack").Pressed += () =>
        {
            Hide();
            Closed?.Invoke();
        };
    }

    internal void Open(Creature hero)
    {
        _heroes = _application.Parties.All
            .SelectMany(party => party.Members)
            .OrderBy(member => member.Name, DisplayOrder.NameComparer)
            .ToArray();
        _heroButton.Disabled = _heroes.Length == 0;
        SelectHero(Math.Max(Array.IndexOf(_heroes, hero), _heroes.Length > 0 ? 0 : -1));
        Show();
    }

    private void OpenHeroPicker()
    {
        var choices = _heroes.Select(member => new PickerChoice(member.Id, member.Name, $"Level {member.Level}")).ToArray();
        _heroPicker.Open("Choose hero", choices, _selectedHero?.Id, id => SelectHero(Array.FindIndex(_heroes, member => member.Id == id)));
    }

    private void SelectHero(int index)
    {
        _selectedHero = index >= 0 && index < _heroes.Length ? _heroes[index] : null;
        _heroButton.Text = _selectedHero?.Name ?? "No hero";
        LoadKnowledge();
        RefreshRules(_selectedHero?.CombatStrategy.Count > 0 ? 0 : -1);
    }

    private void LoadKnowledge()
    {
        var knowledge = _selectedHero?.Knowledge;
        _knownPowers = knowledge is null
            ? []
            : DisplayOrder.ByName(_application.Powers.All.Where(power => !power.IsPassive && knowledge.KnowsPower(power.Id)), power => power.Name).ToArray();
        _knownConditions = knowledge is null
            ? []
            : DisplayOrder.ByName(knowledge.Conditions.Where(knowledge.CanUse), CombatStrategyLabels.Condition).ToArray();
        _knownValues = knowledge is null
            ? []
            : knowledge.Values.OrderBy(value => value.Kind)
                .ThenBy(value => value.Kind == CombatValueKind.LifePercent ? value.LifePercent : 0)
                .ThenBy(value => CombatStrategyLabels.Value(value, _application.CombatValues), DisplayOrder.NameComparer)
                .ToArray();

        _power.Clear();
        foreach (var power in _knownPowers)
        {
            _power.AddItem(power.Name);
        }

        _items = DisplayOrder.ByName(_application.UsableItems, item => item.Name).Select(item => (item.Id, item.Name)).ToArray();
    }

    private void RefreshRules(int selectedIndex)
    {
        var rules = _selectedHero?.CombatStrategy ?? [];
        _rules.Clear();
        for (var index = 0; index < rules.Count; index++)
        {
            var itemName = rules[index].ItemId is { } itemId ? _application.FindItemName(itemId) : null;
            var description = CombatStrategyLabels.Rule(rules[index], _application.Powers, _application.CombatValues, index, itemName);
            var row = _rules.AddItem(description);
            _rules.SetItemTooltip(row, description);
        }

        _empty.Text = _selectedHero is null ? "No hero available." : "No rules yet.";
        _empty.Visible = rules.Count == 0;
        _rules.Visible = rules.Count > 0;
        _new.Disabled = _selectedHero is null || !CanBuildRules;
        _editor.Visible = _selectedHero is not null && CanBuildRules;
        _lockedPanel.Visible = _selectedHero is not null && !CanBuildRules;
        _locked.Text = DescribeMissingKnowledge();
        if (selectedIndex >= 0 && selectedIndex < rules.Count)
        {
            _rules.Select(selectedIndex);
            _rules.EnsureCurrentIsVisible();
        }
        ShowRule(selectedIndex);
    }

    private string DescribeMissingKnowledge()
    {
        if (_selectedHero is not { } hero)
        {
            return string.Empty;
        }

        return _knownPowers.Length == 0
            ? $"{hero.Name} doesn't know any power to use in rules yet. See Powers on the hero sheet."
            : $"{hero.Name} doesn't know any condition to use in rules yet. See Powers on the hero sheet.";
    }

    private void ShowRule(int index)
    {
        var rules = _selectedHero?.CombatStrategy ?? [];
        _editingIndex = index >= 0 && index < rules.Count ? index : -1;
        var editing = _editingIndex >= 0;
        _title.Text = editing ? $"Edit rule {_editingIndex + 1}" : "New rule";
        _apply.Text = editing ? "Apply changes" : "Add rule";
        _up.Disabled = _editingIndex <= 0;
        _down.Disabled = !editing || _editingIndex >= rules.Count - 1;
        _delete.Disabled = !editing;
        if (!CanBuildRules)
        {
            return;
        }

        var rule = editing ? rules[_editingIndex] : null;
        var powerId = rule is null ? null : _application.Powers.Get(rule.Power, rule.PowerId).Id;
        _power.Select(Math.Max(0, Array.FindIndex(_knownPowers, power => string.Equals(power.Id, powerId, StringComparison.OrdinalIgnoreCase))));
        PopulateItems(rule?.ItemId);
        PopulateTargets(rule?.Target);
        _condition.Select(-1);
        _value.Select(-1);
        PopulateConditions(rule?.Condition, rule?.Value);
    }

    private static void SelectById(OptionButton picker, int? id)
    {
        var index = id is { } value ? picker.GetItemIndex(value) : -1;
        picker.Select(index >= 0 ? index : Math.Min(0, picker.ItemCount - 1));
    }

    private bool UsesItem => _power.Selected >= 0 && _knownPowers[_power.Selected].Behavior == CombatPower.UseItem;

    /// <summary>A Use item rule names the item it uses: any item a creature can use.</summary>
    private void PopulateItems(string? selectedItemId = null)
    {
        selectedItemId ??= _item.Selected >= 0 ? _items[_item.GetSelectedId()].Id : null;
        _item.Clear();
        for (var index = 0; index < _items.Length; index++)
        {
            _item.AddItem(_items[index].Name, index);
        }

        SelectById(_item, Array.FindIndex(_items, item => string.Equals(item.Id, selectedItemId, StringComparison.OrdinalIgnoreCase)));
        _itemField.Visible = UsesItem;
    }

    private void PopulateTargets(CombatRuleTarget? selectedTarget = null)
    {
        var allowed = _power.Selected >= 0 ? _knownPowers[_power.Selected].AllowedTargets : [];
        var targets = DisplayOrder.ByName(allowed, CombatStrategyLabels.Target).ToArray();
        selectedTarget ??= _target.Selected >= 0 ? (CombatRuleTarget)_target.GetSelectedId() : null;
        _target.Clear();
        foreach (var target in targets)
        {
            _target.AddItem(CombatStrategyLabels.Target(target), (int)target);
        }
        var index = selectedTarget is { } previous ? Array.IndexOf(targets, previous) : -1;
        _target.Select(index >= 0 ? index : 0);
    }

    private void PopulateConditions(CombatRuleCondition? selectedCondition = null, CombatRuleValue? selectedValue = null)
    {
        selectedCondition ??= _condition.Selected >= 0 ? (CombatRuleCondition)_condition.GetSelectedId() : null;
        var target = _target.Selected >= 0 ? (CombatRuleTarget)_target.GetSelectedId() : (CombatRuleTarget?)null;
        _condition.Clear();
        foreach (var condition in _knownConditions.Where(condition => target is not { } value || condition.AllowsTarget(value)))
        {
            _condition.AddItem(CombatStrategyLabels.Condition(condition), (int)condition);
        }
        SelectById(_condition, selectedCondition is { } previous ? (int)previous : null);
        PopulateValues(selectedValue);
    }

    private void PopulateValues(CombatRuleValue? selectedValue = null)
    {
        var kind = _condition.Selected >= 0 ? ((CombatRuleCondition)_condition.GetSelectedId()).ValueKind() : null;
        selectedValue ??= _value.Selected >= 0 ? _knownValues[_value.GetSelectedId()] : null;
        _value.Clear();
        for (var index = 0; index < _knownValues.Length; index++)
        {
            if (_knownValues[index].Kind == kind)
            {
                _value.AddItem(CombatStrategyLabels.Value(_knownValues[index], _application.CombatValues), index);
            }
        }
        SelectById(_value, selectedValue is null ? null : Array.IndexOf(_knownValues, selectedValue));
        _valueField.Visible = kind is not null;
        _apply.Disabled = _condition.Selected < 0 || (UsesItem && _item.Selected < 0);
    }

    private void ApplyRule()
    {
        if (_selectedHero is not { } hero || !CanBuildRules || _power.Selected < 0 || _target.Selected < 0 || _condition.Selected < 0)
        {
            return;
        }

        var power = _knownPowers[_power.Selected];
        var condition = (CombatRuleCondition)_condition.GetSelectedId();
        if (condition.ValueKind() is not null && _value.Selected < 0)
        {
            return;
        }

        if (UsesItem && _item.Selected < 0)
        {
            return;
        }

        var value = condition.ValueKind() is null ? null : _knownValues[_value.GetSelectedId()];
        var rule = new CombatStrategyRule(
            power.Behavior,
            (CombatRuleTarget)_target.GetSelectedId(),
            condition,
            value,
            power.Id == power.Behavior.ToString() ? null : power.Id,
            UsesItem ? _items[_item.GetSelectedId()].Id : null);
        var rules = hero.CombatStrategy.ToList();
        var index = _editingIndex;
        if (index < 0)
        {
            index = rules.Count;
            rules.Add(rule);
        }
        else
        {
            rules[index] = rule;
        }
        SaveRules(hero, rules, index);
    }

    private void MoveRule(int offset)
    {
        if (_selectedHero is not { } hero || _editingIndex < 0)
        {
            return;
        }

        var index = _editingIndex + offset;
        var rules = hero.CombatStrategy.ToList();
        if (index < 0 || index >= rules.Count)
        {
            return;
        }

        (rules[_editingIndex], rules[index]) = (rules[index], rules[_editingIndex]);
        SaveRules(hero, rules, index);
    }

    private void DeleteRule()
    {
        if (_selectedHero is not { } hero || _editingIndex < 0)
        {
            return;
        }

        var rules = hero.CombatStrategy.ToList();
        rules.RemoveAt(_editingIndex);
        SaveRules(hero, rules, Math.Min(_editingIndex, rules.Count - 1));
    }

    private void SaveRules(Creature hero, IReadOnlyList<CombatStrategyRule> rules, int selectedIndex)
    {
        _application.SetCombatStrategy(hero, rules);
        RefreshRules(selectedIndex);
    }
}
