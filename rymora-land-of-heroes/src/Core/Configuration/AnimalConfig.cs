namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>
/// How long one attempt to tame an animal and one test of training last, the highest level a tamed animal can reach and the
/// progress a training bar needs for each level of the skill or attribute trained.
/// </summary>
public sealed record AnimalConfig(float TamingActionTime, float TrainingActionTime, int MaxLevel, int ProgressPerLevel = 500)
{
    public static AnimalConfig Default { get; } = new(30, 10, 20, 500);

    public bool IsValid() => float.IsFinite(TamingActionTime) && TamingActionTime > 0
        && float.IsFinite(TrainingActionTime) && TrainingActionTime > 0
        && MaxLevel > 0 && ProgressPerLevel > 0;
}
