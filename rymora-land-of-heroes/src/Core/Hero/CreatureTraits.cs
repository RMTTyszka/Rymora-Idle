using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Effects;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>
/// What a creature has by its race and its own kind, fixed when it is created: effects that are on it for the whole
/// combat, and how it answers each type of damage.
/// </summary>
public sealed record CreatureTraits
{
    public static CreatureTraits None { get; } = new();

    /// <summary>Effects that act on the creature through the whole combat and never leave it.</summary>
    public IReadOnlyList<EffectDefinition> InnateEffects { get; init; } = [];

    public IReadOnlyList<DamageReaction> DamageReactions { get; init; } = [];

    [JsonIgnore]
    public bool IsEmpty => InnateEffects.Count == 0 && DamageReactions.Count == 0;

    public bool IsValid() => InnateEffects.All(effect => effect is not null && effect.IsValid())
        && InnateEffects.Select(effect => effect.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == InnateEffects.Count
        && DamageReactions.All(reaction => reaction is not null && reaction.IsValid());

    /// <summary>The traits of a race plus the traits of a kind of creature of that race: the lists add up.</summary>
    public static CreatureTraits Combine(CreatureTraits? first, CreatureTraits? second) =>
        new()
        {
            InnateEffects = (first ?? None).InnateEffects.Concat((second ?? None).InnateEffects)
                .DistinctBy(effect => effect.Id, StringComparer.OrdinalIgnoreCase).ToArray(),
            DamageReactions = (first ?? None).DamageReactions.Concat((second ?? None).DamageReactions).ToArray()
        };
}
