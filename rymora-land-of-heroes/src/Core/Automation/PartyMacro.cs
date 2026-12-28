using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Automation;

public sealed class PartyMacro
{
    private readonly List<MacroAction> _actions = new();

    public PartyMacro(string id, string name, IEnumerable<MacroAction>? actions = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Id = id;
        Name = name;
        if (actions is not null)
        {
            foreach (var action in actions)
            {
                AddAction(action);
            }
        }
    }

    public string Id { get; }
    public string Name { get; private set; }
    public IReadOnlyList<MacroAction> Actions => _actions;

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    public void AddAction(MacroAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (_actions.Any(existing => existing.Id == action.Id))
        {
            throw new InvalidOperationException($"Macro action already exists: {action.Id}.");
        }

        _actions.Add(action);
    }

    public void RemoveAction(string actionId)
    {
        _actions.Remove(GetAction(actionId));
    }

    public void MoveAction(string actionId, int newIndex)
    {
        if (newIndex < 0 || newIndex >= _actions.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(newIndex), "Action index is outside the Macro action list.");
        }

        var action = GetAction(actionId);
        _actions.Remove(action);
        _actions.Insert(newIndex, action);
    }

    /// <summary>Changes what an action does, such as where it travels to, keeping how it repeats.</summary>
    public void SetActionStep(string actionId, PartyPlanStep step) =>
        Replace(actionId, action => new MacroAction(action.Id, step, action.Repeat));

    public void SetActionRepeat(string actionId, RepeatPolicy repeat) =>
        Replace(actionId, action => new MacroAction(action.Id, action.Step, repeat));

    private void Replace(string actionId, Func<MacroAction, MacroAction> change)
    {
        var action = GetAction(actionId);
        _actions[_actions.IndexOf(action)] = change(action);
    }

    private MacroAction GetAction(string actionId) => _actions.FirstOrDefault(action => action.Id == actionId)
        ?? throw new InvalidOperationException($"Macro action not found: {actionId}.");
}
