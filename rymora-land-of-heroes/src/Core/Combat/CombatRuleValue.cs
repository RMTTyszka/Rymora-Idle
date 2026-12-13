using System.Globalization;
using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Combat;

[JsonConverter(typeof(JsonStringEnumConverter<CombatValueKind>))]
public enum CombatValueKind
{
    LifePercent,
    Armor,
    WeaponSize,
    WeaponType,
    Effect,
    Archetype,
    Power
}

/// <summary>
/// What a strategy condition compares against. <see cref="Key"/> holds the number, enum name or content id,
/// depending on <see cref="Kind"/>.
/// </summary>
public sealed record CombatRuleValue(CombatValueKind Kind, string Key)
{
    public static CombatRuleValue Life(int percent) => new(CombatValueKind.LifePercent, percent.ToString(CultureInfo.InvariantCulture));
    public static CombatRuleValue Armor(ArmorCategory category) => Named(CombatValueKind.Armor, category);
    public static CombatRuleValue WeaponSize(WeaponSize size) => Named(CombatValueKind.WeaponSize, size);
    public static CombatRuleValue WeaponType(WeaponDamageCategory type) => Named(CombatValueKind.WeaponType, type);
    public static CombatRuleValue Effect(string effectId) => new(CombatValueKind.Effect, effectId);
    public static CombatRuleValue Archetype(string archetypeId) => new(CombatValueKind.Archetype, archetypeId);
    public static CombatRuleValue Power(string powerId) => new(CombatValueKind.Power, powerId);
    public static CombatRuleValue AnyPower { get; } = Power("*");

    public static bool IsValidLifePercent(int lifePercent) => lifePercent is >= 0 and <= 100;

    /// <summary>The life percent of a <see cref="CombatValueKind.LifePercent"/> value.</summary>
    [JsonIgnore]
    public int LifePercent => int.Parse(Key, CultureInfo.InvariantCulture);

    public TEnum As<TEnum>() where TEnum : struct, Enum => Enum.Parse<TEnum>(Key);

    public bool IsValid() => Key is not null && Kind switch
    {
        CombatValueKind.LifePercent => int.TryParse(Key, NumberStyles.None, CultureInfo.InvariantCulture, out var percent)
            && IsValidLifePercent(percent) && Life(percent).Key == Key,
        CombatValueKind.Armor => IsEnumName<ArmorCategory>(Key),
        CombatValueKind.WeaponSize => IsEnumName<WeaponSize>(Key),
        CombatValueKind.WeaponType => IsEnumName<WeaponDamageCategory>(Key),
        CombatValueKind.Effect or CombatValueKind.Archetype or CombatValueKind.Power => !string.IsNullOrWhiteSpace(Key),
        _ => false
    };

    private static CombatRuleValue Named<TEnum>(CombatValueKind kind, TEnum value) where TEnum : struct, Enum =>
        new(kind, value.ToString());

    private static bool IsEnumName<TEnum>(string key) where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(key, ignoreCase: false, out var parsed) && Enum.IsDefined(parsed) && parsed.ToString() == key;
}
