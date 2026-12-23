using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

public partial class MacrosPresenter : Control
{
    public event Action? Closed;

    private Button? _closeButton;
    private LineEdit? _macroName;
    private Button? _recordButton;
    private Button? _saveButton;
    private Button? _cancelButton;
    private ItemList? _macroList;
    private Button? _addToProgramButton;
    private Button? _editMacroButton;
    private Button? _editProgramButton;
    private ItemList? _programList;
    private Button? _moveStepUpButton;
    private Button? _moveStepDownButton;
    private Button? _removeStepButton;
    private OptionButton? _stepRepeatMode;
    private LineEdit? _stepRepeatValue;
    private Button? _setStepRepeatButton;
    private Label? _activeProgramLabel;
    private MacroEditorPresenter? _macroEditor;
    private ProgramEditorPresenter? _programEditor;
    private GameApplication? _application;
    private Party? _party;
    private DashboardMacroRecorder? _dashboardRecorder;
    private EmptyBackpackStepPanel? _emptyBackpackStep;
    private Label? _title;
    private readonly List<string> _macroIds = new();
    private readonly List<string> _stepIds = new();

    public override void _Ready()
    {
        _closeButton = GetNodeOrNull<Button>("Margin/Rows/Header/CloseButton");
        _macroName = GetNodeOrNull<LineEdit>("Margin/Rows/Scroll/Content/MacroName");
        _recordButton = GetNodeOrNull<Button>("Margin/Rows/Scroll/Content/RecordButton");
        _saveButton = GetNodeOrNull<Button>("Margin/Rows/Scroll/Content/SaveButton");
        _cancelButton = GetNodeOrNull<Button>("Margin/Rows/Scroll/Content/CancelButton");
        _macroList = GetNodeOrNull<ItemList>("Margin/Rows/Scroll/Content/MacroList");
        _addToProgramButton = GetNodeOrNull<Button>("Margin/Rows/Scroll/Content/AddToProgramButton");
        _editMacroButton = GetNodeOrNull<Button>("Margin/Rows/Scroll/Content/EditMacroButton");
        _editProgramButton = GetNodeOrNull<Button>("Margin/Rows/Scroll/Content/EditProgramButton");
        _programList = GetNodeOrNull<ItemList>("Margin/Rows/Scroll/Content/ProgramList");
        _moveStepUpButton = GetNodeOrNull<Button>("Margin/Rows/Scroll/Content/MoveStepUpButton");
        _moveStepDownButton = GetNodeOrNull<Button>("Margin/Rows/Scroll/Content/MoveStepDownButton");
        _removeStepButton = GetNodeOrNull<Button>("Margin/Rows/Scroll/Content/RemoveStepButton");
        _stepRepeatMode = GetNodeOrNull<OptionButton>("Margin/Rows/Scroll/Content/StepRepeatMode");
        _stepRepeatValue = GetNodeOrNull<LineEdit>("Margin/Rows/Scroll/Content/StepRepeat");
        _setStepRepeatButton = GetNodeOrNull<Button>("Margin/Rows/Scroll/Content/SetStepRepeatButton");
        _activeProgramLabel = GetNodeOrNull<Label>("Margin/Rows/Scroll/Content/ActiveProgramLabel");
        _macroEditor = GetNodeOrNull<MacroEditorPresenter>("Margin/Rows/Scroll/Content/Editors/MacroEditor");
        _programEditor = GetNodeOrNull<ProgramEditorPresenter>("Margin/Rows/Scroll/Content/Editors/ProgramEditor");

        RepeatPolicyUi.Configure(_stepRepeatMode);

        if (_closeButton is not null) _closeButton.Pressed += OnClosePressed;
        if (_recordButton is not null) _recordButton.Pressed += OnRecordPressed;
        if (_saveButton is not null) _saveButton.Pressed += OnSavePressed;
        if (_cancelButton is not null) _cancelButton.Pressed += OnCancelPressed;
        if (_addToProgramButton is not null) _addToProgramButton.Pressed += OnAddToProgramPressed;
        if (_editMacroButton is not null) _editMacroButton.Pressed += OnEditMacroPressed;
        if (_editProgramButton is not null) _editProgramButton.Pressed += OnEditProgramPressed;
        if (_moveStepUpButton is not null) _moveStepUpButton.Pressed += () => MoveSelectedStep(-1);
        if (_moveStepDownButton is not null) _moveStepDownButton.Pressed += () => MoveSelectedStep(1);
        if (_removeStepButton is not null) _removeStepButton.Pressed += OnRemoveStepPressed;
        if (_setStepRepeatButton is not null) _setStepRepeatButton.Pressed += OnSetStepRepeatPressed;
    }

    private void OnClosePressed()
    {
        Hide();
        Closed?.Invoke();
    }

    public void Bind(GameApplication application, Party party)
    {
        if (_dashboardRecorder is not null && _party?.Id != party.Id)
        {
            _macroEditor?.Hide();
            _programEditor?.Hide();
            _macroList?.DeselectAll();
            _programList?.DeselectAll();
            if (_macroName is not null) _macroName.Text = string.Empty;
        }

        _application = application;
        _party = party;
        if (_title is not null) _title.Text = $"Macros · {party.Name}";
        _macroEditor?.Bind(application, party, Refresh);
        _programEditor?.Bind(application, party, Refresh);
        Refresh();
    }

    public void Refresh()
    {
        if (_party is null)
        {
            return;
        }

        var selectedMacro = GetSelectedMacroId();
        var selectedStep = GetSelectedStepId();
        RefreshMacros(selectedMacro);
        RefreshProgram(selectedStep);

        if (_dashboardRecorder is not null)
        {
            if (_editMacroButton is not null) _editMacroButton.Disabled = _macroIds.Count == 0;
        }

        SyncProgramStatus();
    }

    internal void ConfigureDashboard(
        Func<IReadOnlyDictionary<TilePosition, string>> destinations, Func<TilePosition, string> locationName)
    {
        var rows = GetNode<VBoxContainer>("Margin/Rows/Scroll/Content");
        rows.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        rows.AddThemeConstantOverride("separation", 10);
        _title = GetNode<Label>("Margin/Rows/Header/Title");
        _title.ThemeTypeVariation = "SectionTitle";
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (_activeProgramLabel is not null) _activeProgramLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _closeButton?.Hide();
        if (_recordButton is not null) _recordButton.Text = "Record macro";
        if (_saveButton is not null) _saveButton.Text = "Save macro";
        if (_cancelButton is not null) _cancelButton.Text = "Cancel recording";
        if (_addToProgramButton is not null) _addToProgramButton.Text = "Add to program";
        if (_editMacroButton is not null) _editMacroButton.Text = "Edit macro";
        if (_moveStepUpButton is not null) _moveStepUpButton.Text = "Move up";
        if (_moveStepDownButton is not null) _moveStepDownButton.Text = "Move down";
        if (_removeStepButton is not null) _removeStepButton.Text = "Remove step";
        if (_setStepRepeatButton is not null) _setStepRepeatButton.Text = "Apply step repeat";
        if (_editProgramButton is not null) _editProgramButton.Text = "Edit program";
        if (_stepRepeatValue is not null) _stepRepeatValue.PlaceholderText = "Times or seconds";
        if (_macroName is not null)
        {
            _macroName.PlaceholderText = "Macro name";
            _macroName.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _macroName.TextChanged += _ => RefreshRecordingControls();
        }

        var recordingButtons = GroupControls(rows, _macroName, _recordButton, _saveButton, _cancelButton);
        _dashboardRecorder = new DashboardMacroRecorder();
        _dashboardRecorder.Configure(locationName);
        rows.AddChild(_dashboardRecorder);
        rows.MoveChild(_dashboardRecorder, recordingButtons.GetIndex() + 1);
        _emptyBackpackStep = new EmptyBackpackStepPanel { Visible = false };
        _emptyBackpackStep.StepRequested += conditions =>
        {
            if (_application is not null && _party is not null)
            {
                _application.RecordEmptyBackpackAction(_party.Id, conditions);
            }
        };
        rows.AddChild(_emptyBackpackStep);
        rows.MoveChild(_emptyBackpackStep, _dashboardRecorder.GetIndex() + 1);
        if (_macroList is not null)
        {
            var heading = new Label { Text = "Saved macros", ThemeTypeVariation = "SectionTitle" };
            rows.AddChild(heading);
            rows.MoveChild(heading, _macroList.GetIndex());
        }

        GroupControls(rows, _addToProgramButton, _editMacroButton);
        GroupControls(rows, _moveStepUpButton, _moveStepDownButton, _removeStepButton);
        GroupControls(rows, _stepRepeatMode, _stepRepeatValue, _setStepRepeatButton);
        _macroEditor?.ConfigureDashboard(destinations, _dashboardRecorder.FormatAction);
        _programEditor?.ConfigureDashboard();
    }

    private static HBoxContainer GroupControls(VBoxContainer rows, params Control?[] controls)
    {
        var group = new HBoxContainer();
        var index = controls[0]!.GetIndex();
        rows.AddChild(group);
        rows.MoveChild(group, index);
        foreach (var control in controls)
        {
            control?.Reparent(group, keepGlobalTransform: false);
        }
        return group;
    }

    private void RefreshRecordingControls()
    {
        var recording = _party?.Automation.Recording;
        if (_recordButton is not null)
        {
            _recordButton.Visible = recording is null;
            _recordButton.Disabled = !CanEditProgram();
        }
        if (_macroName is not null) _macroName.Visible = recording is not null;
        if (_emptyBackpackStep is not null) _emptyBackpackStep.Visible = recording is not null;
        if (_cancelButton is not null) _cancelButton.Visible = recording is not null;
        if (_saveButton is not null)
        {
            _saveButton.Visible = recording is not null;
            _saveButton.Disabled = recording?.Actions.Count is not > 0 || string.IsNullOrWhiteSpace(_macroName?.Text);
        }
    }

    internal void SyncProgramStatus()
    {
        if (_party is null || _application is null)
        {
            return;
        }

        var runner = _party.Automation.Runner;
        if (_dashboardRecorder is not null)
        {
            RefreshRecordingControls();
            var editingAllowed = CanEditProgram();
            if (_addToProgramButton is not null) _addToProgramButton.Disabled = !editingAllowed || _macroIds.Count == 0;
            if (_moveStepUpButton is not null) _moveStepUpButton.Disabled = !editingAllowed || _stepIds.Count < 2;
            if (_moveStepDownButton is not null) _moveStepDownButton.Disabled = !editingAllowed || _stepIds.Count < 2;
            if (_removeStepButton is not null) _removeStepButton.Disabled = !editingAllowed || _stepIds.Count == 0;
            if (_setStepRepeatButton is not null) _setStepRepeatButton.Disabled = !editingAllowed || _stepIds.Count == 0;
            _programEditor?.SetEditingAllowed(editingAllowed);
        }

        if (_activeProgramLabel is not null)
        {
            _activeProgramLabel.Text = _dashboardRecorder is null
                ? $"Active Program: {runner.State} | Next: {FormatAction(runner.NextAction)}"
                : $"Program · {FormatProgramState(runner.State)} · {runner.ErrorMessage ?? _dashboardRecorder.FormatAction(runner.CurrentAction ?? runner.NextAction)}";
        }
        _dashboardRecorder?.Sync(_party.Automation.Recording);
    }

    private bool CanEditProgram() => _dashboardRecorder is null || _party?.Automation.Runner.State
        is ProgramRunnerState.Idle or ProgramRunnerState.Error;

    internal static string FormatProgramState(ProgramRunnerState state) => state switch
    {
        ProgramRunnerState.Running => "Running",
        ProgramRunnerState.PauseRequested => "Pausing",
        ProgramRunnerState.Paused => "Paused",
        ProgramRunnerState.StopRequested => "Stopping",
        ProgramRunnerState.Error => "Error",
        _ => "Stopped"
    };

    private void RefreshMacros(string? selectedMacro)
    {
        if (_party is null || _macroList is null)
        {
            return;
        }

        _macroIds.Clear();
        _macroList.Clear();
        foreach (var macro in DisplayOrder.ByName(_party.Automation.Macros, macro => macro.Name))
        {
            _macroIds.Add(macro.Id);
            var unit = _dashboardRecorder is null ? "actions" : macro.Actions.Count == 1 ? "step" : "steps";
            _macroList.AddItem($"{macro.Name} ({macro.Actions.Count} {unit})");
        }

        SelectById(_macroList, _macroIds, selectedMacro);
    }

    private void RefreshProgram(string? selectedStep)
    {
        if (_party is null || _programList is null)
        {
            return;
        }

        _stepIds.Clear();
        _programList.Clear();
        foreach (var step in _party.Automation.Program.Steps)
        {
            var macro = _party.Automation.TryGetMacro(step.MacroId);
            _stepIds.Add(step.Id);
            var repeat = _dashboardRecorder is null
                ? RepeatPolicyUi.Format(step.Repeat)
                : RepeatPolicyUi.Describe(step.Repeat);
            _programList.AddItem($"{macro?.Name ?? step.MacroId} · {repeat}");
        }

        SelectById(_programList, _stepIds, selectedStep);
    }

    private void OnRecordPressed()
    {
        if (_application is null || _party is null || !CanEditProgram())
        {
            return;
        }

        try
        {
            _application.StartRecordingMacro(_party.Id);
            Refresh();
            if (_dashboardRecorder is not null)
            {
                OnClosePressed();
            }
        }
        catch (Exception ex)
        {
            GD.Print($"Record Macro failed: {ex.Message}");
        }
    }

    private void OnSavePressed()
    {
        if (_application is null || _party is null || _macroName is null)
        {
            return;
        }

        try
        {
            var saved = _application.SaveRecordingMacro(_party.Id, _macroName.Text.Trim());
            _macroName.Text = string.Empty;
            Refresh();
            if (_macroList is not null) SelectById(_macroList, _macroIds, saved.Id);
        }
        catch (Exception ex)
        {
            GD.Print($"Save Macro failed: {ex.Message}");
        }
    }

    private void OnCancelPressed()
    {
        if (_application is null || _party is null)
        {
            return;
        }

        _application.CancelRecordingMacro(_party.Id);
        Refresh();
    }

    private void OnAddToProgramPressed()
    {
        if (_application is null || _party is null || !CanEditProgram())
        {
            return;
        }

        var macroId = GetSelectedMacroId();
        if (macroId is null)
        {
            return;
        }

        try
        {
            _application.AddMacroToProgram(_party.Id, macroId, RepeatPolicy.Once);
            Refresh();
        }
        catch (Exception ex)
        {
            GD.Print($"Add Macro to Program failed: {ex.Message}");
        }
    }

    private void OnEditMacroPressed()
    {
        var macroId = GetSelectedMacroId();
        if (macroId is not null)
        {
            _macroEditor?.Open(macroId);
        }
    }

    private void OnEditProgramPressed()
    {
        _programEditor?.Open();
    }

    private void MoveSelectedStep(int offset)
    {
        if (_application is null || _party is null || !CanEditProgram())
        {
            return;
        }

        var selected = GetSelectedProgramIndex();
        if (selected < 0)
        {
            return;
        }

        var newIndex = selected + offset;
        if (newIndex < 0 || newIndex >= _stepIds.Count)
        {
            return;
        }

        _application.MoveProgramStep(_party.Id, _stepIds[selected], newIndex);
        Refresh();
    }

    private void OnRemoveStepPressed()
    {
        if (_application is null || _party is null || !CanEditProgram())
        {
            return;
        }

        var stepId = GetSelectedStepId();
        if (stepId is null)
        {
            return;
        }

        _application.RemoveProgramStep(_party.Id, stepId);
        Refresh();
    }

    private void OnSetStepRepeatPressed()
    {
        if (_application is null || _party is null || !CanEditProgram())
        {
            return;
        }

        var stepId = GetSelectedStepId();
        if (stepId is null || !RepeatPolicyUi.TryRead(_stepRepeatMode, _stepRepeatValue, out var repeat))
        {
            return;
        }

        _application.SetProgramStepRepeat(_party.Id, stepId, repeat);
        Refresh();
    }

    private string? GetSelectedMacroId()
    {
        var index = GetSelectedIndex(_macroList);
        return index >= 0 && index < _macroIds.Count ? _macroIds[index] : null;
    }

    private string? GetSelectedStepId()
    {
        var index = GetSelectedProgramIndex();
        return index >= 0 && index < _stepIds.Count ? _stepIds[index] : null;
    }

    private int GetSelectedProgramIndex()
    {
        return GetSelectedIndex(_programList);
    }

    private static int GetSelectedIndex(ItemList? list)
    {
        var selected = list?.GetSelectedItems();
        return selected is { Length: > 0 } ? selected[0] : -1;
    }

    private static void SelectById(ItemList list, IReadOnlyList<string> ids, string? selectedId)
    {
        if (ids.Count == 0)
        {
            return;
        }

        var index = selectedId is null ? 0 : FindIndex(ids, selectedId);
        list.Select(index < 0 ? 0 : index);
    }

    private static int FindIndex(IReadOnlyList<string> ids, string selectedId)
    {
        for (var i = 0; i < ids.Count; i++)
        {
            if (ids[i] == selectedId)
            {
                return i;
            }
        }

        return -1;
    }

    private static string FormatAction(MacroAction? action)
    {
        return action switch
        {
            null => "none",
            MoveToMacroAction move => $"MoveTo ({move.Destination.X}, {move.Destination.Y})",
            GatherMacroAction gather => $"{gather.Kind} x{RepeatPolicyUi.Format(gather.Repeat)}",
            _ => action.Kind.ToString()
        };
    }
}
