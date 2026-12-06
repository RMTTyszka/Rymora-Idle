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

    private static readonly CombatRuleTarget[] HealTargets =
        [CombatRuleTarget.Self, CombatRuleTarget.Allies];
    private static readonly CombatRuleTarget[] PunchTargets =
        [CombatRuleTarget.Enemies];

    private GameApplication _application = null!;
    private Creature[] _heroes = [];
    private PowerDefinition[] _knownPowers = [];
    private CombatRuleCondition[] _knownConditions = [];
    private int[] _knownLifePercents = [];
    private Creature? _selectedHero;
    private int _editingIndex = -1;
    private OptionButton _heroPicker = null!;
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
    private OptionButton _target = null!;
    private OptionButton _condition = null!;
    private VBoxContainer _valueField = null!;
    private OptionButton _value = null!;
    private Button _apply = null!;

    private bool CanBuildRules => _knownPowers.Length > 0 && _knownConditions.Length > 0;

    internal void Bind(GameApplication application)
    {
        _application = application;
        _heroPicker = GetNode<OptionButton>("%StrategyHero");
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
        _target = GetNode<OptionButton>("%StrategyTarget");
        _condition = GetNode<OptionButton>("%StrategyCondition");
        _valueField = GetNode<VBoxContainer>("%StrategyValueField");
        _value = GetNode<OptionButton>("%StrategyValue");
        _apply = GetNode<Button>("%StrategyApply");

        _heroPicker.ItemSelected += index => SelectHero((int)index);
        _rules.ItemSelected += index => ShowRule((int)index);
        _power.ItemSelected += _ => PopulateTargets();
        _condition.ItemSelected += _ => SyncValueField();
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
        var roster = _application.Parties.All
            .SelectMany(party => party.Members.Select(member => (Hero: member, PartyName: party.Name)))
            .OrderBy(entry => entry.Hero.Name, DisplayOrder.NameComparer)
            .ThenBy(entry => entry.PartyName, DisplayOrder.NameComparer)
            .ToArray();
        _heroes = roster.Select(entry => entry.Hero).ToArray();
        _heroPicker.Clear();
        foreach (var (member, partyName) in roster)
        {
            _heroPicker.AddItem($"{member.Name} · Grupo {partyName}");
        }

        _heroPicker.Disabled = _heroes.Length == 0;
        var selectedIndex = Array.IndexOf(_heroes, hero);
        if (selectedIndex < 0 && _heroes.Length > 0)
        {
            selectedIndex = 0;
        }

        _heroPicker.Select(selectedIndex);
        SelectHero(selectedIndex);
        Show();
    }

    private void SelectHero(int index)
    {
        _selectedHero = index >= 0 && index < _heroes.Length ? _heroes[index] : null;
        LoadKnowledge();
        RefreshRules(_selectedHero?.CombatStrategy.Count > 0 ? 0 : -1);
    }

    private void LoadKnowledge()
    {
        var knowledge = _selectedHero?.Knowledge;
        _knownLifePercents = knowledge?.LifePercents.Order().ToArray() ?? [];
        _knownPowers = knowledge is null
            ? []
            : DisplayOrder.ByName(_application.Powers.All.Where(power => knowledge.KnowsPower(power.Id)), power => power.Name).ToArray();
        _knownConditions = knowledge is null
            ? []
            : DisplayOrder.ByName(knowledge.Conditions.Where(IsUsable), CombatStrategyLabels.Condition).ToArray();

        _power.Clear();
        foreach (var power in _knownPowers)
        {
            _power.AddItem(power.Name);
        }
        _condition.Clear();
        foreach (var condition in _knownConditions)
        {
            _condition.AddItem(CombatStrategyLabels.Condition(condition), (int)condition);
        }
        _value.Clear();
        foreach (var lifePercent in _knownLifePercents)
        {
            _value.AddItem(CombatStrategyLabels.LifePercent(lifePercent), lifePercent);
        }
    }

    /// <summary>A condition that compares life is only usable once the hero knows at least one value.</summary>
    private bool IsUsable(CombatRuleCondition condition) => !condition.UsesLifePercent() || _knownLifePercents.Length > 0;

    private void RefreshRules(int selectedIndex)
    {
        var rules = _selectedHero?.CombatStrategy ?? [];
        _rules.Clear();
        for (var index = 0; index < rules.Count; index++)
        {
            var description = CombatStrategyLabels.Rule(rules[index], _application.Powers, index);
            var row = _rules.AddItem(description);
            _rules.SetItemTooltip(row, description);
        }

        _empty.Text = _selectedHero is null ? "Nenhum herói disponível." : "Nenhuma regra cadastrada.";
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
            ? $"{hero.Name} ainda não conhece nenhum poder para usar em regras. Veja os Conhecimentos na ficha do herói."
            : $"{hero.Name} ainda não conhece nenhuma condição para usar em regras. Veja os Conhecimentos na ficha do herói.";
    }

    private void ShowRule(int index)
    {
        var rules = _selectedHero?.CombatStrategy ?? [];
        _editingIndex = index >= 0 && index < rules.Count ? index : -1;
        var editing = _editingIndex >= 0;
        _title.Text = editing ? $"Editar regra {_editingIndex + 1}" : "Nova regra";
        _apply.Text = editing ? "Aplicar alterações" : "Adicionar regra";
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
        PopulateTargets(rule?.Target);
        SelectById(_condition, rule is null ? null : (int)rule.Condition);
        SelectById(_value, rule?.Condition.UsesLifePercent() == true ? rule.LifePercent : null);
        SyncValueField();
    }

    private static void SelectById(OptionButton picker, int? id)
    {
        var index = id is { } value ? picker.GetItemIndex(value) : -1;
        picker.Select(index >= 0 ? index : Math.Min(0, picker.ItemCount - 1));
    }

    private void PopulateTargets(CombatRuleTarget? selectedTarget = null)
    {
        var heal = _power.Selected >= 0 && _knownPowers[_power.Selected].Behavior == CombatPower.Heal;
        var targets = DisplayOrder.ByName(heal ? HealTargets : PunchTargets, CombatStrategyLabels.Target).ToArray();
        selectedTarget ??= _target.Selected >= 0 ? (CombatRuleTarget)_target.GetSelectedId() : null;
        _target.Clear();
        foreach (var target in targets)
        {
            _target.AddItem(CombatStrategyLabels.Target(target), (int)target);
        }
        var index = selectedTarget is { } previous ? Array.IndexOf(targets, previous) : -1;
        _target.Select(index >= 0 ? index : 0);
    }

    private void SyncValueField() =>
        _valueField.Visible = _condition.Selected >= 0 && ((CombatRuleCondition)_condition.GetSelectedId()).UsesLifePercent();

    private void ApplyRule()
    {
        if (_selectedHero is not { } hero || !CanBuildRules || _power.Selected < 0 || _target.Selected < 0 || _condition.Selected < 0)
        {
            return;
        }

        var power = _knownPowers[_power.Selected];
        var condition = (CombatRuleCondition)_condition.GetSelectedId();
        var lifePercent = condition.UsesLifePercent() ? _value.GetSelectedId() : 0;
        var rule = new CombatStrategyRule(
            power.Behavior,
            (CombatRuleTarget)_target.GetSelectedId(),
            condition,
            lifePercent,
            power.Id == power.Behavior.ToString() ? null : power.Id);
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
