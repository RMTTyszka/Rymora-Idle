namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>
/// How long one attempt to tame an animal and one session of training lasts, and the highest level a tamed animal can reach.
/// </summary>
public sealed record AnimalConfig(float TamingActionTime, float TrainingActionTime, int MaxLevel)
{
    public static AnimalConfig Default { get; } = new(30, 10, 20);

    public bool IsValid() => float.IsFinite(TamingActionTime) && TamingActionTime > 0
        && float.IsFinite(TrainingActionTime) && TrainingActionTime > 0
        && MaxLevel > 0;
}
