using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Effects;

namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>Every value a master can teach: the configured life percents, the content enums, the effects and the monster archetypes.</summary>
public sealed class CombatValueCatalog
{
    /// <summary>The damage types the content editor offers for weapons.</summary>
    public static IReadOnlyList<WeaponDamageCategory> TeachableWeaponTypes { get; } =
        [WeaponDamageCategory.Smashing, WeaponDamageCategory.Piercing, WeaponDamageCategory.Cutting];

    private readonly Dictionary<string, string> _archetypeNames;
    private readonly Dictionary<string, string> _effectNames;
    private readonly HashSet<CombatRuleValue> _lookup;

    public CombatValueCatalog(IEnumerable<int> lifePercents, IEnumerable<MonsterArchetype> archetypes,
        IEnumerable<EffectDefinition>? effects = null)
    {
        ArgumentNullException.ThrowIfNull(lifePercents);
        ArgumentNullException.ThrowIfNull(archetypes);
        _archetypeNames = archetypes.ToDictionary(archetype => archetype.Id, archetype => archetype.Name, StringComparer.Ordinal);
        _effectNames = (effects ?? []).ToDictionary(effect => effect.Id, effect => effect.Name, StringComparer.Ordinal);
        All =
        [
            .. lifePercents.Distinct().Order().Select(CombatRuleValue.Life),
            .. Enum.GetValues<ArmorCategory>().Select(CombatRuleValue.Armor),
            .. Enum.GetValues<WeaponSize>().Select(CombatRuleValue.WeaponSize),
            .. TeachableWeaponTypes.Select(CombatRuleValue.WeaponType),
            .. _effectNames.Keys.Select(CombatRuleValue.Effect),
            .. _archetypeNames.Keys.Select(CombatRuleValue.Archetype)
        ];
        _lookup = [.. All];
        if (All.Any(value => !value.IsValid()))
        {
            throw new ArgumentException("Combat values contain an invalid entry.", nameof(lifePercents));
        }
    }

    public IReadOnlyList<CombatRuleValue> All { get; }

    public IEnumerable<CombatRuleValue> Of(CombatValueKind kind) => All.Where(value => value.Kind == kind);

    public bool Contains(CombatRuleValue value) => _lookup.Contains(value);

    public string ArchetypeName(string archetypeId) => _archetypeNames.GetValueOrDefault(archetypeId, archetypeId);

    public string EffectName(string effectId) => _effectNames.GetValueOrDefault(effectId, effectId);
}
