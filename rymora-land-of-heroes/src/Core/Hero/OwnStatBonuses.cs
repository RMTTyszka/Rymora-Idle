using System.Collections.Frozen;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>
/// The attribute and skill points a creature has of its own kind (a monster's archetype and record), apart from its race. The
/// creature reads them at every query on top of its own points, like the race, so they are never copied into the points it
/// keeps and saves (Ramiro, 2026-12-15).
/// </summary>
public sealed record OwnStatBonuses(IReadOnlyDictionary<AttributeType, float> Attributes, IReadOnlyDictionary<SkillType, float> Skills)
{
    public static OwnStatBonuses None { get; } =
        new(FrozenDictionary<AttributeType, float>.Empty, FrozenDictionary<SkillType, float>.Empty);

    public static OwnStatBonuses Of(IReadOnlyDictionary<AttributeType, float>? attributes, IReadOnlyDictionary<SkillType, float>? skills) =>
        attributes is not { Count: > 0 } && skills is not { Count: > 0 }
            ? None
            : new((attributes ?? FrozenDictionary<AttributeType, float>.Empty).ToFrozenDictionary(),
                (skills ?? FrozenDictionary<SkillType, float>.Empty).ToFrozenDictionary());
}
