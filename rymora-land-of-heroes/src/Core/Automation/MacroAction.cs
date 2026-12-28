using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Automation;

/// <summary>
/// One action of a macro: the same step a plan has and how the macro repeats it. The repetition takes the place of the step's
/// amount: how many cycles an action that runs in cycles does, or how long one that runs for a time lasts.
/// </summary>
public sealed record MacroAction
{
    private static readonly IReadOnlyList<RepeatMode> AllModes = Enum.GetValues<RepeatMode>();
    private static readonly IReadOnlyList<RepeatMode> TimeModes = [RepeatMode.Duration, RepeatMode.Forever];
    private static readonly IReadOnlyList<RepeatMode> SingleMode = [RepeatMode.Once];

    public MacroAction(string id, PartyPlanStep step, RepeatPolicy? repeat = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(step);
        if (!step.IsValid())
        {
            throw new ArgumentException($"Invalid {step.Action} step.", nameof(step));
        }

        Id = id;
        Step = step.RunsInCycles ? step with { Amount = 1 } : step.RunsForTime ? step with { Amount = 0 } : step;
        Repeat = repeat ?? (step.RunsForTime ? RepeatPolicy.Forever : RepeatPolicy.Once);
        if (!RepeatModes.Contains(Repeat.Mode))
        {
            throw new ArgumentException($"A {step.Action} step cannot repeat by {Repeat.Mode}.", nameof(repeat));
        }
    }

    public string Id { get; }
    public PartyPlanStep Step { get; }
    public RepeatPolicy Repeat { get; }

    /// <summary>The ways this action can repeat; a single one means there is nothing to choose.</summary>
    public IReadOnlyList<RepeatMode> RepeatModes => Step.RunsInCycles ? AllModes : Step.RunsForTime ? TimeModes : SingleMode;

    /// <summary>The step to run now that the action already ran for <paramref name="elapsedSeconds"/>: one cycle, or the time left.</summary>
    public PartyPlanStep NextRun(double elapsedSeconds) => Step.RunsForTime && Repeat.Seconds is { } seconds
        ? Step with { Amount = Math.Max(1, (int)Math.Ceiling(seconds - elapsedSeconds)) }
        : Step;
}
