using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Automation;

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

    public void RecordMove(TilePosition target, bool useTerrainTiming = false, bool cautious = false)
    {
        _actions.Add(new MoveToMacroAction(NextActionId("move"), target, useTerrainTiming, cautious));
    }

    public void RecordLocalGather(MacroActionKind kind, MaterialItem? material, RepeatPolicy repeat, bool cautious = false, string? heroId = null) =>
        AddGather(kind, material?.Name, material?.Level, material?.Weight, material?.Id, repeat, cautious, heroId);

    private void AddGather(MacroActionKind kind, string? itemName, int? itemLevel, float? itemWeight, string? itemId, RepeatPolicy repeat,
        bool cautious, string? heroId)
    {
        var action = new GatherMacroAction($"{Id}-{ActionIdPrefix(kind)}-{_nextActionNumber + 1}", kind, itemName, itemLevel, itemWeight, repeat,
            cautious, itemId, heroId);
        _nextActionNumber++;
        _actions.Add(action);
    }

    public void RecordSell(string itemName, int itemLevel, string? itemId = null)
    {
        var action = new SellMacroAction($"{Id}-sell-{_nextActionNumber + 1}", itemName, itemLevel, itemId);
        _nextActionNumber++;
        _actions.Add(action);
    }

    internal void RecordItemUse(string heroId, string itemName, int itemLevel, string? itemId)
    {
        _nextActionNumber++;
        _actions.Add(new UseItemMacroAction($"{Id}-useitem-{_nextActionNumber}", heroId, itemName, itemLevel, itemId));
    }

    internal void RecordEmptyBackpack(IReadOnlyList<BackpackCondition> conditions)
    {
        _nextActionNumber++;
        _actions.Add(new EmptyBackpackMacroAction($"{Id}-emptybackpack-{_nextActionNumber}", conditions));
    }

    internal void RecordCollectionCycles(TilePosition position, MacroActionKind kind, MaterialItem? material, int cycles, bool cautious = false, string? heroId = null)
    {
        EnsureLocation(position);
        if (_actions[^1] is GatherMacroAction last && last.Kind == kind
            && last.ItemName == material?.Name && last.ItemId == material?.Id && last.ItemLevel == material?.Level && last.Cautious == cautious && last.HeroId == heroId
            && last.Repeat.RepeatCount is { } previousCycles)
        {
            last.SetRepeat(RepeatPolicy.Count(previousCycles + cycles));
            return;
        }

        RecordLocalGather(kind, material, cycles == 1 ? RepeatPolicy.Once : RepeatPolicy.Count(cycles), cautious, heroId);
    }

    /// <summary>
    /// Records <paramref name="cycles"/> of taming, or of training the skill or attribute <paramref name="focusId"/> (null when taming),
    /// joining them to the same action just recorded.
    /// </summary>
    internal void RecordAnimalCycles(TilePosition position, MacroActionKind kind, string? focusId, int cycles, bool cautious, string heroId)
    {
        EnsureLocation(position);
        if (_actions[^1] is GatherMacroAction last && last.Kind == kind && last.ItemId == focusId && last.Cautious == cautious
            && last.HeroId == heroId && last.Repeat.RepeatCount is { } previousCycles)
        {
            last.SetRepeat(RepeatPolicy.Count(previousCycles + cycles));
            return;
        }

        AddGather(kind, null, null, null, focusId, cycles == 1 ? RepeatPolicy.Once : RepeatPolicy.Count(cycles), cautious, heroId);
    }

    internal void RecordCompletedSale(TilePosition position, string itemName, int itemLevel, string? itemId = null)
    {
        EnsureLocation(position);
        RecordSell(itemName, itemLevel, itemId);
    }

    private static string ActionIdPrefix(MacroActionKind kind) => kind.ToString().ToLowerInvariant();

    private void EnsureLocation(TilePosition position)
    {
        if (_actions.OfType<MoveToMacroAction>().LastOrDefault()?.Destination != position)
        {
            RecordMove(position, useTerrainTiming: true);
        }
    }

    public void RecordGather(TilePosition target, MacroActionKind kind, string? itemName, int? itemLevel, float? itemWeight, string? itemId = null)
    {
        var nextActionNumber = _nextActionNumber;
        var move = new MoveToMacroAction($"{Id}-move-{nextActionNumber + 1}", target);
        var gather = new GatherMacroAction($"{Id}-{ActionIdPrefix(kind)}-{nextActionNumber + 2}", kind, itemName, itemLevel, itemWeight, RepeatPolicy.Once, itemId: itemId);

        _nextActionNumber = nextActionNumber + 2;
        _actions.Add(move);
        _actions.Add(gather);
    }

    public PartyMacro Save(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new PartyMacro(Id, name, _actions.ToArray());
    }

    private string NextActionId(string prefix)
    {
        _nextActionNumber++;
        return $"{Id}-{prefix}-{_nextActionNumber}";
    }
}
