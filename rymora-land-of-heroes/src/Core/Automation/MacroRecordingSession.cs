using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Automation;

/// <summary>The steps of a macro while the player records them by doing them.</summary>
public sealed class MacroRecordingSession
{
    private readonly List<MacroAction> _actions = new();
    private int _nextActionNumber;

    public MacroRecordingSession(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Id = id;
    }

    public MacroRecordingSession(string id, IEnumerable<MacroAction> actions, int nextActionNumber)
        : this(id)
    {
        if (nextActionNumber < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(nextActionNumber), "Next action number cannot be negative.");
        }

        _actions.AddRange(actions);
        _nextActionNumber = nextActionNumber;
    }

    public string Id { get; }
    public int NextActionNumber => _nextActionNumber;
    public IReadOnlyList<MacroAction> Actions => _actions;

    /// <summary>Records a step that belongs to no place, such as a travel or the use of an item.</summary>
    public void Record(PartyPlanStep step, RepeatPolicy? repeat = null)
    {
        var action = new MacroAction($"{Id}-{step.Action.ToString().ToLowerInvariant()}-{_nextActionNumber + 1}", step, repeat);
        _nextActionNumber++;
        _actions.Add(action);
    }

    /// <summary>Records a step done at <paramref name="position"/>, after the travel there when the macro is not there yet.</summary>
    internal void RecordAt(TilePosition position, PartyPlanStep step, RepeatPolicy? repeat = null)
    {
        if (_actions.LastOrDefault(action => action.Step.Action == PartyPlanAction.Travel)?.Step.Destination != position)
        {
            Record(new PartyPlanStep(PartyPlanAction.Travel, position));
        }

        Record(step, repeat);
    }

    /// <summary>Records <paramref name="cycles"/> of a step, joining them to the ones of the same step just recorded.</summary>
    internal void RecordCycles(TilePosition position, PartyPlanStep step, int cycles) =>
        RecordMore(position, step, last => RepeatPolicy.Count((last?.RepeatCount ?? 0) + cycles));

    /// <summary>Records <paramref name="seconds"/> of a step, joining them to the ones of the same step just recorded.</summary>
    internal void RecordSeconds(TilePosition position, PartyPlanStep step, int seconds) =>
        RecordMore(position, step, last => RepeatPolicy.Duration((last?.Seconds ?? 0) + seconds));

    private void RecordMore(TilePosition position, PartyPlanStep step, Func<RepeatPolicy?, RepeatPolicy> add)
    {
        var action = new MacroAction(Id, step);
        if (_actions.LastOrDefault() is { } last && last.Step == action.Step)
        {
            _actions[^1] = new MacroAction(last.Id, last.Step, add(last.Repeat));
            return;
        }

        RecordAt(position, step, add(null));
    }

    public PartyMacro Save(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new PartyMacro(Id, name, _actions.ToArray());
    }
}
