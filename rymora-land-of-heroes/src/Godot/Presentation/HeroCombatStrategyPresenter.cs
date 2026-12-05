using System;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

public partial class HeroCombatStrategyPresenter : PanelContainer
{
    internal event Action? Closed;

    private static readonly CombatRuleTarget[] HealTargets =
        [CombatRuleTarget.Self, CombatRuleTarget.Allies];
    private static readonly CombatRuleTarget[] PunchTargets =
        [CombatRuleTarget.Enemies];
    private static readonly CombatStrategyRule DefaultRule =
        new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.LifeAtMost, 50);

    private GameApplication _application = null!;
    private Creature[] _heroes = [];
    private PowerDefinition[] _powers = [];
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
    private Label _title = null!;
    private OptionButton _power = null!;
    private OptionButton _target = null!;
    private OptionButton _condition = null!;
    private VBoxContainer _lifeField = null!;
    private SpinBox _life = null!;
    private Button _apply = null!;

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
        _title = GetNode<Label>("%StrategyEditorTitle");
        _power = GetNode<OptionButton>("%StrategyPower");
        _target = GetNode<OptionButton>("%StrategyTarget");
        _condition = GetNode<OptionButton>("%StrategyCondition");
        _lifeField = GetNode<VBoxContainer>("%StrategyLifeField");
        _life = GetNode<SpinBox>("%StrategyLife");
        _apply = GetNode<Button>("%StrategyApply");

        _powers = DisplayOrder.ByName(application.Powers.All, power => power.Name).ToArray();
        foreach (var power in _powers)
        {
            _power.AddItem(power.Name);
        }
        foreach (var condition in DisplayOrder.ByName(Enum.GetValues<CombatRuleCondition>(), ConditionName))
        {
            _condition.AddItem(ConditionName(condition), (int)condition);
        }

        _heroPicker.ItemSelected += index => SelectHero((int)index);
        _rules.ItemSelected += index => ShowRule((int)index);
        _power.ItemSelected += _ => PopulateTargets();
        _condition.ItemSelected += _ => SyncLifeField();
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

    internal void Open() => Open(_application.Parties.Selected?.Leader);

    internal void Open(Creature? hero)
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
        if (selectedIndex < 0)
        {
            selectedIndex = Array.IndexOf(_heroes, _application.Parties.Selected?.Leader);
        }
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
        RefreshRules(_selectedHero?.CombatStrategy.Count > 0 ? 0 : -1);
    }

    private void RefreshRules(int selectedIndex)
    {
        var rules = _selectedHero?.CombatStrategy ?? [];
        _rules.Clear();
        for (var index = 0; index < rules.Count; index++)
        {
            var description = FormatRule(rules[index], index);
            var row = _rules.AddItem(description);
            _rules.SetItemTooltip(row, description);
        }

        _empty.Text = _selectedHero is null ? "Nenhum herói disponível." : "Nenhuma regra cadastrada.";
        _empty.Visible = rules.Count == 0;
        _rules.Visible = rules.Count > 0;
        _new.Disabled = _selectedHero is null;
        _editor.Visible = _selectedHero is not null;
        if (selectedIndex >= 0 && selectedIndex < rules.Count)
        {
            _rules.Select(selectedIndex);
            _rules.EnsureCurrentIsVisible();
        }
        ShowRule(selectedIndex);
    }

    private void ShowRule(int index)
    {
        var rules = _selectedHero?.CombatStrategy ?? [];
        _editingIndex = index >= 0 && index < rules.Count ? index : -1;
        var editing = _editingIndex >= 0;
        var rule = editing ? rules[_editingIndex] : DefaultRule;
        _title.Text = editing ? $"Editar regra {_editingIndex + 1}" : "Nova regra";
        _apply.Text = editing ? "Aplicar alterações" : "Adicionar regra";
        _up.Disabled = _editingIndex <= 0;
        _down.Disabled = !editing || _editingIndex >= rules.Count - 1;
        _delete.Disabled = !editing;
        var selectedPowerId = _application.Powers.Get(rule.Power, rule.PowerId).Id;
        _power.Select(Array.FindIndex(_powers, power => string.Equals(power.Id, selectedPowerId, StringComparison.OrdinalIgnoreCase)));
        PopulateTargets(rule.Target);
        _condition.Select(_condition.GetItemIndex((int)rule.Condition));
        _life.Value = rule.LifePercent;
        SyncLifeField();
    }

    private void PopulateTargets(CombatRuleTarget? selectedTarget = null)
    {
        var targets = DisplayOrder.ByName(_power.Selected >= 0 && _powers[_power.Selected].Behavior == CombatPower.Heal ? HealTargets : PunchTargets, TargetName).ToArray();
        selectedTarget ??= (CombatRuleTarget)_target.GetSelectedId();
        _target.Clear();
        foreach (var target in targets)
        {
            _target.AddItem(TargetName(target), (int)target);
        }
        var index = Array.IndexOf(targets, selectedTarget.Value);
        _target.Select(index >= 0 ? index : 0);
    }

    private void SyncLifeField() =>
        _lifeField.Visible = (CombatRuleCondition)_condition.GetSelectedId() != CombatRuleCondition.Always;

    private void ApplyRule()
    {
        if (_selectedHero is not { } hero || _power.Selected < 0 || _target.Selected < 0 || _condition.Selected < 0)
        {
            return;
        }

        if (_lifeField.Visible)
        {
            _life.Apply();
        }
        var rule = new CombatStrategyRule(
            _powers[_power.Selected].Behavior,
            (CombatRuleTarget)_target.GetSelectedId(),
            (CombatRuleCondition)_condition.GetSelectedId(),
            (int)_life.Value,
            _powers[_power.Selected].Id == _powers[_power.Selected].Behavior.ToString() ? null : _powers[_power.Selected].Id);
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
        hero.SetCombatStrategy(rules);
        RefreshRules(index);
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
        hero.SetCombatStrategy(rules);
        RefreshRules(index);
    }

    private void DeleteRule()
    {
        if (_selectedHero is not { } hero || _editingIndex < 0)
        {
            return;
        }

        var rules = hero.CombatStrategy.ToList();
        rules.RemoveAt(_editingIndex);
        hero.SetCombatStrategy(rules);
        RefreshRules(Math.Min(_editingIndex, rules.Count - 1));
    }

    private string FormatRule(CombatStrategyRule rule, int index)
    {
        var condition = ConditionName(rule.Condition);
        var limit = rule.Condition == CombatRuleCondition.Always ? string.Empty : $" {rule.LifePercent}%";
        return $"{index + 1}. {_application.Powers.Get(rule.Power, rule.PowerId).Name} · {TargetName(rule.Target)} · {condition}{limit}";
    }

    private static string TargetName(CombatRuleTarget target) => target switch
    {
        CombatRuleTarget.Self => "Próprio herói",
        CombatRuleTarget.Allies => "Aliados",
        CombatRuleTarget.Enemies => "Inimigos",
        _ => throw new ArgumentOutOfRangeException(nameof(target))
    };

    private static string ConditionName(CombatRuleCondition condition) => condition switch
    {
        CombatRuleCondition.Always => "Sempre",
        CombatRuleCondition.LifeAtMost => "Vida de até",
        CombatRuleCondition.LifeAtLeast => "Vida a partir de",
        _ => throw new ArgumentOutOfRangeException(nameof(condition))
    };
}
