using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RymoraLandOfHeroes.Core.Combat;

[JsonConverter(typeof(JsonStringEnumConverter<CombatPower>))]
public enum CombatPower
{
    Heal,
    GoblinPunch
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
    LifeAtLeast
}

public static class CombatRuleConditionExtensions
{
    public static bool UsesLifePercent(this CombatRuleCondition condition) => condition != CombatRuleCondition.Always;
}

public sealed record CombatStrategyRule(CombatPower Power, CombatRuleTarget Target, CombatRuleCondition Condition, int LifePercent,
    string? PowerId = null)
{
    public bool IsValid() => (PowerId is null || !string.IsNullOrWhiteSpace(PowerId))
        && LifePercent is >= 0 and <= 100 && Enum.IsDefined(Condition) && Power switch
    {
        CombatPower.Heal => Target is CombatRuleTarget.Self or CombatRuleTarget.Allies,
        CombatPower.GoblinPunch => Target == CombatRuleTarget.Enemies,
        _ => false
    };

    internal bool MatchesLife(double lifePercent) => Condition switch
    {
        CombatRuleCondition.Always => true,
        CombatRuleCondition.LifeAtMost => lifePercent <= LifePercent,
        CombatRuleCondition.LifeAtLeast => lifePercent >= LifePercent,
        _ => false
    };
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
