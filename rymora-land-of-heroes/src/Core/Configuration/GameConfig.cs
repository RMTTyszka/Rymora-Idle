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
    public TrainingConfig Training { get; init; } = new(0);

    public void Validate()
    {
        if (Training is null || !float.IsFinite(Training.SpeedPerLoreLevel) || Training.SpeedPerLoreLevel < 0)
            throw new ArgumentOutOfRangeException(nameof(Training), "Training speed per Lore level must be finite and non-negative.");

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
/// Lessons with masters go faster the higher the trainee's Lore: each Lore level adds
/// <see cref="SpeedPerLoreLevel"/> to the training speed, so the time shrinks but never reaches zero.
/// </summary>
public sealed record TrainingConfig(float SpeedPerLoreLevel)
{
    public float GetSpeedMultiplier(float loreLevel) => 1 + Math.Max(0, loreLevel) * SpeedPerLoreLevel;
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
