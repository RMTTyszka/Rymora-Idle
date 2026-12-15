using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Loot;

namespace RymoraLandOfHeroes.Core.Discovery;

/// <summary>Builds the sheet of a monster, revealing each part once the bestiary progress reaches the threshold of its tier.</summary>
public sealed class MonsterSheetBuilder(BestiaryConfig config, PowerCatalog powers)
{
    public MonsterSheet Build(Creature monster, long progress, IReadOnlyList<ItemDrop> drops)
    {
        ArgumentNullException.ThrowIfNull(monster);
        ArgumentNullException.ThrowIfNull(drops);
        return new MonsterSheet(
            monster.Name,
            progress,
            Part(BestiaryTier.Attributes, progress, () => Points(monster.Attributes)),
            Part(BestiaryTier.Skills, progress, () => Points(monster.Skills)),
            Part<IReadOnlyList<DamageReaction>>(BestiaryTier.Weaknesses, progress, () => monster.Traits.DamageReactions),
            Part(BestiaryTier.Everything, progress, () => Details(monster.Knowledge.PowerIds, monster.Traits, monster.InnateBonuses, drops,
                new MonsterInstanceDetails(monster.MaxLife, monster.MaxSpiritPoints, [.. monster.Equipment.Items.Select(item => item.Value.Name)]))));
    }

    /// <summary>The sheet of a kind of monster: its attribute and skill bonuses and the rest that does not depend on the level it is met at.</summary>
    public MonsterSheet BuildKind(MonsterTemplate template, long progress)
    {
        ArgumentNullException.ThrowIfNull(template);
        return new MonsterSheet(
            template.Name,
            progress,
            Part(BestiaryTier.Attributes, progress, () => template.AttributeBonuses),
            Part(BestiaryTier.Skills, progress, () => template.SkillBonuses),
            Part<IReadOnlyList<DamageReaction>>(BestiaryTier.Weaknesses, progress, () => template.Traits.DamageReactions),
            Part(BestiaryTier.Everything, progress, () => Details(template.PowerIds, template.Traits, template.PropertyBonuses, template.Drops, null)),
            IsKind: true);
    }

    private SheetPart<T> Part<T>(BestiaryTier tier, long progress, Func<T> read) where T : class
    {
        var threshold = config.GetThreshold(tier);
        return new SheetPart<T>(tier, threshold, progress >= threshold ? read() : null);
    }

    private static IReadOnlyDictionary<TStat, float> Points<TStat>(StatBlock<TStat> stats) where TStat : struct, Enum =>
        Enum.GetValues<TStat>().Select(stat => (stat, points: stats[stat].Points)).Where(entry => entry.points != 0)
            .ToDictionary(entry => entry.stat, entry => entry.points);

    private MonsterDetails Details(IEnumerable<string> powerIds, CreatureTraits traits, IReadOnlyDictionary<PropertyType, float> propertyBonuses,
        IReadOnlyList<ItemDrop> drops, MonsterInstanceDetails? instance) => new(
        [.. powerIds.Select(id => powers.Find(id)?.Name ?? id)],
        [.. traits.InnateEffects.Select(effect => effect.Name)],
        propertyBonuses,
        drops,
        instance);
}
