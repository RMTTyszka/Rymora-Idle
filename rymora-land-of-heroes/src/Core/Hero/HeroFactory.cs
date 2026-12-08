using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Hero;

public sealed class HeroFactory(ProgressionConfig progression)
{
    /// <summary>
    /// The starting attributes of a hero: the initial points plus the race attribute points.
    /// Like monsters, a hero attribute never starts below <see cref="AttributeLimits.MinimumPoints"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The race is not a hero race.</exception>
    public StatBlock<AttributeType> CreateAttributes(Race? race)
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
        }

        return attributes;
    }
}
