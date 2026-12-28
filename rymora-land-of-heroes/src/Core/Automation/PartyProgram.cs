namespace RymoraLandOfHeroes.Core.Automation;

public sealed class PartyProgram
{
    private readonly List<ProgramStep> _steps = new();
    private int _nextStepNumber;

    public IReadOnlyList<ProgramStep> Steps => _steps;
    public RepeatPolicy Repeat { get; private set; } = RepeatPolicy.Once;
    public int NextStepNumber => _nextStepNumber;

    public ProgramStep AddStep(string macroId, RepeatPolicy repeat)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(macroId);
        var step = new ProgramStep(NextStepId(), macroId, repeat);
        _steps.Add(step);
        return step;
    }

    public void RemoveStep(string stepId)
    {
        _steps.Remove(GetStep(stepId));
    }

    public void MoveStep(string stepId, int newIndex)
    {
        if (newIndex < 0 || newIndex >= _steps.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(newIndex), "Program step index is outside the Program step list.");
        }

        var step = GetStep(stepId);
        _steps.Remove(step);
        _steps.Insert(newIndex, step);
    }

    public void SetProgramRepeat(RepeatPolicy repeat)
    {
        Repeat = repeat ?? throw new ArgumentNullException(nameof(repeat));
    }

    public void SetStepRepeat(string stepId, RepeatPolicy repeat)
    {
        GetStep(stepId).SetRepeat(repeat);
    }

    public void Restore(RepeatPolicy repeat, IEnumerable<ProgramStep> steps, int nextStepNumber)
    {
        if (nextStepNumber < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(nextStepNumber), "Next step number cannot be negative.");
        }

        _steps.Clear();
        _steps.AddRange(steps);
        Repeat = repeat ?? throw new ArgumentNullException(nameof(repeat));
        _nextStepNumber = nextStepNumber;
    }

    private ProgramStep GetStep(string stepId) => _steps.FirstOrDefault(step => step.Id == stepId)
        ?? throw new InvalidOperationException($"Program step not found: {stepId}.");

    private string NextStepId()
    {
        _nextStepNumber++;
        return $"step-{_nextStepNumber}";
    }
}

public sealed class ProgramStep
{
    public ProgramStep(string id, string macroId, RepeatPolicy repeat)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(macroId);

        Id = id;
        MacroId = macroId;
        Repeat = repeat ?? throw new ArgumentNullException(nameof(repeat));
    }

    public string Id { get; }
    public string MacroId { get; }
    public RepeatPolicy Repeat { get; private set; }

    public void SetRepeat(RepeatPolicy repeat)
    {
        Repeat = repeat ?? throw new ArgumentNullException(nameof(repeat));
    }
}
