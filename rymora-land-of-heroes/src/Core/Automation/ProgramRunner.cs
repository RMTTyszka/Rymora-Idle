namespace RymoraLandOfHeroes.Core.Automation;

public enum ProgramRunnerState
{
    Idle,
    Running,
    PauseRequested,
    Paused,
    StopRequested,
    Error
}

public sealed record ProgramRunnerRuntimeState(
    ProgramRunnerState State,
    string? ErrorMessage,
    IReadOnlyList<MacroAction> CurrentMacroActions,
    MacroAction? CurrentAction,
    int ProgramStepIndex,
    int MacroActionIndex,
    int StepIteration,
    int ProgramIteration,
    int ActionIteration,
    double ProgramElapsedSeconds,
    double StepElapsedSeconds,
    double ActionElapsedSeconds,
    string? CurrentExecutionId);

public sealed class ProgramRunner
{
    private IReadOnlyList<MacroAction> _currentMacroActions = Array.Empty<MacroAction>();
    private int _programStepIndex;
    private int _macroActionIndex;
    private int _stepIteration;
    private int _programIteration;
    private int _actionIteration;
    private double _programElapsedSeconds;
    private double _stepElapsedSeconds;
    private double _actionElapsedSeconds;
    private string? _currentExecutionId;

    public ProgramRunnerState State { get; private set; } = ProgramRunnerState.Idle;
    public string? ErrorMessage { get; private set; }

    /// <summary>Why the last action that couldn't be done was passed over, since the program started.</summary>
    public string? SkipReason { get; private set; }
    public MacroAction? CurrentAction { get; private set; }

    /// <summary>Whether the program waits for its current action to end so it can pause or stop.</summary>
    public bool IsEnding => State is ProgramRunnerState.PauseRequested or ProgramRunnerState.StopRequested;
    public int CurrentActionIteration => _actionIteration;
    public MacroAction? NextAction => _macroActionIndex < _currentMacroActions.Count ? _currentMacroActions[_macroActionIndex] : null;

    public ProgramRunnerRuntimeState CaptureState()
    {
        return new ProgramRunnerRuntimeState(
            State,
            ErrorMessage,
            _currentMacroActions.ToArray(),
            CurrentAction,
            _programStepIndex,
            _macroActionIndex,
            _stepIteration,
            _programIteration,
            _actionIteration,
            _programElapsedSeconds,
            _stepElapsedSeconds,
            _actionElapsedSeconds,
            _currentExecutionId);
    }

    public void Restore(ProgramRunnerRuntimeState state)
    {
        State = state.State;
        ErrorMessage = state.ErrorMessage;
        _currentMacroActions = state.CurrentMacroActions.ToArray();
        CurrentAction = state.CurrentAction;
        _programStepIndex = state.ProgramStepIndex;
        _macroActionIndex = state.MacroActionIndex;
        _stepIteration = state.StepIteration;
        _programIteration = state.ProgramIteration;
        _actionIteration = state.ActionIteration;
        _programElapsedSeconds = state.ProgramElapsedSeconds;
        _stepElapsedSeconds = state.StepElapsedSeconds;
        _actionElapsedSeconds = state.ActionElapsedSeconds;
        _currentExecutionId = state.CurrentExecutionId;
    }

    /// <summary>
    /// Starts the program from its first step, or goes on from where it paused. A program that is running, or that still finishes its
    /// last action before stopping, is left alone.
    /// </summary>
    public void Play()
    {
        switch (State)
        {
            case ProgramRunnerState.Paused or ProgramRunnerState.PauseRequested:
                State = ProgramRunnerState.Running;
                break;
            case ProgramRunnerState.Idle or ProgramRunnerState.Error:
                ResetToIdle();
                ErrorMessage = null;
                SkipReason = null;
                State = ProgramRunnerState.Running;
                break;
        }
    }

    public void Pause()
    {
        if (State == ProgramRunnerState.Running)
        {
            if (_currentExecutionId is null)
            {
                State = ProgramRunnerState.Paused;
                return;
            }

            State = ProgramRunnerState.PauseRequested;
        }
    }

    public void Stop()
    {
        if (State == ProgramRunnerState.Paused)
        {
            ResetToIdle();
            return;
        }

        if (State is ProgramRunnerState.Running or ProgramRunnerState.PauseRequested)
        {
            if (_currentExecutionId is null)
            {
                ResetToIdle();
                return;
            }

            State = ProgramRunnerState.StopRequested;
        }
    }

    public MacroActionExecution? TryStartNextAction(PartyAutomation automation)
    {
        if (State != ProgramRunnerState.Running || _currentExecutionId is not null)
        {
            return null;
        }

        if (automation.Program.Steps.Count == 0)
        {
            Fail("Program has no Macro steps.");
            return null;
        }

        if (_currentMacroActions.Count == 0 || _macroActionIndex >= _currentMacroActions.Count)
        {
            if (!StartNextMacro(automation))
            {
                if (State == ProgramRunnerState.Running)
                {
                    State = ProgramRunnerState.Idle;
                }

                return null;
            }
        }

        var action = _currentMacroActions[_macroActionIndex];
        _actionIteration++;
        _currentExecutionId = $"run-{Guid.NewGuid():N}";
        CurrentAction = action;
        return new MacroActionExecution(_currentExecutionId, action, action.NextRun(_actionElapsedSeconds));
    }

    public void CompleteAction(string executionId, double elapsedSeconds)
    {
        if (_currentExecutionId != executionId)
        {
            throw new InvalidOperationException($"Unknown automation execution id: {executionId}.");
        }

        CountTime(elapsedSeconds);
        EndAction(ShouldRepeatCurrentAction());
    }

    /// <summary>Passes over the current action, which can't be done or can't go on, and goes on with the next one.</summary>
    public void SkipAction(string reason, double elapsedSeconds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        CountTime(elapsedSeconds);
        SkipReason = reason;
        EndAction(repeats: false);
    }

    private void CountTime(double elapsedSeconds)
    {
        if (!double.IsFinite(elapsedSeconds) || elapsedSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsedSeconds), "Elapsed seconds must be finite and non-negative.");
        }

        _actionElapsedSeconds += elapsedSeconds;
        _stepElapsedSeconds += elapsedSeconds;
        _programElapsedSeconds += elapsedSeconds;
    }

    private void EndAction(bool repeats)
    {
        _currentExecutionId = null;
        CurrentAction = null;
        if (!repeats)
        {
            _macroActionIndex++;
            _actionIteration = 0;
            _actionElapsedSeconds = 0;
        }

        if (State == ProgramRunnerState.PauseRequested)
        {
            State = ProgramRunnerState.Paused;
            return;
        }

        if (State == ProgramRunnerState.StopRequested)
        {
            ResetToIdle();
        }
    }

    public void Fail(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ErrorMessage = message;
        _currentExecutionId = null;
        CurrentAction = null;
        State = ProgramRunnerState.Error;
    }

    private bool StartNextMacro(PartyAutomation automation)
    {
        while (true)
        {
            if (_programStepIndex >= automation.Program.Steps.Count)
            {
                _programIteration++;
                if (!ShouldRepeat(automation.Program.Repeat, _programIteration, _programElapsedSeconds))
                {
                    return false;
                }

                _programStepIndex = 0;
                _stepIteration = 0;
                _stepElapsedSeconds = 0;
            }

            var step = automation.Program.Steps[_programStepIndex];
            if (!ShouldRepeat(step.Repeat, _stepIteration, _stepElapsedSeconds))
            {
                _programStepIndex++;
                _stepIteration = 0;
                _stepElapsedSeconds = 0;
                continue;
            }

            var macro = automation.TryGetMacro(step.MacroId);
            if (macro is null)
            {
                Fail($"Macro not found: {step.MacroId}.");
                return false;
            }

            _currentMacroActions = macro.Actions.ToArray();
            _macroActionIndex = 0;
            _actionIteration = 0;
            _actionElapsedSeconds = 0;
            _stepIteration++;

            if (_currentMacroActions.Count == 0)
            {
                Fail($"Macro has no actions: {macro.Id}.");
                return false;
            }

            return true;
        }
    }

    private bool ShouldRepeatCurrentAction()
    {
        if (_macroActionIndex >= _currentMacroActions.Count)
        {
            return false;
        }

        return ShouldRepeat(_currentMacroActions[_macroActionIndex].Repeat, _actionIteration, _actionElapsedSeconds);
    }

    private static bool ShouldRepeat(RepeatPolicy repeat, int completedIterations, double elapsedSeconds)
    {
        return repeat.Mode switch
        {
            RepeatMode.Once => completedIterations < 1,
            RepeatMode.Count => completedIterations < repeat.RepeatCount!.Value,
            RepeatMode.Forever => true,
            RepeatMode.Duration => elapsedSeconds < repeat.Seconds!.Value,
            _ => throw new ArgumentOutOfRangeException(nameof(repeat), "Unknown repeat mode.")
        };
    }

    private void ResetToIdle()
    {
        _programStepIndex = 0;
        _macroActionIndex = 0;
        _stepIteration = 0;
        _programIteration = 0;
        _actionIteration = 0;
        _programElapsedSeconds = 0;
        _stepElapsedSeconds = 0;
        _actionElapsedSeconds = 0;
        _currentMacroActions = Array.Empty<MacroAction>();
        _currentExecutionId = null;
        CurrentAction = null;
        State = ProgramRunnerState.Idle;
    }
}
