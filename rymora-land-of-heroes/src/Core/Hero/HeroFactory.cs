using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Hero;

public sealed class HeroFactory(ProgressionConfig progression)
{
    /// <summary>
    /// The starting attributes of a hero: the initial points plus the points the player distributed. The attribute points of
    /// the race are not in them: the hero reads them from its race every time (<see cref="Creature.Race"/>). Unlike monsters,
    /// heroes have no minimum (<see cref="AttributeLimits.MinimumPoints"/>), so an attribute can be 0.
    /// </summary>
    /// <exception cref="InvalidOperationException">The race is not a hero race.</exception>
    public StatBlock<AttributeType> CreateAttributes(Race? race, PointAllocation<AttributeType>? distributed = null)
    {
        if (race is { IsHeroRace: false })
        {
            throw new InvalidOperationException($"Race {race.Name} is not a hero race.");
        }

        var attributes = StatBlock<AttributeType>.Create(0, progression.AttributeValueDivisor);
        foreach (var (attribute, stat) in attributes.All)
        {
            stat.AddPoints(progression.InitialAttributePoints);
            stat.AddPoints(distributed?[attribute] ?? 0);
        }

        FollowRace(attributes, race);
        return attributes;
    }

    /// <summary>
    /// Makes the attributes of a hero read the attribute points of its race every time they are asked for, so the race is
    /// never copied into the points the hero keeps and saves (Ramiro, 2026-12-15).
    /// </summary>
    public static void FollowRace(StatBlock<AttributeType> attributes, Race? race)
    {
        if (race is null)
        {
            return;
        }

        foreach (var (attribute, stat) in attributes.All)
        {
            stat.FollowBonus(() => race.AttributeBonuses.GetValueOrDefault(attribute));
        }
    }

    /// <summary>The starting skills of a hero: the initial points plus the points the player distributed.</summary>
    public StatBlock<SkillType> CreateSkills(PointAllocation<SkillType>? distributed = null)
    {
        var skills = StatBlock<SkillType>.Create(progression.InitialSkillPoints, progression.SkillValueDivisor);
        foreach (var (skill, stat) in skills.All)
        {
            stat.AddPoints(distributed?[skill] ?? 0);
        }

        return skills;
    }
}
