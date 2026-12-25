namespace RymoraLandOfHeroes.Core.Effects;

/// <summary>
/// What the effects acting on a creature take away from it right now: in combat, the fighter's active effects; outside
/// combat, the effects the creature carries beyond combat. Every rule asks the same question, wherever the creature is.
/// </summary>
public interface IEffectRestrictions
{
    /// <summary>Whether an effect takes healing over time away: passive recovery, Rest and heal over time effects alike.</summary>
    bool BlocksHealOverTime { get; }

    /// <summary>Whether an effect stops direct heals: heal powers and what an item restores at once.</summary>
    bool BlocksDirectHeals { get; }
}
