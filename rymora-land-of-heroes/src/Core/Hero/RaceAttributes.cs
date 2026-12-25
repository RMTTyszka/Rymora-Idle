using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>
/// A creature's attributes read the attribute points of its race every time they are asked for, so the race is never copied
/// into the points the creature keeps and saves (Ramiro, 2026-12-15). Heroes, monsters and animals alike.
/// </summary>
public static class RaceAttributes
{
    public static void Follow(StatBlock<AttributeType> attributes, Race? race)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        if (race is null)
        {
            return;
        }

        foreach (var (attribute, stat) in attributes.All)
        {
            stat.FollowBonus(() => race.AttributeBonuses.GetValueOrDefault(attribute));
        }
    }
}
