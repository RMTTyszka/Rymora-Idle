using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Hero;

public sealed class MonsterFactory(ProgressionConfig progression, IRandomSource random, SpiritPointsConfig? spiritPointsConfig = null,
    MonsterMagicLevelConfig? magicLevels = null, ItemLevelBonusRules? itemBonuses = null, CreatureLevelConfig? levelConfig = null,
    PowerCatalog? powers = null)
{
    /// <summary>
    /// Makes a monster of <paramref name="level"/>: the level gives its points and the level of its items. Once made, its level is
    /// worked out from its points like any creature's (<see cref="Creature.Level"/>), so its race and kind count.
    /// </summary>
    public Creature Create(MonsterTemplate template, int level, RollRange points, string? templateId = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(level);
        Validate(template, points);
        var attributes = RollStats(points, progression.AttributeValueDivisor, template.OwnAttributeBonuses);
        var skills = RollStats(points, progression.SkillValueDivisor, template.SkillBonuses);
        var monster = new Creature(template.Name, attributes, skills, StatBlock<PropertyType>.Create(0, 1),
            CreateEquipment(template, level), template.Life, archetypeId: template.Archetype.Id,
            spiritPointsConfig: spiritPointsConfig, itemBonuses: itemBonuses, innateBonuses: template.InnatePropertyBonuses, traits: template.OwnTraits, race: template.Race, templateId: templateId,
            rank: template.Rank, levelConfig: levelConfig);
        foreach (var powerId in template.PowerIds)
        {
            monster.Knowledge.LearnPower(powerId, powers ?? PowerCatalog.Default);
        }

        monster.SetCombatStrategy(template.Strategy);
        return monster;
    }

    private Equipment CreateEquipment(MonsterTemplate template, int level)
    {
        var magicLevel = magicLevels ?? MonsterMagicLevelConfig.Default;
        var equipment = template.Equipment.CreateMonsterEquipment(random, level, magicLevel);
        foreach (var pool in template.ExtraWeapons)
        {
            equipment.AddExtraMainHand(pool.CreateMonsterEquipment(random, level, magicLevel).MainHand!);
        }

        return equipment;
    }

    public void Validate(MonsterTemplate template, RollRange points)
    {
        points.Validate();
        if (points.Min < 0)
        {
            throw new ArgumentException("Monster base points must be non-negative.", nameof(points));
        }

        if (!template.Equipment.HasMainHand)
        {
            throw new InvalidOperationException($"Monster {template.Name} requires at least one main-hand weapon.");
        }

        if (!float.IsFinite(progression.AttributeValueDivisor) || progression.AttributeValueDivisor <= 0
            || !float.IsFinite(progression.SkillValueDivisor) || progression.SkillValueDivisor <= 0)
        {
            throw new InvalidOperationException("Monster stat divisors must be positive and finite.");
        }

        ValidateBonuses(template.Name, points, progression.AttributeValueDivisor, template.AttributeBonuses);
        ValidateBonuses(template.Name, points, progression.SkillValueDivisor, template.SkillBonuses);

        var vitalityBonus = template.AttributeBonuses.GetValueOrDefault(AttributeType.Vitality);
        var lowLife = template.Life.BaseLife
            + AttributePoints(points.Min, vitalityBonus) / progression.AttributeValueDivisor * template.Life.VitalityLifeMultiplier;
        var highLife = template.Life.BaseLife
            + AttributePoints(points.Max, vitalityBonus) / progression.AttributeValueDivisor * template.Life.VitalityLifeMultiplier;
        if (!float.IsFinite(lowLife) || !float.IsFinite(highLife) || Math.Min(lowLife, highLife) <= 0)
        {
            throw new InvalidOperationException($"Monster {template.Name} can generate invalid maximum life.");
        }
    }

    private static void ValidateBonuses<TStat>(string name, RollRange points, float divisor, IReadOnlyDictionary<TStat, float> bonuses)
        where TStat : struct, Enum
    {
        foreach (var (stat, bonus) in bonuses)
        {
            if (!float.IsFinite((points.Min + bonus) / divisor) || !float.IsFinite((points.Max + bonus) / divisor))
            {
                throw new InvalidOperationException($"Monster {name} can generate invalid points for {stat}.");
            }
        }
    }

    private static float AttributePoints(float roll, float bonus) => Math.Max(AttributeLimits.MinimumPoints, roll + bonus);

    /// <summary>The monster's own points: the roll plus its kind's bonuses. Its race is read by the creature, which also applies the attribute minimum.</summary>
    private StatBlock<TStat> RollStats<TStat>(RollRange points, float divisor, IReadOnlyDictionary<TStat, float> bonuses)
        where TStat : struct, Enum
    {
        var stats = StatBlock<TStat>.Create(0, divisor);
        foreach (var key in Enum.GetValues<TStat>())
        {
            var roll = points.Min == points.Max ? points.Min : random.NextInclusive(points.Min, points.Max);
            stats[key].AddPoints(roll + bonuses.GetValueOrDefault(key));
        }

        return stats;
    }
}
