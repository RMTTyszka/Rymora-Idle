using RymoraLandOfHeroes.Core.Effects;

namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>
/// An effect acting on a combatant for the rest of the combat. It never outlives the combat. Its scaling parts were
/// multiplied by <paramref name="scaling"/> when it was applied, so what it does no longer follows the caster.
/// </summary>
public sealed class ActiveEffect(EffectDefinition definition, float scaling, float remainingSeconds, Combatant source,
    float elapsedSeconds = 0)
{
    private readonly EffectPart[] _parts = definition.Parts.Select(part => part.Scaled(scaling)).ToArray();

    public EffectDefinition Definition { get; } = definition;

    /// <summary>What the scaling parts of the effect were multiplied by, from the caster's points when it was applied.</summary>
    public float Scaling { get; } = scaling;

    public float RemainingSeconds { get; private set; } = remainingSeconds;
    public float ElapsedSeconds { get; private set; } = elapsedSeconds;

    /// <summary>Who applied the effect, such as the one who gets the credit for a kill by its damage.</summary>
    public Combatant Source { get; } = source;

    public string Name => Definition.Name;
    public bool IsBeneficial => Definition.Nature == EffectNature.Beneficial;

    /// <summary>The parts of the effect with the scaling already applied.</summary>
    public IEnumerable<TPart> Parts<TPart>() where TPart : EffectPart => _parts.OfType<TPart>();

    internal void Advance(float seconds)
    {
        RemainingSeconds -= seconds;
        ElapsedSeconds += seconds;
    }
}
