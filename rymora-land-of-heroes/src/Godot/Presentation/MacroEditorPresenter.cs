using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

public partial class MacroEditorPresenter : PanelContainer
{
    private Label? _titleLabel;
    private LineEdit? _nameEdit;
    private Button? _renameButton;
    private ItemList? _actionList;
    private Button? _moveUpButton;
    private Button? _moveDownButton;
    private Button? _removeButton;
    private LineEdit? _moveX;
    private LineEdit? _moveY;
    private Button? _setMoveButton;
    private OptionButton? _repeatMode;
    private LineEdit? _repeatValue;
    private Button? _setRepeatButton;
    private GameApplication? _application;
    private Party? _party;
    private Action? _changed;
    private string? _macroId;
    private OptionButton? _namedDestination;
    private CheckBox? _cautious;
    private CheckBox? _mounted;
    private TilePosition[] _destinationPositions = Array.Empty<TilePosition>();
    private Func<IReadOnlyDictionary<TilePosition, string>>? _getDestinations;
    private StepLabels? _stepLabels;
    private readonly HBoxContainer _saleFields = new();
    private readonly OptionButton _seller = new() { CustomMinimumSize = new Vector2(150, 0) };
    private readonly SaleAmountFields _saleAmount = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly Button _applySale = new() { Text = "Apply sale" };
    private string[] _sellerIds = Array.Empty<string>();
    private readonly List<string> _actionIds = new();

    public override void _Ready()
    {
        _titleLabel = GetNodeOrNull<Label>("Margin/Rows/TitleLabel");
        _nameEdit = GetNodeOrNull<LineEdit>("Margin/Rows/NameEdit");
        _renameButton = GetNodeOrNull<Button>("Margin/Rows/RenameButton");
        _actionList = GetNodeOrNull<ItemList>("Margin/Rows/ActionList");
        _moveUpButton = GetNodeOrNull<Button>("Margin/Rows/ActionButtons/MoveUpButton");
        _moveDownButton = GetNodeOrNull<Button>("Margin/Rows/ActionButtons/MoveDownButton");
        _removeButton = GetNodeOrNull<Button>("Margin/Rows/ActionButtons/RemoveButton");
        _moveX = GetNodeOrNull<LineEdit>("Margin/Rows/MoveFields/MoveX");
        _moveY = GetNodeOrNull<LineEdit>("Margin/Rows/MoveFields/MoveY");
        _setMoveButton = GetNodeOrNull<Button>("Margin/Rows/MoveFields/SetMoveButton");
        _repeatMode = GetNodeOrNull<OptionButton>("Margin/Rows/RepeatFields/RepeatMode");
        _repeatValue = GetNodeOrNull<LineEdit>("Margin/Rows/RepeatFields/RepeatCount");
        _setRepeatButton = GetNodeOrNull<Button>("Margin/Rows/RepeatFields/SetRepeatButton");

        _cautious = new CheckBox { Text = "Cautious mode" };
        var rows = GetNode<VBoxContainer>("Margin/Rows");
        rows.AddChild(_cautious);
        rows.MoveChild(_cautious, GetNode<Control>("Margin/Rows/RepeatFields").GetIndex() + 1);
        _cautious.Toggled += enabled =>
        {
            ChangeSelectedStep(step => step with { Cautious = enabled });
        };
        _mounted = new CheckBox { Text = "Mounted" };
        rows.AddChild(_mounted);
        rows.MoveChild(_mounted, _cautious.GetIndex() + 1);
        _mounted.Toggled += enabled => ChangeSelectedStep(step => step with { Mounted = enabled });
        RepeatPolicyUi.Configure(_repeatMode);
        _saleFields.AddThemeConstantOverride("separation", 12);
        _saleFields.AddChild(_seller);
        _saleFields.AddChild(_saleAmount);
        _saleFields.AddChild(_applySale);
        _seller.ItemSelected += _ => _applySale.Disabled = false;
        _applySale.Pressed += OnSetSalePressed;
        rows.AddChild(_saleFields);
        rows.MoveChild(_saleFields, _cautious.GetIndex());

        if (_renameButton is not null) _renameButton.Pressed += OnRenamePressed;
        if (_moveUpButton is not null) _moveUpButton.Pressed += () => MoveSelectedAction(-1);
        if (_moveDownButton is not null) _moveDownButton.Pressed += () => MoveSelectedAction(1);
        if (_removeButton is not null) _removeButton.Pressed += OnRemovePressed;
        if (_setMoveButton is not null) _setMoveButton.Pressed += OnSetMovePressed;
        if (_setRepeatButton is not null) _setRepeatButton.Pressed += OnSetRepeatPressed;
        if (_actionList is not null) _actionList.ItemSelected += OnActionSelected;
    }

    public void Bind(GameApplication application, Party party, Action changed)
    {
        _application = application;
        _party = party;
        _changed = changed;
    }

    internal void ConfigureDashboard(Func<IReadOnlyDictionary<TilePosition, string>> destinations, StepLabels stepLabels)
    {
        _stepLabels = stepLabels;
        _getDestinations = destinations;
        _namedDestination = GD.Load<PackedScene>("res://scenes/searchable_picker.tscn").Instantiate<OptionButton>();
        _namedDestination.Name = "EditDestination";
        var moveFields = GetNode<HBoxContainer>("Margin/Rows/MoveFields");
        moveFields.AddChild(_namedDestination);
        moveFields.MoveChild(_namedDestination, 0);
        _moveX?.Hide();
        _moveY?.Hide();
        if (_setMoveButton is not null) _setMoveButton.Text = "Apply destination";
        if (_setRepeatButton is not null) _setRepeatButton.Text = "Apply repeat";
        if (_repeatValue is not null) _repeatValue.PlaceholderText = "Times or seconds";
        if (_renameButton is not null) _renameButton.Text = "Rename";
        if (_moveUpButton is not null) _moveUpButton.Text = "Move up";
        if (_moveDownButton is not null) _moveDownButton.Text = "Move down";
        if (_removeButton is not null) _removeButton.Text = "Remove";
    }

    public void Open(string macroId)
    {
        _macroId = macroId;
        if (_namedDestination is not null && _getDestinations is not null)
        {
            var destinations = DisplayOrder.ByName(_getDestinations(), destination => destination.Value).ToArray();
            _destinationPositions = destinations.Select(destination => destination.Key).ToArray();
            _namedDestination.Clear();
            foreach (var destination in destinations)
            {
                _namedDestination.AddItem(destination.Value);
            }
        }
        Show();
        Refresh();
    }

    private void Refresh()
    {
        var macro = GetMacro();
        if (macro is null)
        {
            return;
        }

        if (_titleLabel is not null) _titleLabel.Text = $"Edit · {macro.Name}";
        if (_nameEdit is not null) _nameEdit.Text = macro.Name;

        var selectedAction = GetSelectedActionId();
        _actionIds.Clear();
        _actionList?.Clear();
        _actionIds.AddRange(macro.Actions.Select(action => action.Id));
        foreach (var label in _party is null || _stepLabels is null ? [] : _stepLabels.DescribeAll(_party, macro.Actions))
        {
            _actionList?.AddItem(label);
        }

        if (_actionList is not null && _actionIds.Count > 0)
        {
            var index = selectedAction is null ? 0 : _actionIds.IndexOf(selectedAction);
            _actionList.Select(index < 0 ? 0 : index);
        }
        FillSelectedActionFields();
    }

    private void OnRenamePressed()
    {
        if (_application is null || _party is null || _macroId is null || _nameEdit is null)
        {
            return;
        }

        try
        {
            _application.RenameMacro(_party.Id, _macroId, _nameEdit.Text);
            _changed?.Invoke();
            Refresh();
        }
        catch (Exception ex)
        {
            GD.Print($"Rename Macro failed: {ex.Message}");
        }
    }

    private void MoveSelectedAction(int offset)
    {
        if (_application is null || _party is null || _macroId is null)
        {
            return;
        }

        var index = GetSelectedActionIndex();
        var newIndex = index + offset;
        if (index < 0 || newIndex < 0 || newIndex >= _actionIds.Count)
        {
            return;
        }

        _application.MoveMacroAction(_party.Id, _macroId, _actionIds[index], newIndex);
        _changed?.Invoke();
        Refresh();
    }

    private void OnRemovePressed()
    {
        if (_application is null || _party is null || _macroId is null)
        {
            return;
        }

        var actionId = GetSelectedActionId();
        if (actionId is null)
        {
            return;
        }

        _application.RemoveMacroAction(_party.Id, _macroId, actionId);
        _changed?.Invoke();
        Refresh();
    }

    private void OnSetMovePressed()
    {
        if (_moveX is null || _moveY is null)
        {
            return;
        }

        TilePosition destination;
        if (_namedDestination is not null)
        {
            if (_namedDestination.Selected < 0)
            {
                return;
            }
            destination = _destinationPositions[_namedDestination.Selected];
        }
        else if (int.TryParse(_moveX.Text, out var x) && int.TryParse(_moveY.Text, out var y))
        {
            destination = new TilePosition(x, y);
        }
        else
        {
            GD.Print("MoveTo destination requires whole-number X and Y.");
            return;
        }

        ChangeSelectedStep(step => step with { Destination = destination });
    }

    private void OnSetSalePressed() => ChangeSelectedStep(step => step.Action == PartyPlanAction.Deposit
        ? _saleAmount.Apply(step with { HeroId = _sellerIds[_seller.Selected] })
        : _saleAmount.Apply(step with { TargetId = _sellerIds[_seller.Selected] }));

    /// <summary>Changes what the selected action does, keeping how it repeats.</summary>
    private void ChangeSelectedStep(Func<PartyPlanStep, PartyPlanStep> change)
    {
        if (_application is null || _party is null || _macroId is null || GetSelectedAction() is not { } action)
        {
            return;
        }

        _application.SetMacroActionStep(_party.Id, _macroId, action.Id, change(action.Step));
        _changed?.Invoke();
        Refresh();
    }

    private void OnSetRepeatPressed()
    {
        if (_application is null || _party is null || _macroId is null)
        {
            return;
        }

        var actionId = GetSelectedActionId();
        if (actionId is null || !RepeatPolicyUi.TryRead(_repeatMode, _repeatValue, out var repeat))
        {
            return;
        }

        try
        {
            _application.SetMacroActionRepeat(_party.Id, _macroId, actionId, repeat);
            _changed?.Invoke();
            Refresh();
        }
        catch (Exception ex)
        {
            GD.Print($"Set action repeat failed: {ex.Message}");
        }
    }

    private void OnActionSelected(long index)
    {
        FillSelectedActionFields();
    }

    private void FillSelectedActionFields()
    {
        var action = GetSelectedAction();
        var step = action?.Step;
        if (_cautious is not null)
        {
            _cautious.Visible = step?.Action is PartyPlanAction.Travel or PartyPlanAction.Gather or PartyPlanAction.Tame;
            _cautious.SetPressedNoSignal(step?.Cautious == true);
        }

        if (_mounted is not null)
        {
            _mounted.Visible = step?.Action is PartyPlanAction.Travel;
            _mounted.SetPressedNoSignal(step?.Mounted == true);
        }

        GetNode<Control>("Margin/Rows/MoveFields").Visible = step?.Action == PartyPlanAction.Travel;
        GetNode<Control>("Margin/Rows/RepeatFields").Visible = action?.RepeatModes.Count > 1;
        _saleFields.Visible = step?.Action is PartyPlanAction.Sell or PartyPlanAction.Deposit;
        if (step?.Destination is { } destination)
        {
            _namedDestination?.Select(Array.IndexOf(_destinationPositions, destination));
            if (_moveX is not null) _moveX.Text = destination.X.ToString();
            if (_moveY is not null) _moveY.Text = destination.Y.ToString();
        }

        if (step?.Action is PartyPlanAction.Sell or PartyPlanAction.Deposit)
        {
            FillSaleFields(step);
        }

        if (action is { RepeatModes.Count: > 1 } && _repeatMode is not null)
        {
            RepeatPolicyUi.Offer(_repeatMode, action.RepeatModes);
            RepeatPolicyUi.Write(_repeatMode, _repeatValue, action.Repeat);
        }
    }

    /// <summary>A sale or deposit recorded before the hero was chosen, or whose hero left the party, asks for one.</summary>
    private void FillSaleFields(PartyPlanStep sale)
    {
        var heroes = DisplayOrder.ByName(_party!.ItemCarriers, carrier => carrier.Name).ToArray();
        _sellerIds = heroes.Select(hero => hero.Id).ToArray();
        _seller.Clear();
        foreach (var hero in heroes)
        {
            _seller.AddItem(hero.Name);
        }

        var isDeposit = sale.Action == PartyPlanAction.Deposit;
        _saleAmount.SetVerb(isDeposit ? "Deposit" : "Sell");
        _applySale.Text = isDeposit ? "Apply deposit" : "Apply sale";
        var seller = Array.IndexOf(_sellerIds, isDeposit ? sale.HeroId : sale.TargetId);
        _seller.Select(seller);
        _applySale.Disabled = seller < 0;
        if (seller < 0)
        {
            _seller.Text = "Choose hero";
        }

        _saleAmount.Write(sale);
    }

    private MacroAction? GetSelectedAction() => GetMacro()?.Actions.FirstOrDefault(action => action.Id == GetSelectedActionId());

    private PartyMacro? GetMacro()
    {
        return _party is null || _macroId is null ? null : _party.Automation.TryGetMacro(_macroId);
    }

    private string? GetSelectedActionId()
    {
        var index = GetSelectedActionIndex();
        return index >= 0 && index < _actionIds.Count ? _actionIds[index] : null;
    }

    private int GetSelectedActionIndex()
    {
        var selected = _actionList?.GetSelectedItems();
        return selected is { Length: > 0 } ? selected[0] : -1;
    }
}
