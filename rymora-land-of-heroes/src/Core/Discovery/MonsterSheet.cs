using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Loot;

namespace RymoraLandOfHeroes.Core.Discovery;

/// <summary>
/// One part of a <see cref="MonsterSheet"/>: what it shows once the progress reaches <see cref="Threshold"/>. Until then
/// <see cref="Value"/> is null and the part says nothing about the monster.
/// </summary>
public sealed record SheetPart<T>(BestiaryTier Tier, int Threshold, T? Value) where T : class
{
    public bool IsRevealed => Value is not null;
}

/// <summary>Everything the sheet shows beyond attributes, skills and weaknesses; revealed together.</summary>
public sealed record MonsterDetails(
    int Level,
    float MaxLife,
    int MaxSpiritPoints,
    IReadOnlyList<string> Equipment,
    IReadOnlyList<string> Powers,
    IReadOnlyList<string> InnateEffects,
    IReadOnlyDictionary<PropertyType, float> PropertyBonuses,
    IReadOnlyList<ItemDrop> Drops);

/// <summary>
/// What the player knows about one monster: its name always, and the rest as far as the bestiary progress goes
/// (<see cref="BestiaryTier"/>). A part that is not revealed carries no data.
/// </summary>
public sealed record MonsterSheet(
    string Name,
    long Progress,
    SheetPart<IReadOnlyDictionary<AttributeType, float>> Attributes,
    SheetPart<IReadOnlyDictionary<SkillType, float>> Skills,
    SheetPart<IReadOnlyList<DamageReaction>> Weaknesses,
    SheetPart<MonsterDetails> Details)
{
    /// <summary>The progress at which the next part is revealed, or null when everything is.</summary>
    public int? NextThreshold => new[] { Attributes.IsRevealed ? null : (int?)Attributes.Threshold, Skills.IsRevealed ? null : (int?)Skills.Threshold,
        Weaknesses.IsRevealed ? null : (int?)Weaknesses.Threshold, Details.IsRevealed ? null : (int?)Details.Threshold }
        .Where(threshold => threshold is not null).Min();
}
