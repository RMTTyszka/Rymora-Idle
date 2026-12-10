using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Hero;

public sealed class HeroFactory(ProgressionConfig progression)
{
    /// <summary>
    /// The starting attributes of a hero: the initial points plus the race attribute points, then the points the player
    /// distributed. Like monsters, the initial points and race points never come to less than
    /// <see cref="AttributeLimits.MinimumPoints"/>; the race points are not limited by the distribution cap.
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
            var raceBonus = race?.AttributeBonuses.GetValueOrDefault(attribute) ?? 0;
            stat.AddPoints(Math.Max(AttributeLimits.MinimumPoints, progression.InitialAttributePoints + raceBonus));
            stat.AddPoints(distributed?[attribute] ?? 0);
        }

        return attributes;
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
