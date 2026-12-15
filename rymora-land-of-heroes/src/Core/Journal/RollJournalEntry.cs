using RymoraLandOfHeroes.Core.Common;

namespace RymoraLandOfHeroes.Core.Journal;

/// <summary>Who rolled: a hero of the party or a creature it faces.</summary>
public enum RollActorSide
{
    Hero,
    Monster
}

/// <summary>Where and when the party was when it rolled.</summary>
/// <param name="PartyId">The party the roll belongs to.</param>
/// <param name="PlayTimeSeconds">Play time of the game when the roll was made.</param>
/// <param name="X">Hex column of the party.</param>
/// <param name="Y">Hex row of the party.</param>
/// <param name="ZoneLevel">Level of the zone the party stood in, if it stood in one.</param>
/// <param name="EncounterId">The encounter being fought, if the roll was made in combat.</param>
/// <param name="ActorSide">Whether the roller was a hero of the party, if the roll had a roller.</param>
public sealed record RollJournalContext(
    string PartyId,
    double PlayTimeSeconds,
    int X,
    int Y,
    int? ZoneLevel,
    string? EncounterId,
    RollActorSide? ActorSide);

/// <summary>
/// One line of the roll journal: a roll with every input of its total, its difficulty or chance, and the levels it is linked to.
/// </summary>
/// <remarks>
/// For a test, <see cref="Total"/> is the die plus every input, <see cref="Threshold"/> is what it had to beat (an opposing
/// total or a difficulty) and <see cref="Margin"/> is their difference. For a chance, <see cref="Threshold"/> is the highest die
/// that succeeds. The field meanings are in <c>docs/balance/roll-journal.md</c>.
/// </remarks>
public sealed record RollJournalEntry(
    DateTime Utc,
    double PlayTimeSeconds,
    RollKind Kind,
    string PartyId,
    int X,
    int Y,
    int? ZoneLevel,
    string? EncounterId,
    string? Actor,
    RollActorSide? ActorSide,
    float? ActorLevel,
    float? ActorPoints,
    string? Target,
    float? TargetLevel,
    string? Subject,
    string? Skill,
    string? Attribute,
    int Die,
    int DieMin,
    int DieMax,
    float? Total,
    float? Threshold,
    float? Margin,
    bool? Success,
    IReadOnlyDictionary<string, float>? Terms,
    long Sequence = 0,
    string Session = "")
{
    public static RollJournalEntry From(RollResult roll, RollJournalContext context, DateTime utc) => new(
        utc, context.PlayTimeSeconds, roll.Kind, context.PartyId, context.X, context.Y, context.ZoneLevel, context.EncounterId,
        roll.Actor, context.ActorSide, roll.Detail?.ActorLevel, roll.Detail?.ActorPoints,
        roll.Target, roll.Detail?.TargetLevel, roll.Subject, roll.Detail?.Skill, roll.Detail?.Attribute,
        roll.Value, roll.Min, roll.Max, roll.Total, roll.Threshold,
        roll.Total is { } total && roll.Threshold is { } threshold ? total - threshold : null,
        roll.Success, roll.Detail?.Terms);
}
