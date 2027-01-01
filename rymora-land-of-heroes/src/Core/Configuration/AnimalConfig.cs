namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>
/// How long one attempt to tame an animal and one test of training last, the highest level a tamed animal can reach and the
/// progress a training bar needs for each level of the skill or attribute trained, and the chance, in percent, that a creature
/// tamed is a female.
/// </summary>
public sealed record AnimalConfig(float TamingActionTime, float TrainingActionTime, int MaxLevel, int ProgressPerLevel = 500, int FemaleChancePercent = 50)
{
    public static AnimalConfig Default { get; } = new(30, 10, 20, 500, 50);

    public bool IsValid() => float.IsFinite(TamingActionTime) && TamingActionTime > 0
        && float.IsFinite(TrainingActionTime) && TrainingActionTime > 0
        && MaxLevel > 0 && ProgressPerLevel > 0
        && FemaleChancePercent is >= 0 and <= 100;
}
