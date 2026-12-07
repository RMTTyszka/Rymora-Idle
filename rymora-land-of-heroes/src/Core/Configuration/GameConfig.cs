using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Configuration;

public sealed record GameConfig(
    float EncounterProbability,
    float EncounterInterval,
    EncounterPolicy EncounterPolicy,
    float EncounterRampPerSecond,
    float EncounterRampMaxBonus,
    float CorpseDecayTime,
    ProgressionConfig Progression,
    LifeConfig Life,
    CollectionConfig Collection,
    TravelConfig Travel,
    CombatConfig Combat,
    SaveConfig Save)
{
    public CautiousConfig Cautious { get; init; } = new(50, 5, 50);
    public CombatKnowledgeData StartingKnowledge { get; init; } = CombatKnowledgeData.Empty;
    public TrainingConfig Training { get; init; } = TrainingConfig.Default;

    public void Validate()
    {
        if (Training is null || !Training.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Training), "Training settings are invalid.");

        if (!float.IsFinite(Cautious.BaseDifficulty) || !float.IsFinite(Cautious.PointsPerLevel) || Cautious.PointsPerLevel <= 0
            || !float.IsFinite(Cautious.MarginForMaximum) || Cautious.MarginForMaximum <= 0)
            throw new ArgumentOutOfRangeException(nameof(Cautious), "Cautious settings are invalid.");

        if (StartingKnowledge is null || !StartingKnowledge.IsValid())
        {
            throw new ArgumentException("Starting knowledge contains an invalid entry.", nameof(StartingKnowledge));
        }

        if (!float.IsFinite(EncounterInterval) || EncounterInterval <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(EncounterInterval), "Encounter interval must be finite and positive.");
        }

        if (!float.IsFinite(EncounterRampPerSecond) || EncounterRampPerSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(EncounterRampPerSecond), "Encounter ramp per second must be finite and non-negative.");
        }

        if (!float.IsFinite(EncounterRampMaxBonus) || EncounterRampMaxBonus < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(EncounterRampMaxBonus), "Encounter ramp max bonus must be finite and non-negative.");
        }

        if (!float.IsFinite(Travel.MovementSpeed) || Travel.MovementSpeed <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(Travel), "Base movement speed must be finite and positive.");
        }
        if (!float.IsFinite(Combat.Targeting.RangedThreatModifier) || !float.IsFinite(Combat.Targeting.ExoticThreatModifier))
        {
            throw new ArgumentOutOfRangeException(nameof(Combat), "Weapon trait threat modifiers must be finite.");
        }
    }
}

/// <summary>
/// A lesson with a master is a series of Lore tests. Each test lasts the technique's training time divided by
/// <see cref="RequiredSuccesses"/> and rolls 1 to 100 plus the trainee's Lore level times <see cref="PointsPerLoreLevel"/>
/// against <see cref="Difficulty"/>. The technique is learned after <see cref="RequiredSuccesses"/> passed tests, so a
/// higher Lore gathers them faster. Every test may raise Lore up to <see cref="LoreChallengeLevel"/>.
/// </summary>
public sealed record TrainingConfig(int RequiredSuccesses, float Difficulty, float PointsPerLoreLevel, float LoreChallengeLevel)
{
    public const int RollMinimum = 1;
    public const int RollMaximum = 100;

    public static TrainingConfig Default { get; } = new(RequiredSuccesses: 10, Difficulty: 60, PointsPerLoreLevel: 5, LoreChallengeLevel: 10);

    public bool IsValid() => RequiredSuccesses > 0 && float.IsFinite(Difficulty)
        && float.IsFinite(PointsPerLoreLevel) && PointsPerLoreLevel >= 0
        && float.IsFinite(LoreChallengeLevel) && LoreChallengeLevel >= 0;

    /// <summary>A technique's training time is the time it takes when every test passes.</summary>
    public float GetTestSeconds(float trainingSeconds) => trainingSeconds / RequiredSuccesses;

    public float GetTestTotal(int roll, float loreLevel) => roll + loreLevel * PointsPerLoreLevel;

    public bool Passes(float total) => total >= Difficulty;

    /// <summary>Chance, from 0 to 1, that a single test passes.</summary>
    public float GetSuccessChance(float loreLevel)
    {
        var lowestPassingRoll = Math.Clamp((int)MathF.Ceiling(Difficulty - loreLevel * PointsPerLoreLevel), RollMinimum, RollMaximum + 1);
        return (RollMaximum - lowestPassingRoll + 1) / (float)RollMaximum;
    }
}

public sealed record CautiousConfig(float BaseDifficulty, float PointsPerLevel, float MarginForMaximum);

public sealed record ProgressionConfig(
    float InitialAttributePoints,
    float InitialSkillPoints,
    float AttributeValueDivisor,
    float SkillValueDivisor);

public sealed record LifeConfig(float BaseLife, float VitalityLifeMultiplier);

public enum EncounterModifierMode
{
    None,
    AddToProbability,
    SubtractFromProbability
}

public sealed record EncounterPolicy(EncounterModifierMode TerrainModifierMode);

public sealed record CollectionConfig(
    float DifficultyBase,
    float DifficultyPerMaterialLevel,
    float MiningActionTime,
    float WoodcuttingActionTime)
{
    public float GetGatheringActionTime(PartyActionType action)
    {
        var duration = action switch
        {
            PartyActionType.Mine => MiningActionTime,
            PartyActionType.CutWood => WoodcuttingActionTime,
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };
        if (!float.IsFinite(duration) || duration <= 0)
        {
            throw new InvalidOperationException($"Gathering action {action} requires a positive cycle duration.");
        }

        return duration;
    }
}

public sealed record TravelConfig(float ActionTime, float MovementSpeed = 1);

public sealed record SaveConfig(float AutoSaveIntervalSeconds);

public sealed record CombatConfig(
    RollRange HitRollRange,
    RollRange EvadeRollRange,
    float BaseCriticalMultiplier,
    TargetingConfig Targeting);

public sealed record RollRange(int Min, int Max)
{
    public CautiousConfig Cautious { get; init; } = new(50, 5, 50);

    public void Validate()
    {
        if (Min > Max)
        {
            throw new ArgumentOutOfRangeException(nameof(Min), "Roll range min cannot be greater than max.");
        }
    }
}

public sealed record TargetingConfig(float LowLifeWeight, float ThreatWeight,
    float RangedThreatModifier = -5, float ExoticThreatModifier = 5);
