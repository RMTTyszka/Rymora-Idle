using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Training;

namespace RymoraLandOfHeroes.Core.Party;

public enum PartyActionType
{
    Travel,
    Mine,
    CutWood,
    Hunt,
    Explore,
    Train,
    Craft,
    Fish,
    GatherHerbs,
    Prospect,
    Rest,
    Tame,
    TrainAnimal,
    Gossip,
    Build,
    TendStable
}

public enum PartyActionEndType
{
    ByCount,
    ByItemQuantity,
    ByTime,
    UntilStopped
}

public enum TravelPurpose
{
    Outbound,
    ReturnToOrigin,
    ManualSpiritToChurch
}

public sealed record OutboundTravelProgress(float Duration, float Elapsed);

public sealed record PartyActionRequest(
    PartyActionType ActionType,
    PartyActionEndType EndType,
    float TimeToExecute,
    int? LimitCount = null,
    float? EndTime = null,
    string? ItemName = null,
    int? ItemLevel = null,
    float? ItemWeight = null,
    TilePosition? Destination = null,
    IReadOnlyList<TilePosition>? Path = null,
    string? AutomationActionId = null,
    bool IsDirectGathering = false,
    IReadOnlyList<float>? TravelStepTimes = null,
    string? RecordingId = null,
    TilePosition? TravelOrigin = null,
    TravelPurpose TravelPurpose = TravelPurpose.Outbound,
    OutboundTravelProgress? OutboundProgress = null,
    bool Cautious = false,
    string? ItemId = null,
    TrainingLesson? Lesson = null,
    CraftingOrder? Crafting = null,
    string? HeroId = null,
    bool Mounted = false)
{
    /// <summary>The skill or attribute a Train animal action works on, kept in <see cref="ItemId"/>.</summary>
    public string? AnimalFocusId => ItemId;

    public float TravelDuration => TravelStepTimes?.Sum() ?? (Path?.Count ?? 0) * TimeToExecute;
}

public sealed class PartyActionState
{
    private const float TimerTolerance = 0.000001f;

    public PartyActionState(PartyActionRequest request)
    {
        Request = request;
        Exploration = request.ActionType == PartyActionType.Explore ? new ExplorationProgress() : null;
    }

    public static PartyActionState Restore(
        PartyActionRequest request,
        float currentTime,
        double passedTime,
        int executedCount,
        bool started, float? cautiousSpeed = null, int consecutiveFailures = 0, double encounterSecondsSinceReset = 0,
        ExplorationProgress? exploration = null, RestShelterCover? shelter = null)
    {
        if (!float.IsFinite(currentTime) || !double.IsFinite(passedTime) || currentTime < 0 || passedTime < 0 || executedCount < 0
            || consecutiveFailures < 0 || !double.IsFinite(encounterSecondsSinceReset) || encounterSecondsSinceReset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(currentTime), "Action state values cannot be negative.");
        }

        return new PartyActionState(request)
        {
            CurrentTime = currentTime,
            PassedTime = passedTime,
            ExecutedCount = executedCount,
            Started = started,
            CautiousSpeed = cautiousSpeed,
            ConsecutiveFailures = consecutiveFailures,
            EncounterSecondsSinceReset = encounterSecondsSinceReset,
            Exploration = request.ActionType == PartyActionType.Explore ? exploration ?? new ExplorationProgress() : null,
            Shelter = request.ActionType == PartyActionType.Rest ? shelter : null
        };
    }

    public PartyActionRequest Request { get; }
    public float CurrentTime { get; private set; }
    public double PassedTime { get; private set; }
    public int ExecutedCount { get; private set; }

    /// <summary>
    /// Seconds an Explore, or a Rest under a shelter, has gone without an encounter: the time that raises its chance, as an
    /// Explore's.
    /// </summary>
    internal double EncounterSecondsSinceReset { get; private set; }

    /// <summary>The shelter a Rest outside a Safe place runs under; null for a Rest at a Safe place and for every other action.</summary>
    public RestShelterCover? Shelter { get; internal set; }

    /// <summary>The level and boss countdown of an Explore run; empty for every other action.</summary>
    public ExplorationProgress? Exploration { get; private init; }
    public bool Started { get; private set; }
    public float? CautiousSpeed { get; private set; }

    /// <summary>
    /// The material the current cycle of a gathering action will collect when the tile decides it. Chosen as the cycle
    /// starts so it can be shown while the cycle fills; it is not saved and is chosen again after loading.
    /// </summary>
    public MaterialItem? CurrentMaterial { get; set; }

    /// <summary>How many attempts at the current item failed in a row.</summary>
    public int ConsecutiveFailures { get; private set; }
    public void SetCautiousSpeed(float speed) => CautiousSpeed = speed;
    public float CurrentDuration => Request.TravelStepTimes is { } steps && ExecutedCount < steps.Count
        ? steps[ExecutedCount]
        : Request.TimeToExecute;
    public bool IsReadyToExecute => Request.IsDirectGathering || Request.TravelStepTimes is not null || Request.ActionType == PartyActionType.Explore
        ? CurrentTime >= CurrentDuration * (1 - TimerTolerance)
        : CurrentTime >= CurrentDuration;

    public void MarkStarted()
    {
        Started = true;
    }

    public void AddProgress(float deltaTime, float performance = 1)
    {
        if (deltaTime < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaTime), "Delta time cannot be negative.");
        }

        if (performance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(performance), "Performance cannot be negative.");
        }

        CurrentTime += deltaTime * performance;
        PassedTime += deltaTime;
    }

    /// <summary>Advances an action that repeats a fixed cycle for as long as it runs: the current time is the time into the cycle.</summary>
    internal void AdvanceFixedCycles(float deltaTime)
    {
        var duration = Request.TimeToExecute;
        PassedTime += deltaTime;
        var tolerance = FixedCycleTolerance(duration);
        CurrentTime = (float)Math.Max(0, (PassedTime + tolerance) % duration - tolerance);
    }

    private static double FixedCycleTolerance(float duration) => Math.Min(1, duration) * (double)TimerTolerance;

    /// <summary>Ends the current cycle and counts <paramref name="count"/> toward the action's limit.</summary>
    public void MarkExecuted(int count = 1)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Executed count cannot be negative.");
        }

        CurrentTime = Request.IsDirectGathering ? Math.Max(0, CurrentTime - Request.TimeToExecute) : 0;
        ExecutedCount += count;
        CautiousSpeed = null;
        CurrentMaterial = null;
    }

    /// <summary>Starts the current cycle over without counting it, as when a crafting attempt fails.</summary>
    public void RestartCycle() => CurrentTime = 0;

    public void RecordFailure() => ConsecutiveFailures++;

    public void ClearFailures() => ConsecutiveFailures = 0;

    internal void CompleteExplorationCycle()
    {
        EncounterSecondsSinceReset += CurrentDuration;
        MarkExecuted();
    }

    internal void ResetExplorationCycles()
    {
        ExecutedCount = 0;
        ResetEncounterSeconds();
    }

    internal void AddEncounterSeconds(double seconds) => EncounterSecondsSinceReset += seconds;

    internal void ResetEncounterSeconds() => EncounterSecondsSinceReset = 0;

    public bool IsComplete(int currentItemQuantity = 0)
    {
        return Request.EndType switch
        {
            PartyActionEndType.ByCount => Request.LimitCount is not null && ExecutedCount >= Request.LimitCount.Value,
            PartyActionEndType.ByItemQuantity => Request.LimitCount is not null && currentItemQuantity >= Request.LimitCount.Value,
            PartyActionEndType.ByTime => Request.EndTime is not null && PassedTime >= Request.EndTime.Value,
            PartyActionEndType.UntilStopped => false,
            _ => false
        };
    }
}

public sealed class PartyActionQueue
{
    private readonly Queue<PartyActionRequest> _pending = new();

    public PartyActionState? Current { get; private set; }
    public PartyActionRequest? CurrentOrNextRequest => Current?.Request
        ?? (_pending.TryPeek(out var pending) ? pending : null);
    public IReadOnlyList<PartyActionRequest> PendingRequests => _pending.ToArray();
    public int PendingCount => _pending.Count;
    public bool IsIdle => Current is null && _pending.Count == 0;

    public void Enqueue(PartyActionRequest request)
    {
        _pending.Enqueue(request);
    }

    public PartyActionState? StartNextIfIdle()
    {
        if (Current is not null || _pending.Count == 0)
        {
            return Current;
        }

        Current = new PartyActionState(_pending.Dequeue());
        Current.MarkStarted();
        return Current;
    }

    /// <summary>Ends the current action whatever its end rule says, as when taming or training has nothing left to do.</summary>
    internal PartyActionState? CompleteCurrent()
    {
        var completed = Current;
        Current = null;
        return completed;
    }

    public PartyActionState? CompleteCurrentIfFinished(int currentItemQuantity = 0)
    {
        if (Current?.IsComplete(currentItemQuantity) != true)
        {
            return null;
        }

        var completed = Current;
        Current = null;
        return completed;
    }

    public void Clear()
    {
        _pending.Clear();
        Current = null;
    }

    public void Restore(PartyActionState? current, IEnumerable<PartyActionRequest> pending)
    {
        _pending.Clear();
        Current = current;
        foreach (var request in pending)
        {
            _pending.Enqueue(request);
        }
    }
}
