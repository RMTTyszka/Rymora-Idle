using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>
/// Makes attributes read the attribute points of a race every time they are asked for, before a creature holds them, such as
/// the hero the player is building. A creature reads its race the same way (<see cref="Creature"/>).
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
