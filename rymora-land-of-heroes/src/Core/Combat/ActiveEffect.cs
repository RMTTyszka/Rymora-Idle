using RymoraLandOfHeroes.Core.Effects;

namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>An effect acting on a combatant for the rest of the combat. It never outlives the combat.</summary>
public sealed class ActiveEffect(EffectDefinition definition, int tier, float remainingSeconds, Combatant source,
    float elapsedSeconds = 0)
{
    public EffectDefinition Definition { get; } = definition;

    /// <summary>The tier number, starting at 1 for tier I.</summary>
    public int Tier { get; } = tier;

    public float RemainingSeconds { get; private set; } = remainingSeconds;
    public float ElapsedSeconds { get; private set; } = elapsedSeconds;

    /// <summary>Who applied the effect, such as the one who gets the credit for a kill by its damage.</summary>
    public Combatant Source { get; } = source;

    public string Label => Definition.Label(Tier);
    public bool IsBeneficial => Definition.Nature == EffectNature.Beneficial;

    public IEnumerable<TPart> Parts<TPart>() where TPart : EffectPart => Definition.GetTier(Tier).Parts.OfType<TPart>();

    internal void Advance(float seconds)
    {
        RemainingSeconds -= seconds;
        ElapsedSeconds += seconds;
    }
}
