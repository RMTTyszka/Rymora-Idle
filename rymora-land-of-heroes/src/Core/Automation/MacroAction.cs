using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Automation;

public enum MacroActionKind
{
    MoveTo,
    Mine,
    CutWood,
    Hunt,
    Sell,
    Fish,
    GatherHerbs,
    Prospect,
    EmptyBackpack,
    UseItem,
    Tame,
    TrainAnimal
}

public abstract class MacroAction
{
    protected MacroAction(string id, MacroActionKind kind)
    {
        Id = RequireId(id);
        Kind = kind;
    }

    public string Id { get; }
    public MacroActionKind Kind { get; }

    protected static string RequireId(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return id;
    }
}

public sealed class MoveToMacroAction : MacroAction
{
    public MoveToMacroAction(string id, TilePosition destination, bool useTerrainTiming = false, bool cautious = false)
        : base(id, MacroActionKind.MoveTo)
    {
        Destination = destination;
        UseTerrainTiming = useTerrainTiming;
        Cautious = cautious;
    }

    public TilePosition Destination { get; private set; }
    public bool UseTerrainTiming { get; }
    public bool Cautious { get; private set; }
    public void SetCautious(bool cautious) => Cautious = cautious;

    public void SetDestination(TilePosition destination)
    {
        Destination = destination;
    }
}

public sealed class SellMacroAction : MacroAction
{
    public SellMacroAction(string id, string itemName, int itemLevel, string? itemId = null) : base(id, MacroActionKind.Sell)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemName);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(itemLevel);
        ItemName = itemName;
        ItemLevel = itemLevel;
        ItemId = itemId;
    }

    public string ItemName { get; }
    public int ItemLevel { get; }
    public string? ItemId { get; }
}

/// <summary>
/// Throws away, from every hero of the group, the stacks that satisfy all of its conditions, except locked stacks and
/// worn equipment.
/// </summary>
public sealed class EmptyBackpackMacroAction : MacroAction
{
    public EmptyBackpackMacroAction(string id, IEnumerable<BackpackCondition> conditions) : base(id, MacroActionKind.EmptyBackpack)
    {
        Conditions = BackpackEmptying.Validate(conditions);
    }

    public IReadOnlyList<BackpackCondition> Conditions { get; }
}

/// <summary>One hero uses one unit of an item, such as an elixir. A step that names no hero is used by the leader.</summary>
public sealed class UseItemMacroAction : MacroAction
{
    public UseItemMacroAction(string id, string? heroId, string itemName, int itemLevel, string? itemId = null) : base(id, MacroActionKind.UseItem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemName);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(itemLevel);
        HeroId = heroId;
        ItemName = itemName;
        ItemLevel = itemLevel;
        ItemId = itemId;
    }

    public string? HeroId { get; }
    public string ItemName { get; }
    public int ItemLevel { get; }
    public string? ItemId { get; }
}

public sealed class GatherMacroAction : MacroAction
{
    public GatherMacroAction(string id, MacroActionKind kind, string? itemName, int? itemLevel, float? itemWeight, RepeatPolicy repeat, bool cautious = false, string? itemId = null, string? heroId = null)
        : base(RequireId(id), ValidateKind(kind))
    {
        if (itemName is not null || itemLevel is not null || itemWeight is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(itemName);
            if (itemLevel is null or <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(itemLevel), "Item level must be positive.");
            }

            if (itemWeight is null || !float.IsFinite(itemWeight.Value) || itemWeight < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(itemWeight), "Item weight cannot be negative.");
            }
        }

        ItemName = itemName;
        ItemLevel = itemLevel;
        ItemWeight = itemWeight;
        ItemId = itemId;
        HeroId = heroId;
        Repeat = repeat ?? throw new ArgumentNullException(nameof(repeat));
        Cautious = cautious;
    }

    public bool Cautious { get; private set; }
    public void SetCautious(bool cautious) => Cautious = cautious;
    public string? ItemName { get; }
    public int? ItemLevel { get; }
    public float? ItemWeight { get; }
    public string? ItemId { get; }

    /// <summary>The hero who gathers. Macros recorded before heroes were chosen have none and use the party leader.</summary>
    public string? HeroId { get; }
    public RepeatPolicy Repeat { get; private set; }

    public void SetRepeat(RepeatPolicy repeat)
    {
        Repeat = repeat ?? throw new ArgumentNullException(nameof(repeat));
    }

    private static MacroActionKind ValidateKind(MacroActionKind kind)
    {
        return GatheringAction.IsGathering(kind) || AnimalAction.Is(kind)
            ? kind
            : throw new ArgumentException("Gather action kind must gather materials or tame animals.", nameof(kind));
    }
}
