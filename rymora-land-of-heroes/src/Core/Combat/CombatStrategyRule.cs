using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RymoraLandOfHeroes.Core.Combat;

[JsonConverter(typeof(JsonStringEnumConverter<CombatPower>))]
public enum CombatPower
{
    Heal,
    GoblinPunch,
    ApplyEffects,
    Meditate,

    /// <summary>A passive power is never cast: while it is active its effect is on its bearer for the whole combat.</summary>
    Passive,

    /// <summary>The creature uses one unit of a consumable item it carries, on itself (Ramiro, 2026-12-25).</summary>
    UseItem
}

public static class CombatPowerExtensions
{
    public static bool DealsDamage(this CombatPower power) => power == CombatPower.GoblinPunch;

    /// <summary>Who a rule using the power can aim it at. A power that only applies effects can go to anybody.</summary>
    public static IReadOnlyList<CombatRuleTarget> AllowedTargets(this CombatPower power) => power switch
    {
        CombatPower.Heal => [CombatRuleTarget.Self, CombatRuleTarget.Allies],
        CombatPower.GoblinPunch => [CombatRuleTarget.Enemies],
        CombatPower.ApplyEffects => [CombatRuleTarget.Self, CombatRuleTarget.Allies, CombatRuleTarget.Enemies],
        CombatPower.Meditate => [CombatRuleTarget.Self],
        CombatPower.UseItem => [CombatRuleTarget.Self],
        _ => []
    };
}

[JsonConverter(typeof(CombatRuleTargetJsonConverter))]
public enum CombatRuleTarget
{
    Self = 0,
    Allies = 1,
    Enemies = 3
}

[JsonConverter(typeof(JsonStringEnumConverter<CombatRuleCondition>))]
public enum CombatRuleCondition
{
    Always,
    LifeAtMost,
    LifeAtLeast,
    ArmorIs,
    WeaponSizeIs,
    WeaponTypeIs,
    HasEffect,
    LacksEffect,
    HighestAggro,
    LowestAggro,
    ArchetypeIs,
    IsCasting,
    IsChanneling
}

public static class CombatRuleConditionExtensions
{
    /// <summary>The kind of value the condition compares against, or null when it takes none.</summary>
    public static CombatValueKind? ValueKind(this CombatRuleCondition condition) => condition switch
    {
        CombatRuleCondition.LifeAtMost or CombatRuleCondition.LifeAtLeast => CombatValueKind.LifePercent,
        CombatRuleCondition.ArmorIs => CombatValueKind.Armor,
        CombatRuleCondition.WeaponSizeIs => CombatValueKind.WeaponSize,
        CombatRuleCondition.WeaponTypeIs => CombatValueKind.WeaponType,
        CombatRuleCondition.HasEffect or CombatRuleCondition.LacksEffect => CombatValueKind.Effect,
        CombatRuleCondition.ArchetypeIs => CombatValueKind.Archetype,
        CombatRuleCondition.IsCasting or CombatRuleCondition.IsChanneling => CombatValueKind.Power,
        _ => null
    };

    public static bool IsAggro(this CombatRuleCondition condition) =>
        condition is CombatRuleCondition.HighestAggro or CombatRuleCondition.LowestAggro;

    /// <summary>Only monsters have archetypes, and aggro picks among others, never the caster alone.</summary>
    public static bool AllowsTarget(this CombatRuleCondition condition, CombatRuleTarget target) => condition switch
    {
        CombatRuleCondition.ArchetypeIs => target == CombatRuleTarget.Enemies,
        CombatRuleCondition.HighestAggro or CombatRuleCondition.LowestAggro => target != CombatRuleTarget.Self,
        _ => true
    };
}

/// <param name="ItemId">The catalog item a Use item rule uses; only a Use item rule names one, and it must.</param>
[JsonConverter(typeof(CombatStrategyRuleJsonConverter))]
public sealed record CombatStrategyRule(CombatPower Power, CombatRuleTarget Target, CombatRuleCondition Condition,
    CombatRuleValue? Value = null, string? PowerId = null, string? ItemId = null)
{
    public bool IsValid() => (PowerId is null || !string.IsNullOrWhiteSpace(PowerId))
        && Enum.IsDefined(Condition) && Condition.AllowsTarget(Target) && HasValueForCondition
        && Power.AllowedTargets().Contains(Target)
        && (Power == CombatPower.UseItem ? !string.IsNullOrWhiteSpace(ItemId) : ItemId is null);

    private bool HasValueForCondition => Condition.ValueKind() is { } kind
        ? Value is { } value && value.Kind == kind && value.IsValid()
        : Value is null;
}

internal sealed class CombatRuleTargetJsonConverter : JsonConverter<CombatRuleTarget>
{
    public override CombatRuleTarget Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var name = reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString()?.ToUpperInvariant(),
            JsonTokenType.Number when reader.TryGetInt32(out var number) => number.ToString(CultureInfo.InvariantCulture),
            _ => null
        };

        // Earlier saves distinguished highest and lowest life on each side.
        return name switch
        {
            "SELF" or "0" => CombatRuleTarget.Self,
            "ALLIES" or "LOWESTLIFEALLY" or "HIGHESTLIFEALLY" or "1" or "2" => CombatRuleTarget.Allies,
            "ENEMIES" or "LOWESTLIFEENEMY" or "HIGHESTLIFEENEMY" or "3" or "4" => CombatRuleTarget.Enemies,
            _ => throw new JsonException("Unknown combat rule target.")
        };
    }

    public override void Write(Utf8JsonWriter writer, CombatRuleTarget value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}

/// <summary>Reads rules saved when the only value was a life percent.</summary>
internal sealed class CombatStrategyRuleJsonConverter : JsonConverter<CombatStrategyRule>
{
    public override CombatStrategyRule Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var stored = JsonSerializer.Deserialize<StoredRule>(ref reader, options) ?? throw new JsonException("Invalid combat rule.");
        var value = stored.Value ?? (stored.LifePercent is { } percent && stored.Condition.ValueKind() == CombatValueKind.LifePercent
            ? CombatRuleValue.Life(percent)
            : null);
        return new CombatStrategyRule(stored.Power, stored.Target, stored.Condition, value, stored.PowerId, stored.ItemId);
    }

    public override void Write(Utf8JsonWriter writer, CombatStrategyRule rule, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, new StoredRule(rule.Power, rule.Target, rule.Condition, rule.Value, rule.PowerId, ItemId: rule.ItemId), options);

    private sealed record StoredRule(CombatPower Power, CombatRuleTarget Target, CombatRuleCondition Condition,
        CombatRuleValue? Value = null, string? PowerId = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? LifePercent = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ItemId = null);
}
