namespace RymoraLandOfHeroes.Core.Common;

/// <summary>
/// What a <see cref="RollResult"/> carries for balance analysis and not for the player: the levels it links to and every
/// input that made its total. The history and the saves never keep it.
/// </summary>
/// <param name="ActorLevel">Level of the creature that rolled. A hero's is not calculated yet.</param>
/// <param name="ActorPoints">Every attribute and skill point of the creature that rolled.</param>
/// <param name="TargetLevel">Level the roll was made against: the opposing creature, the material or the zone.</param>
/// <param name="Skill">The skill the roll used, when it used one.</param>
/// <param name="Attribute">The attribute the roll used, when it used one.</param>
/// <param name="Terms">Each input that went into the roll, by name, such as <c>skillPoints</c>. Names starting with
/// <c>opponent.</c> belong to the side the actor rolled against.</param>
public sealed record RollDetail(
    float? ActorLevel = null,
    float? ActorPoints = null,
    float? TargetLevel = null,
    string? Skill = null,
    string? Attribute = null,
    IReadOnlyDictionary<string, float>? Terms = null)
{
    public const string OpponentPrefix = "opponent.";

    /// <summary>Builds the terms of a roll from name and value pairs, in the order given. A name given twice adds up.</summary>
    public static IReadOnlyDictionary<string, float> TermsOf(params (string Name, float Value)[] terms) =>
        terms.GroupBy(term => term.Name).ToDictionary(group => group.Key, group => group.Sum(term => term.Value));
}
