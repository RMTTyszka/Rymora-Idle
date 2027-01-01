using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Economy;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;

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
    private const float MinRepeatingCycleSeconds = 0.001f;
    public SkillTestConfig SkillTests { get; init; } = SkillTestConfig.Default;
    public CautiousConfig Cautious { get; init; } = CautiousConfig.Default;
    public CombatKnowledgeData StartingKnowledge { get; init; } = CombatKnowledgeData.Empty;
    public CombatStrategyConfig CombatStrategy { get; init; } = CombatStrategyConfig.Default;
    public TrainingConfig Training { get; init; } = TrainingConfig.Default;
    public BestiaryConfig Bestiary { get; init; } = BestiaryConfig.Default;
    public CraftingConfig Crafting { get; init; } = CraftingConfig.Default;
    public MaterialProcessingConfig Smelting { get; init; } = MaterialProcessingConfig.DefaultSmelting;
    public MaterialProcessingConfig Tanning { get; init; } = MaterialProcessingConfig.DefaultTanning;
    public MaterialProcessingConfig Sawing { get; init; } = MaterialProcessingConfig.DefaultSawing;
    public MaterialProcessingConfig BandageCrafting { get; init; } = MaterialProcessingConfig.DefaultBandageCrafting;
    public AlchemyConfig Alchemy { get; init; } = AlchemyConfig.Default;
    public CarryingConfig Carrying { get; init; } = CarryingConfig.Default;
    public SellingConfig Selling { get; init; } = SellingConfig.Default;
    public CurrencyConfig Currency { get; init; } = CurrencyConfig.Default;
    public CharacterCreationConfig CharacterCreation { get; init; } = CharacterCreationConfig.Default;
    public RecoveryConfig Recovery { get; init; } = RecoveryConfig.Default;
    public SpiritPointsConfig SpiritPoints { get; init; } = SpiritPointsConfig.Default;
    public ItemLevelBonusConfig ItemLevelBonuses { get; init; } = ItemLevelBonusConfig.Default;
    public AttackSpeedConfig AttackSpeed { get; init; } = AttackSpeedConfig.Default;
    public MonsterMagicLevelConfig MonsterMagicLevels { get; init; } = MonsterMagicLevelConfig.Default;
    public EncounterTuningConfig EncounterTuning { get; init; } = EncounterTuningConfig.Default;
    public PlaceLevelConfig PlaceLevels { get; init; } = PlaceLevelConfig.Default;
    public AnimalConfig Animals { get; init; } = AnimalConfig.Default;
    public GossipConfig Gossip { get; init; } = GossipConfig.Default;
    public HouseConfig Houses { get; init; } = HouseConfig.Default;
    public CreatureLevelConfig CreatureLevel { get; init; } = CreatureLevelConfig.Default;
    public double GroundLootLifetimeSeconds { get; init; } = Loot.LootGround.LifetimeSeconds;

    public void Validate()
    {
        if (SpiritPoints is null || !SpiritPoints.IsValid())
            throw new ArgumentOutOfRangeException(nameof(SpiritPoints), "Spirit Point amounts and the default cost must be non-negative.");

        if (ItemLevelBonuses is null || !ItemLevelBonuses.IsValid())
            throw new ArgumentOutOfRangeException(nameof(ItemLevelBonuses), "Item level bonuses must be finite and non-negative.");

        if (AttackSpeed is null || !AttackSpeed.IsValid())
            throw new ArgumentOutOfRangeException(nameof(AttackSpeed), "Attack speed amounts must be finite and non-negative.");

        if (Combat.CastingSpeed is null || !Combat.CastingSpeed.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Combat), "Casting speed amounts must be finite and non-negative.");

        if (Combat.PowerDelay is null || !Combat.PowerDelay.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Combat), "The power delay needs finite seconds, a minimum no greater than the base, and a full reduction total above the no reduction total.");

        if (MonsterMagicLevels is null || !MonsterMagicLevels.IsValid())
            throw new ArgumentOutOfRangeException(nameof(MonsterMagicLevels), "Magic level chances must be non-negative and total at most 100%, and the maximum item level at least 1.");

        if (Recovery is null || !Recovery.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Recovery), "Recovery needs non-negative points and a positive interval for each cycle.");

        if (EncounterTuning is null || !EncounterTuning.IsValid())
            throw new ArgumentOutOfRangeException(nameof(EncounterTuning), "Encounter chances must be valid percentages, and the chances for one and two creatures must total at most 100%.");

        if (!double.IsFinite(GroundLootLifetimeSeconds) || GroundLootLifetimeSeconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(GroundLootLifetimeSeconds), "Ground loot lifetime must be positive.");

        if (!float.IsFinite(Combat.ChannelingProgressLossPercent) || Combat.ChannelingProgressLossPercent is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(Combat), "Channeling loss must be a percentage between 0 and 100.");

        if (!float.IsFinite(Combat.BaseCriticalMultiplier) || Combat.BaseCriticalMultiplier < 0
            || !float.IsFinite(Combat.Targeting.LowLifeWeight) || !float.IsFinite(Combat.Targeting.ThreatWeight))
            throw new ArgumentOutOfRangeException(nameof(Combat), "Combat weights must be finite and the critical multiplier must be non-negative.");
        Combat.HitRollRange.Validate();

        if (!float.IsFinite(Progression.AttributeValueDivisor) || Progression.AttributeValueDivisor <= 0
            || !float.IsFinite(Progression.SkillValueDivisor) || Progression.SkillValueDivisor <= 0)
            throw new ArgumentOutOfRangeException(nameof(Progression), "Attribute and skill divisors must be finite and positive.");

        if (!float.IsFinite(Life.BaseLife) || Life.BaseLife <= 0
            || !float.IsFinite(Life.VitalityLifeMultiplier) || Life.VitalityLifeMultiplier < 0)
            throw new ArgumentOutOfRangeException(nameof(Life), "Base life must be positive and the vitality multiplier must be non-negative.");

        if (!float.IsFinite(EncounterProbability) || EncounterProbability is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(EncounterProbability), "Base encounter chance must be a percentage between 0 and 100.");

        if (!float.IsFinite(Travel.ActionTime) || Travel.ActionTime <= 0)
            throw new ArgumentOutOfRangeException(nameof(Travel), "Travel cycle duration must be positive.");

        if (!float.IsFinite(Save.AutoSaveIntervalSeconds) || Save.AutoSaveIntervalSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(Save), "Autosave interval must be non-negative. Zero disables autosave.");

        if (CharacterCreation is null || !CharacterCreation.IsValid(Progression))
            throw new ArgumentOutOfRangeException(nameof(CharacterCreation), "Character creation settings are invalid.");

        if (Currency is null || !Currency.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Currency), "Currency settings are invalid.");

        if (Selling is null || !Selling.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Selling), "Selling settings are invalid.");

        if (SkillTests is null || !SkillTests.IsValid())
            throw new ArgumentOutOfRangeException(nameof(SkillTests), "Skill test settings are invalid.");

        if (Carrying is null || !Carrying.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Carrying), "Carrying settings are invalid.");

        if (Crafting is null || !Crafting.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Crafting), "Crafting settings are invalid.");

        if (Smelting is null || !Smelting.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Smelting), "Smelting settings are invalid.");
        if (Tanning is null || !Tanning.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Tanning), "Tanning settings are invalid.");
        if (Sawing is null || !Sawing.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Sawing), "Sawing settings are invalid.");

        if (BandageCrafting is null || !BandageCrafting.IsValid())
            throw new ArgumentOutOfRangeException(nameof(BandageCrafting), "Bandage crafting settings are invalid.");
        if (Alchemy is null || !Alchemy.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Alchemy), "Alchemy needs a positive number of herbs for a potion, an elixir and a seed.");

        if (Collection.HuntingBonus is { IsValid: false } || Collection.HerbGatheringBonus is { IsValid: false })
            throw new ArgumentOutOfRangeException(nameof(Collection), "A gathering bonus needs a material id and a chance from 0 to 100.");

        foreach (var action in GatheringAction.All)
        {
            if (Collection.GetGatheringActionTime(action.ActionType) < MinRepeatingCycleSeconds
                || !float.IsFinite(Collection.GetProgressionChanceMultiplier(action.ActionType)))
                throw new ArgumentOutOfRangeException(nameof(Collection), $"Gathering action {action.ActionType} needs a cycle of at least 0.001 seconds and a finite progression multiplier.");
        }

        if (Training is null || !Training.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Training), "Training settings are invalid.");

        if (Animals is null || !Animals.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Animals), "Animal settings need positive times and a positive maximum level.");

        if (Gossip is null || !Gossip.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Gossip), "A Gossip test needs a positive time.");

        if (Houses is null || !Houses.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Houses), "Building a house needs a positive test time and a positive worth for every material.");

        if (CreatureLevel is null || !CreatureLevel.IsValid())
            throw new ArgumentOutOfRangeException(nameof(CreatureLevel), "The creature level needs positive skill and attribute counts and a positive divisor.");

        if (PlaceLevels is null || !PlaceLevels.IsValid())
            throw new ArgumentOutOfRangeException(nameof(PlaceLevels), "Victories before a boss need positive counts with positive weights.");

        if (Bestiary is null || !Bestiary.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Bestiary), "Bestiary needs positive thresholds and a progression level of 0 or more.");

        if (Cautious is null || !Cautious.IsValid())
            throw new ArgumentOutOfRangeException(nameof(Cautious), "Cautious settings are invalid.");

        if (CombatStrategy is null || !CombatStrategy.IsValid())
        {
            throw new ArgumentException("Combat strategy settings are invalid.", nameof(CombatStrategy));
        }

        if (StartingKnowledge is null || !StartingKnowledge.IsValid())
        {
            throw new ArgumentException("Starting knowledge contains an invalid entry.", nameof(StartingKnowledge));
        }

        if (StartingKnowledge.PowerIds is { Count: > 0 })
        {
            throw new ArgumentException("Heroes always start without powers.", nameof(StartingKnowledge));
        }

        if (!float.IsFinite(EncounterInterval) || EncounterInterval < MinRepeatingCycleSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(EncounterInterval), "Exploration cycle must be finite and at least 0.001 seconds.");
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
        if (Combat.PowerTests is null || !Combat.PowerTests.IsValid())
        {
            throw new ArgumentOutOfRangeException(nameof(Combat), "Power test settings are invalid.");
        }
        if (!float.IsFinite(Combat.Targeting.RangedThreatModifier) || !float.IsFinite(Combat.Targeting.ExoticThreatModifier))
        {
            throw new ArgumentOutOfRangeException(nameof(Combat), "Weapon trait threat modifiers must be finite.");
        }
    }

    public void ValidateStartingKnowledge(CombatValueCatalog combatValues)
    {
        if (StartingKnowledge.Values?.FirstOrDefault(value => !combatValues.Contains(value)) is { } unknownValue)
            throw new ArgumentException($"Starting knowledge uses an unknown value: {unknownValue.Key}.", nameof(StartingKnowledge));
    }
}

public sealed record SpiritPointsConfig(int BasePoints, int PointsPerIntuitionModifier,
    int DefaultPowerCost = PowerDefinition.DefaultSpiritPointCost)
{
    public static SpiritPointsConfig Default { get; } = new(50, 10);

    public bool IsValid() => BasePoints >= 0 && PointsPerIntuitionModifier >= 0 && DefaultPowerCost >= 0;
}

public sealed record RecoveryCycle(int Points, float IntervalSeconds)
{
    public bool IsValid() => Points >= 0 && float.IsFinite(IntervalSeconds) && IntervalSeconds > 0;
}

/// <summary>How fast a creature recovers life and Spirit Points over time: passively, or faster while resting.</summary>
public sealed record RecoveryPace(RecoveryCycle Life, RecoveryCycle Spirit);

/// <summary>
/// How a regen property speeds up passive recovery (Ramiro, 2026-12-15). The property is measured in points and each point speeds up
/// the recovery cycle by <see cref="PercentPerPoint"/> percent (2 is 2%). The bonus cannot go below -99%.
/// </summary>
public sealed record RegenSpeedConfig(float PercentPerPoint)
{
    private const float MinimumBonus = -0.99f;

    public static RegenSpeedConfig Default { get; } = new(PercentPerPoint: 2);

    /// <summary>The speed bonus, as a fraction, that <paramref name="points"/> give.</summary>
    public float BonusOf(float points) => Math.Max(MinimumBonus, points * PercentPerPoint / 100);

    public bool IsValid() => float.IsFinite(PercentPerPoint) && PercentPerPoint >= 0;
}

public sealed record RecoveryConfig(RecoveryCycle PassiveLife, RecoveryCycle PassiveSpirit, RecoveryCycle RestLife, RecoveryCycle RestSpirit)
{
    public static RecoveryConfig Default { get; } = new(new(1, 10), new(1, 10), new(10, 10), new(10, 5));

    /// <summary>The pace of the recovery that always runs.</summary>
    [JsonIgnore]
    public RecoveryPace Passive => new(PassiveLife, PassiveSpirit);

    /// <summary>The pace of the recovery while the party rests, in place of the passive one.</summary>
    [JsonIgnore]
    public RecoveryPace Rest => new(RestLife, RestSpirit);

    /// <summary>What each point of LifeRegen is worth to the passive life recovery.</summary>
    public RegenSpeedConfig LifeRegen { get; init; } = RegenSpeedConfig.Default;

    /// <summary>What each point of SpiritPointsRegen is worth to the passive Spirit Points recovery.</summary>
    public RegenSpeedConfig SpiritPointsRegen { get; init; } = RegenSpeedConfig.Default;

    public bool IsValid() => PassiveLife is { } life && life.IsValid() && PassiveSpirit is { } spirit && spirit.IsValid()
        && RestLife is { } restLife && restLife.IsValid() && RestSpirit is { } restSpirit && restSpirit.IsValid()
        && LifeRegen is { } lifeRegen && lifeRegen.IsValid() && SpiritPointsRegen is { } spiritRegen && spiritRegen.IsValid();
}

public sealed record EncounterTuningConfig(int OneCreatureChance, int TwoCreaturesChance, int SecondaryPoolChance,
    float GatheringChanceMultiplier, float CautiousChanceMultiplier)
{
    public static EncounterTuningConfig Default { get; } = new(94, 5, 10, 0.5f, 0.5f);

    public bool IsValid() => OneCreatureChance is >= 0 and <= 100 && TwoCreaturesChance is >= 0 and <= 100
        && OneCreatureChance + TwoCreaturesChance <= 100 && SecondaryPoolChance is >= 0 and <= 100
        && GatheringChanceMultiplier is >= 0 and <= 1 && CautiousChanceMultiplier is >= 0 and <= 1;
}

/// <summary>The life percents a master can teach for the life conditions.</summary>
public sealed record CombatStrategyConfig(IReadOnlyList<int> LifePercents)
{
    public static CombatStrategyConfig Default { get; } = new(Enumerable.Range(1, 10).Select(step => step * 10).ToArray());

    public bool IsValid() => LifePercents is { Count: > 0 }
        && LifePercents.All(CombatRuleValue.IsValidLifePercent)
        && LifePercents.Distinct().Count() == LifePercents.Count;
}

/// <summary>
/// How a kind of skill test is scored: 1 to 100 plus <see cref="PointsMultiplier"/> times the points of the skill and of its
/// attribute, against <see cref="BaseDifficulty"/> plus <see cref="DifficultyPerLevel"/> for each level of the target above
/// the first.
/// </summary>
public sealed record SkillTestProfile(float PointsMultiplier, float BaseDifficulty, float DifficultyPerLevel)
{
    public bool IsValid() => float.IsFinite(PointsMultiplier) && PointsMultiplier > 0
        && float.IsFinite(BaseDifficulty) && float.IsFinite(DifficultyPerLevel);

    public float GetDifficulty(float targetLevel) => BaseDifficulty + (targetLevel - SkillTestConfig.FirstLevel) * DifficultyPerLevel;

    public float GetTotal(float roll, float points) => roll + points * PointsMultiplier;
}

/// <summary>
/// Skill tests follow the general profile, made of <see cref="BaseDifficulty"/> and <see cref="DifficultyPerLevel"/> with
/// the points counted once, except gathering and crafting, which follow <see cref="GatheringAndCrafting"/>.
/// <see cref="Attributes"/> pairs each skill with the attribute whose points join its own.
/// </summary>
public sealed record SkillTestConfig(float BaseDifficulty, float DifficultyPerLevel, IReadOnlyDictionary<SkillType, AttributeType> Attributes,
    SkillTestProfile GatheringAndCrafting)
{
    public const float FirstLevel = 1;
    public StatGainConfig StatGain { get; init; } = StatGainConfig.Default;

    public static SkillTestConfig Default { get; } = new(BaseDifficulty: 50, DifficultyPerLevel: 10, new Dictionary<SkillType, AttributeType>
    {
        [SkillType.Mining] = AttributeType.Strength,
        [SkillType.Lumberjacking] = AttributeType.Strength,
        [SkillType.Blacksmithing] = AttributeType.Strength,
        [SkillType.Carpentery] = AttributeType.Strength,
        [SkillType.Skinning] = AttributeType.Agility,
        [SkillType.Leatherworking] = AttributeType.Agility,
        [SkillType.Stealth] = AttributeType.Agility,
        [SkillType.Lore] = AttributeType.Wisdom,
        [SkillType.Persuasion] = AttributeType.Charisma,
        [SkillType.AnimalTaming] = AttributeType.Charisma,
        [SkillType.Fishing] = AttributeType.Intuition,
        [SkillType.Gathering] = AttributeType.Wisdom,
        [SkillType.Prospecting] = AttributeType.Wisdom,
        [SkillType.Tinkering] = AttributeType.Agility,
        [SkillType.Alchemy] = AttributeType.Wisdom
    }, new SkillTestProfile(PointsMultiplier: 4, BaseDifficulty: 120, DifficultyPerLevel: 40));

    public SkillTestProfile General => new(PointsMultiplier: 1, BaseDifficulty, DifficultyPerLevel);

    public bool IsValid() => General.IsValid() && Attributes is not null && GatheringAndCrafting is { } profile && profile.IsValid()
        && StatGain is { } gain && gain.IsValid();

    public float GetDifficulty(float targetLevel) => General.GetDifficulty(targetLevel);

    public AttributeType GetAttribute(SkillType skill) => Attributes.TryGetValue(skill, out var attribute)
        ? attribute
        : throw new InvalidOperationException($"Skill {skill} has no attribute for its tests.");
}

public sealed record StatGainConfig(float PointsPerChallengeLevel, float SkillDifficulty, float AttributeDifficulty,
    float BaseChancePercent, float FirstPointChancePercent)
{
    public static StatGainConfig Default { get; } = new(5, 5, 10, 10, 100);

    public bool IsValid() => float.IsFinite(PointsPerChallengeLevel) && PointsPerChallengeLevel > 0
        && float.IsFinite(SkillDifficulty) && SkillDifficulty > 0 && float.IsFinite(AttributeDifficulty) && AttributeDifficulty > 0
        && BaseChancePercent is >= 0 and <= 100 && FirstPointChancePercent is >= 0 and <= 100;
}

/// <summary>
/// A lesson with a master is a series of Lore tests against the difficulty of a first level target. Each test adds to
/// the lesson what its total exceeded that difficulty by, and the technique is learned once the lesson gathers
/// <see cref="RequiredProgress"/>: anyone can learn, and a better trainee learns faster. A technique's training time is
/// split into <see cref="TestsPerTraining"/> tests, the time a trainee making the average progress needs. A passed test may
/// raise Lore and Wisdom up to <see cref="ProgressionLevel"/>.
/// </summary>
public sealed record TrainingConfig(int TestsPerTraining, int RequiredProgress, float ProgressionLevel)
{
    public const float TestLevel = SkillTestConfig.FirstLevel;

    public static TrainingConfig Default { get; } = new(TestsPerTraining: 10, RequiredProgress: 500, ProgressionLevel: 20);

    public bool IsValid() => TestsPerTraining > 0 && RequiredProgress > 0 && float.IsFinite(ProgressionLevel) && ProgressionLevel >= 0;

    public float GetTestSeconds(float trainingSeconds) => trainingSeconds / TestsPerTraining;
}

/// <summary>
/// Each crafting attempt lasts <see cref="AttemptSeconds"/> and tests the workshop's skill against the material's level.
/// A failure costs only the time, until the same item fails <see cref="FailuresToLoseMaterial"/> times in a row: then its
/// material is lost as well and the next item starts with no failures.
/// </summary>
public sealed record CraftingConfig(float AttemptSeconds, int FailuresToLoseMaterial)
{
    public static CraftingConfig Default { get; } = new(AttemptSeconds: 5, FailuresToLoseMaterial: 2);

    public bool IsValid() => float.IsFinite(AttemptSeconds) && AttemptSeconds > 0 && FailuresToLoseMaterial > 0;

    /// <param name="previousFailures">How many attempts at the same item failed in a row before this one.</param>
    public CraftingOutcome Resolve(SkillTestResult test, int previousFailures)
    {
        if (test.Passed)
        {
            return CraftingOutcome.Crafted;
        }

        return previousFailures + 1 >= FailuresToLoseMaterial ? CraftingOutcome.MaterialLost : CraftingOutcome.Failed;
    }

    /// <summary>Chance that an item loses its material: every attempt allowed before that has to fail.</summary>
    public float GetMaterialLossChance(float successChance) => MathF.Pow(1 - successChance, FailuresToLoseMaterial);
}

/// <summary>How many herbs a potion and an elixir take (Ramiro, 2026-12-24: 5 and 20) and a seed for the garden (1, Ramiro 2027-01-01: made "from the herb"); a seed is worth <see cref="SeedPriceMultiplier"/> times its herb.</summary>
public sealed record AlchemyConfig(int PotionHerbs, int ElixirHerbs, int SeedHerbs = 1, double SeedPriceMultiplier = 2)
{
    public static AlchemyConfig Default { get; } = new(PotionHerbs: 5, ElixirHerbs: 20, SeedHerbs: 1, SeedPriceMultiplier: 2);

    public bool IsValid() => PotionHerbs > 0 && ElixirHerbs > 0 && SeedHerbs > 0 && double.IsFinite(SeedPriceMultiplier) && SeedPriceMultiplier > 0;
}

/// <summary>
/// Processing turns <see cref="MaterialQuantity"/> units of a gathered material into <see cref="ProductQuantity"/> units
/// of a material equipment is made from, each weighing <see cref="WeightMultiplier"/> times one unit used, such as five
/// ores into an ingot at the forge. It is crafted like equipment.
/// </summary>
public sealed record MaterialProcessingConfig(int MaterialQuantity, int ProductQuantity, float WeightMultiplier)
{
    public static MaterialProcessingConfig DefaultSmelting { get; } = new(MaterialQuantity: 5, ProductQuantity: 1, WeightMultiplier: 2.5f);
    public static MaterialProcessingConfig DefaultTanning { get; } = new(MaterialQuantity: 1, ProductQuantity: 1, WeightMultiplier: 1);
    public static MaterialProcessingConfig DefaultSawing { get; } = new(MaterialQuantity: 1, ProductQuantity: 2, WeightMultiplier: 0.25f);
    public static MaterialProcessingConfig DefaultBandageCrafting { get; } = new(MaterialQuantity: 1, ProductQuantity: 1, WeightMultiplier: 1);

    public bool IsValid() => MaterialQuantity > 0 && ProductQuantity > 0 && float.IsFinite(WeightMultiplier) && WeightMultiplier >= 0;
}

/// <summary>
/// Each hero carries up to <see cref="BaseCapacity"/> plus Strength times <see cref="CapacityPerStrength"/>, counting the
/// equipment they wear. From <see cref="SlowLoadRatio"/> of that capacity everything the hero does runs at
/// <see cref="SlowSpeedMultiplier"/> of its normal speed; above the capacity the hero cannot move.
/// </summary>
public sealed record CarryingConfig(float BaseCapacity, float CapacityPerStrength, float SlowLoadRatio, float SlowSpeedMultiplier,
    float RiderBodyWeight = 0)
{
    private const float WeightTolerance = 0.0001f;

    public static CarryingConfig Default { get; } = new(BaseCapacity: 50, CapacityPerStrength: 10, SlowLoadRatio: 0.8f, SlowSpeedMultiplier: 0.5f);

    public bool IsValid() => float.IsFinite(BaseCapacity) && BaseCapacity >= 0
        && float.IsFinite(CapacityPerStrength) && CapacityPerStrength >= 0
        && float.IsFinite(SlowLoadRatio) && SlowLoadRatio is > 0 and <= 1
        && float.IsFinite(SlowSpeedMultiplier) && SlowSpeedMultiplier is > 0 and <= 1
        && float.IsFinite(RiderBodyWeight) && RiderBodyWeight >= 0;

    /// <summary>What a rider puts on their mount: the fixed weight of a body plus all the rider carries (Ramiro, 2026-12-28).</summary>
    public float RiderWeight(Creature rider) => RiderBodyWeight + rider.CarriedWeight;

    public float GetCapacity(Creature creature) => GetCapacity(creature.AttributeOutOfCombat(AttributeType.Strength));

    /// <summary>The capacity of someone with this value of Strength.</summary>
    public float GetCapacity(float strength) => BaseCapacity + strength * CapacityPerStrength;

    /// <summary>How many units of <paramref name="unitWeight"/> a creature can take on and still not be slowed.</summary>
    public int GetUnitsWithoutSlowing(Creature creature, float unitWeight)
    {
        var room = GetCapacity(creature) * SlowLoadRatio - WeightTolerance - creature.CarriedWeight;
        if (room <= 0)
        {
            return 0;
        }

        if (unitWeight <= 0)
        {
            return int.MaxValue;
        }

        var units = (int)Math.Min(int.MaxValue, Math.Floor(room / unitWeight));
        return units > 0 && units * unitWeight >= room ? units - 1 : units;
    }

    public Encumbrance GetEncumbrance(Creature creature) => GetEncumbrance(creature.CarriedWeight, GetCapacity(creature));

    /// <summary>The encumbrance of <paramref name="creature"/> with <paramref name="addedWeight"/> on it, such as a rider.</summary>
    public Encumbrance GetEncumbrance(Creature creature, float addedWeight) =>
        GetEncumbrance(creature.CarriedWeight + addedWeight, GetCapacity(creature));

    private Encumbrance GetEncumbrance(float weight, float capacity)
    {
        if (weight > capacity + WeightTolerance)
        {
            return Encumbrance.Immobile;
        }

        return weight > 0 && weight >= capacity * SlowLoadRatio - WeightTolerance ? Encumbrance.Slowed : Encumbrance.Normal;
    }

    public bool CanCarry(Creature creature, float addedWeight) => creature.CarriedWeight + addedWeight <= GetCapacity(creature) + WeightTolerance;

    public float GetSpeedMultiplier(Creature creature) => SpeedMultiplier(GetEncumbrance(creature));

    /// <summary>The speed of a creature whose Strength is <paramref name="strength"/>, such as with the Strength of its active effects.</summary>
    public float GetSpeedMultiplierAt(Creature creature, float strength) => SpeedMultiplier(GetEncumbrance(creature.CarriedWeight, GetCapacity(strength)));

    /// <summary>The speed of <paramref name="creature"/> with <paramref name="addedWeight"/> on it.</summary>
    public float GetSpeedMultiplier(Creature creature, float addedWeight) => SpeedMultiplier(GetEncumbrance(creature, addedWeight));

    public bool IsImmobile(Creature creature, float addedWeight) => GetEncumbrance(creature, addedWeight) == Encumbrance.Immobile;

    private float SpeedMultiplier(Encumbrance encumbrance) => encumbrance == Encumbrance.Normal ? 1 : SlowSpeedMultiplier;
}

/// <summary>
/// A cautious group's leader takes a Stealth test against the zone's level. Passing by <see cref="MarginForMaximum"/>
/// or more moves the group at its best cautious speed.
/// </summary>
public sealed record CautiousConfig(float MarginForMaximum)
{
    public static CautiousConfig Default { get; } = new(MarginForMaximum: 50);
    public float MinimumSpeedMultiplier { get; init; } = 0.6f;
    public float MaximumSpeedMultiplier { get; init; } = 0.8f;

    public bool IsValid() => float.IsFinite(MarginForMaximum) && MarginForMaximum > 0
        && MinimumSpeedMultiplier is > 0 and <= 1 && MaximumSpeedMultiplier >= MinimumSpeedMultiplier && MaximumSpeedMultiplier <= 1;
}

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

/// <summary>
/// How long one cycle of each gathering action lasts. A longer cycle gives a passed test a proportionally higher chance
/// to raise the skill and its attribute: the chance is multiplied by the cycle's duration over
/// <see cref="ProgressionReferenceTime"/>, so every gathering action improves a hero equally per second.
/// </summary>
public sealed record GatheringBonusConfig(string MaterialId, int ChancePercent)
{
    public bool IsValid => !string.IsNullOrWhiteSpace(MaterialId) && ChancePercent is >= 0 and <= 100;
}

public sealed record CollectionConfig(
    float MiningActionTime,
    float WoodcuttingActionTime,
    float HuntingActionTime,
    float FishingActionTime,
    float HerbGatheringActionTime,
    float ProspectingActionTime,
    float ProgressionReferenceTime)
{
    /// <summary>The percentages every gathering table follows.</summary>
    public GatheringChances Chances { get; init; } = GatheringChances.Default;
    public GatheringBonusConfig? HuntingBonus { get; init; }
    public GatheringBonusConfig? HerbGatheringBonus { get; init; }

    /// <summary>How long one cycle of collecting what the animals of the stable made lasts.</summary>
    public float StableActionTime { get; init; } = 15;

    public float GetProgressionChanceMultiplier(PartyActionType action)
    {
        if (!float.IsFinite(ProgressionReferenceTime) || ProgressionReferenceTime <= 0)
        {
            throw new InvalidOperationException("Gathering progression requires a positive reference time.");
        }

        return GetGatheringActionTime(action) / ProgressionReferenceTime;
    }

    public float GetGatheringActionTime(PartyActionType action)
    {
        var duration = action switch
        {
            PartyActionType.Mine => MiningActionTime,
            PartyActionType.CutWood => WoodcuttingActionTime,
            PartyActionType.Hunt => HuntingActionTime,
            PartyActionType.Fish => FishingActionTime,
            PartyActionType.GatherHerbs => HerbGatheringActionTime,
            PartyActionType.Prospect => ProspectingActionTime,
            PartyActionType.TendStable => StableActionTime,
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

/// <summary>
/// In a resisted test the attacker rolls <see cref="HitRollRange"/> and the defender does not roll: its total is
/// <see cref="DefenseBase"/> plus its points.
/// </summary>
public sealed record CombatConfig(
    RollRange HitRollRange,
    int DefenseBase,
    float BaseCriticalMultiplier,
    TargetingConfig Targeting)
{
    public PowerTestConfig PowerTests { get; init; } = PowerTestConfig.Default;
    public float ChannelingProgressLossPercent { get; init; } = 20;
    public CastingSpeedConfig CastingSpeed { get; init; } = CastingSpeedConfig.Default;
    public PowerDelayConfig PowerDelay { get; init; } = PowerDelayConfig.Default;

    /// <summary>What a critical hit multiplies the damage by: the base plus <paramref name="criticalDamage"/>, a percentage (20 turns 1.5 into 1.7).</summary>
    public float GetCriticalMultiplier(float criticalDamage) => BaseCriticalMultiplier + criticalDamage / 100;
}

/// <summary>
/// The skill that resists powers is paired with <see cref="ResistanceAttributes"/> like in any other test. An effect a
/// power applies lasts its minimum duration plus <see cref="SecondsPerMarginPoint"/> for each point of margin of the test.
/// Its scaling parts are multiplied by 1 + points / <see cref="EffectScalingPoints"/>, where the points are the caster's in the
/// power's test skill and test attribute.
/// </summary>
public sealed record PowerTestConfig(IReadOnlyDictionary<SkillType, AttributeType> ResistanceAttributes, float SecondsPerMarginPoint,
    float EffectScalingPoints)
{
    public static PowerTestConfig Default { get; } = new(new Dictionary<SkillType, AttributeType>
    {
        [SkillType.ResistSpells] = AttributeType.Wisdom,
        [SkillType.Reflex] = AttributeType.Agility,
        [SkillType.Military] = AttributeType.Strength,
        [SkillType.Vigor] = AttributeType.Vitality,
        [SkillType.Awareness] = AttributeType.Intuition
    }, SecondsPerMarginPoint: 0.2f, EffectScalingPoints: 100);

    public bool IsValid() => float.IsFinite(SecondsPerMarginPoint) && SecondsPerMarginPoint > 0
        && float.IsFinite(EffectScalingPoints) && EffectScalingPoints > 0 && ResistanceAttributes is not null
        && PowerDefinition.Resistances.All(ResistanceAttributes.ContainsKey);

    public AttributeType GetResistanceAttribute(SkillType resistance) => ResistanceAttributes.TryGetValue(resistance, out var attribute)
        ? attribute
        : throw new InvalidOperationException($"Skill {resistance} has no attribute to resist powers.");

    public float GetDuration(float minimumDuration, float margin) => minimumDuration + margin * SecondsPerMarginPoint;

    /// <summary>What the scaling parts of an effect are multiplied by for a caster with these points in the power's test.</summary>
    public float GetEffectScaling(float casterPoints) => 1 + casterPoints / EffectScalingPoints;
}

public sealed record RollRange(int Min, int Max)
{
    public SkillTestConfig SkillTests { get; init; } = SkillTestConfig.Default;
    public CautiousConfig Cautious { get; init; } = CautiousConfig.Default;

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
