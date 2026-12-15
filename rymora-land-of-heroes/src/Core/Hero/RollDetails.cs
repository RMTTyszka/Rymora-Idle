using RymoraLandOfHeroes.Core.Common;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>Builds the <see cref="RollDetail"/> of the rolls a creature makes.</summary>
internal static class RollDetails
{
    /// <summary>The detail of a roll made by <paramref name="actor"/> against something of <paramref name="targetLevel"/>.</summary>
    internal static RollDetail Of(Creature actor, float? targetLevel, SkillType? skill = null, AttributeType? attribute = null,
        IReadOnlyDictionary<string, float>? terms = null) =>
        new(actor.Level, actor.Attributes.TotalPoints + actor.Skills.TotalPoints, targetLevel, skill?.ToString(), attribute?.ToString(), terms);

    /// <summary>The same roll made by <paramref name="actor"/> on <paramref name="subject"/>, such as a stat the actor may gain.</summary>
    internal static RollResult MadeBy(this RollResult roll, Creature actor, string subject) =>
        roll with
        {
            Actor = actor.Name,
            Subject = subject,
            Detail = Of(actor, roll.Detail?.TargetLevel, terms: roll.Detail?.Terms)
        };
}
