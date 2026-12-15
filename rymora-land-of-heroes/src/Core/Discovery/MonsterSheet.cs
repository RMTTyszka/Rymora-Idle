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

/// <summary>What only a monster met in combat can show: its numbers depend on the level it was drawn at.</summary>
public sealed record MonsterInstanceDetails(float MaxLife, int MaxSpiritPoints, IReadOnlyList<string> Equipment);

/// <summary>Everything the sheet shows beyond attributes, skills and weaknesses; revealed together.</summary>
public sealed record MonsterDetails(
    IReadOnlyList<string> Powers,
    IReadOnlyList<string> InnateEffects,
    IReadOnlyDictionary<PropertyType, float> PropertyBonuses,
    IReadOnlyList<ItemDrop> Drops,
    MonsterInstanceDetails? Instance);

/// <summary>
/// What the player knows about one monster: its name always, and the rest as far as the bestiary progress goes
/// (<see cref="BestiaryTier"/>). A part that is not revealed carries no data. The sheet of a monster in combat shows its
/// points; the sheet of a monster kind seen from the Bestiary (<see cref="IsKind"/>) shows the attribute and skill
/// <i>bonuses</i> of the kind and no <see cref="MonsterDetails.Instance"/>, because points, life and equipment depend on
/// the monster's level.
/// </summary>
public sealed record MonsterSheet(
    string Name,
    long Progress,
    SheetPart<IReadOnlyDictionary<AttributeType, float>> Attributes,
    SheetPart<IReadOnlyDictionary<SkillType, float>> Skills,
    SheetPart<IReadOnlyList<DamageReaction>> Weaknesses,
    SheetPart<MonsterDetails> Details,
    bool IsKind = false)
{
    /// <summary>The progress at which the next part is revealed, or null when everything is.</summary>
    public int? NextThreshold
    {
        get
        {
            int?[] pending =
            [
                Attributes.IsRevealed ? null : Attributes.Threshold,
                Skills.IsRevealed ? null : Skills.Threshold,
                Weaknesses.IsRevealed ? null : Weaknesses.Threshold,
                Details.IsRevealed ? null : Details.Threshold
            ];
            return pending.Min();
        }
    }
}
