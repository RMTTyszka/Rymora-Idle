
namespace RymoraLandOfHeroes.Core.Combat;

public enum CombatEventType
{
    Hit,
    Miss,
    Crit,
    Counter,
    Kill,
    Death,
    PowerCastStarted,
    PowerCastCancelled,
    PowerHit,
    Healed,
    PowerResisted,
    EffectApplied,
    EffectResisted,
    EffectFailed,
    EffectExpired,
    EffectDamage,
    EffectHealed,
    SpiritPointsRecovered,
    ItemUsed,
    SkillIncreased,
    AttributeIncreased
}

public sealed record CombatEvent(
    Combatant Source,
    Combatant Target,
    CombatEventType Type,
    float Damage,
    bool IsCritical,
    bool IsCounter,
    CombatPower? Power = null,
    float HealedAmount = 0,
    string? PowerId = null,
    string? EffectName = null,
    int RecoveredSpiritPoints = 0,
    string? StatName = null,
    float StatValue = 0,
    string? ItemName = null);
