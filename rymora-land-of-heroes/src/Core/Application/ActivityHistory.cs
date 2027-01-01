using RymoraLandOfHeroes.Core.Content;
using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.Common;

namespace RymoraLandOfHeroes.Core.Application;

[JsonConverter(typeof(JsonStringEnumConverter<ActivityEventKind>))]
public enum ActivityEventKind
{
    TravelStarted,
    TravelArrived,
    TravelCanceled,
    TravelReturning,
    TravelReturned,
    SpiritTravelStarted,
    SpiritArrived,
    MiningStarted,
    WoodcuttingStarted,
    HuntingStarted,
    FishingStarted,
    HerbGatheringStarted,
    ProspectingStarted,
    ItemGathered,
    ItemSold,
    ActivityStopped,
    CombatStarted,
    CombatRetreated,
    CombatWon,
    HeroDefeated,
    HeroRevived,
    ProgramStarted,
    ProgramResumed,
    ProgramPaused,
    ProgramEnded,
    ProgramFailed,
    CollectionFailed,
    Roll,
    HeroJoinedParty,
    HeroLeftParty,
    PartyLeaderChanged,
    ExplorationStarted,
    TrainingStarted,
    TrainingCompleted,
    CraftingStarted,
    ItemCrafted,
    CraftingFailed,
    CraftingMaterialLost,
    InventoryFull,
    ItemLooted,
    LootLeftOnGround,
    ItemDiscarded,
    SkillIncreased,
    AttributeIncreased,
    BossAppeared,
    PlaceLevelReached,
    Gossip,
    ItemUsed,
    HeroKilledByEffect,
    AnimalTamed,
    AnimalTamingFailed,
    AnimalTrained,
    AnimalReleased,
    AnimalDied,
    AnimalRanAway,
    HouseStarted,
    HouseBuilt,
    ItemStored,
    ItemTaken,
    ItemPlacedInSite,
    AnimalKept,
    AnimalTaken,
    HousePermitBought,
    WorkstationStarted,
    WorkstationInstalled,
    FurniturePlaced,
    FurnitureTaken,
    SeedPlanted,
    StableCollectionStarted
}

public sealed record ActivityHistoryEntry(
    double PlayTimeSeconds,
    string PartyId,
    ActivityEventKind Kind,
    TilePosition Position,
    string? Subject = null,
    int Quantity = 0,
    long Coins = 0,
    RollResult? Roll = null,
    long Sequence = 0,
    string? ActorName = null,
    IReadOnlyList<string>? HeroIds = null,
    string? Material = null,
    MaterialKind? MaterialKind = null,
    int? Level = null,
    float? Value = null);

public sealed class ActivityHistory
{
    public const int Capacity = 250;
    private const int CollectionWindowSeconds = 30;

    private readonly List<ActivityHistoryEntry> _entries = new();
    private readonly Queue<ActivityHistoryEntry> _rolls = new();

    public IEnumerable<ActivityHistoryEntry> Entries => _entries;
    public IEnumerable<ActivityHistoryEntry> EntriesWithRolls => _entries.Concat(_rolls)
        .OrderBy(entry => entry.PlayTimeSeconds)
        .ThenBy(entry => entry.Sequence);
    public bool AdvancedEnabled { get; private set; }
    public long Revision { get; private set; }

    internal void Add(ActivityHistoryEntry entry)
    {
        if (entry.Kind == ActivityEventKind.Roll)
        {
            if (!AdvancedEnabled)
            {
                return;
            }

            if (_rolls.Count == Capacity)
            {
                _rolls.Dequeue();
            }

            _rolls.Enqueue(entry with { Sequence = ++Revision });
            return;
        }

        if (entry.Kind is ActivityEventKind.ItemGathered or ActivityEventKind.CollectionFailed or ActivityEventKind.AnimalTamingFailed
            or ActivityEventKind.ItemCrafted or ActivityEventKind.CraftingFailed or ActivityEventKind.CraftingMaterialLost)
        {
            var previousIndex = _entries.FindLastIndex(previous => previous.PartyId == entry.PartyId
                && previous.Kind is not (ActivityEventKind.SkillIncreased or ActivityEventKind.AttributeIncreased));
            if (previousIndex >= 0)
            {
                var previous = _entries[previousIndex];
                if (previous.Kind == entry.Kind && previous.Position == entry.Position && previous.Subject == entry.Subject
                    && previous.Material == entry.Material && previous.MaterialKind == entry.MaterialKind && previous.Level == entry.Level
                    && Math.Floor(previous.PlayTimeSeconds / CollectionWindowSeconds)
                        == Math.Floor(entry.PlayTimeSeconds / CollectionWindowSeconds))
                {
                    entry = entry with { Quantity = previous.Quantity + entry.Quantity };
                    _entries.RemoveAt(previousIndex);
                }
            }
        }

        if (_entries.Count == Capacity)
        {
            _entries.RemoveAt(0);
        }

        _entries.Add(entry with { Sequence = ++Revision });
    }

    internal bool SetAdvancedEnabled(bool enabled)
    {
        if (AdvancedEnabled == enabled)
        {
            return false;
        }

        AdvancedEnabled = enabled;
        Revision++;
        return true;
    }

    internal void Restore(IReadOnlyList<ActivityHistoryEntry> entries)
    {
        _entries.Clear();
        _rolls.Clear();
        _entries.AddRange(entries.Where(entry => entry.Kind != ActivityEventKind.Roll).TakeLast(Capacity));
        foreach (var roll in entries.Where(entry => entry.Kind == ActivityEventKind.Roll).TakeLast(Capacity))
        {
            _rolls.Enqueue(roll);
        }

        Revision = Math.Max(Revision, entries.Count == 0 ? 0 : entries.Max(entry => entry.Sequence)) + 1;
    }
}
