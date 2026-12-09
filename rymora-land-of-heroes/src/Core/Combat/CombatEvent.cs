using RymoraLandOfHeroes.Core.Effects;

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
    EffectHealed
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
    int EffectTier = 0)
{
    /// <summary>The effect the event is about with its tier, such as "Slow II".</summary>
    public string? EffectLabel => EffectName is null ? null : EffectDefinition.Label(EffectName, EffectTier);
}
