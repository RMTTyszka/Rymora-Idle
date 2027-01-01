using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Discovery;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Training;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.Core.Data;

public sealed record SaveData(
    string SaveVersion,
    DateTimeOffset SavedAtUtc,
    double PlayTimeSeconds,
    string? SelectedPartyId,
    string CurrentScreen,
    IReadOnlyList<PartySaveData> Parties,
    IReadOnlyList<CombatSaveData> ActiveCombats,
    IReadOnlyList<ActivityHistoryEntry>? ActivityHistory = null,
    bool AdvancedHistoryEnabled = false,
    CombatStatisticsSaveData? CombatStatistics = null,
    IReadOnlyList<GroundLootSaveData>? GroundLoot = null,
    IReadOnlyList<BestiaryEntry>? Bestiary = null,
    HouseSaveData? House = null,
    IReadOnlyList<string>? HousePermits = null)
{
    public const string CurrentVersion = "3";
}

/// <summary>The player's house: its tile, the finished type, what is being built, the storage and what it keeps.</summary>
public sealed record HouseSaveData(
    TilePositionSaveData Position,
    string? BuiltTypeId,
    HouseSiteSaveData? Site,
    IReadOnlyList<ItemSaveData>? Storage = null,
    IReadOnlyList<TamedAnimalSaveData>? KeptAnimals = null,
    IReadOnlyList<CreatureSaveData>? KeptMounts = null,
    IReadOnlyList<ItemSaveData>? Furniture = null,
    IReadOnlyList<Workshop>? Workstations = null,
    IReadOnlyList<GardenPlotSaveData>? Garden = null,
    IReadOnlyList<StableClockSaveData>? StableClocks = null);

/// <summary>The play time a kept creature started making its stable materials from.</summary>
public sealed record StableClockSaveData(string CreatureId, double SinceSeconds);

/// <summary>A seed planted in the garden: the herb it grows, the seed's level, the play time it was planted at and how many herbs were taken.</summary>
public sealed record GardenPlotSaveData(string HerbId, int SeedLevel, double PlantedAtSeconds, int Harvested = 0);

public sealed record HouseSiteSaveData(string TypeId, IReadOnlyList<HousePartSiteSaveData> Parts, Workshop? Workstation = null);

/// <summary>A part of a site: its progress and the materials waiting for it, the oldest first.</summary>
public sealed record HousePartSiteSaveData(HousePart Part, int Progress, IReadOnlyList<ItemSaveData>? Deposits = null);

public sealed record GroundLootSaveData(TilePositionSaveData Position, ItemSaveData Item, double ExpiresAtSeconds);

public sealed record CombatStatisticsSaveData(
    IReadOnlyList<CombatCount> EncountersFaced,
    IReadOnlyList<CombatCount> MonstersKilled);

public sealed record TilePositionSaveData(int X, int Y);

public sealed record PartySaveData(
    string PartyId,
    TilePositionSaveData Position,
    bool IsInCombat,
    IReadOnlyList<CreatureSaveData> Members,
    ActionQueueSaveData ActionQueue,
    AutomationSaveData Automation,
    float TravelSecondsSinceEncounterReset = 0,
    long Coins = 0,
    string? Name = null,
    float GatheringSecondsSinceEncounterReset = 0,
    bool CautiousMode = false,
    PartyPlan? Plan = null,
    bool MountedMode = false);

public sealed record CreatureSaveData(
    string Name,
    float Life,
    IReadOnlyDictionary<string, StatSaveData> Attributes,
    IReadOnlyDictionary<string, StatSaveData> Skills,
    IReadOnlyDictionary<string, StatSaveData> Properties,
    EquipmentSaveData Equipment,
    string? Id = null,
    IReadOnlyList<CombatStrategyRule>? CombatStrategy = null,
    CombatKnowledgeData? Knowledge = null,
    IReadOnlyList<ItemSaveData>? InventoryItems = null,
    string? ArchetypeId = null,
    IReadOnlyList<string>? KnownPlaceIds = null,
    int? SpiritPoints = null,
    double PassiveSpiritRecoverySeconds = 0,
    double PassiveLifeRecoverySeconds = 0,
    IReadOnlyDictionary<PropertyType, float>? InnateBonuses = null,
    CreatureTraits? Traits = null,
    string? RaceId = null,
    string? TemplateId = null,
    MonsterRankProfile? Rank = null,
    IReadOnlyList<LastingEffectSaveData>? LastingEffects = null,
    TamedAnimalSaveData? Companion = null,
    bool PointsExcludeBonuses = false,
    IReadOnlyDictionary<AttributeType, float>? OwnAttributeBonuses = null,
    IReadOnlyDictionary<SkillType, float>? OwnSkillBonuses = null,
    IReadOnlyDictionary<string, float>? PowerCooldowns = null,
    IReadOnlyDictionary<string, int>? GossipProgress = null,
    CreatureSaveData? Mount = null,
    bool PrioritizesMountInventory = false,
    Sex? Sex = null);

/// <summary>The animal a hero tamed: the creature as it stands and the terrain it was tamed on.</summary>
public sealed record TamedAnimalSaveData(CreatureSaveData Creature, TerrainType Terrain, string? TrainingFocus = null, int TrainingProgress = 0);

/// <summary>An effect a hero carries beyond combat: which effect of the catalog, how much play time it has left, how long it has lasted and whether an elixir gave it.</summary>
public sealed record LastingEffectSaveData(string EffectId, float RemainingSeconds, float ElapsedSeconds = 0, bool Elixir = false, BonusType? Bonus = null);

/// <summary>A saved stat is only its points: the divisor that turns them into a value is a rule, read from the config.</summary>
public sealed record StatSaveData(float Points);

public sealed record EquipmentSaveData(
    WeaponInstance? MainHand,
    WeaponInstance? Offhand,
    ArmorInstance? Chest,
    IReadOnlyList<SlottedEquipmentInstance>? AdditionalItems = null,
    IReadOnlyList<WeaponInstance>? ExtraMainHands = null)
{
    public static EquipmentSaveData Empty { get; } = new(null, null, null);
}

public sealed record ItemSaveData(string Name, int Level, float Weight, int Quantity, string Id = "", MaterialKind? Kind = null, string? Material = null,
    ItemUses? Uses = null, bool Locked = false, IReadOnlyList<ItemBatchSaveData>? Batches = null);

public sealed record ItemBatchSaveData(int Quantity, double AcquiredAtSeconds);

public sealed record ActionQueueSaveData(
    PartyActionStateSaveData? Current,
    IReadOnlyList<PartyActionRequestSaveData> Pending);

public sealed record PartyActionStateSaveData(
    PartyActionRequestSaveData Request,
    float CurrentTime,
    double PassedTime,
    int ExecutedCount,
    bool Started,
    float? CautiousSpeed = null,
    int ConsecutiveFailures = 0,
    double? ExplorationSecondsSinceReset = null,
    ExplorationProgressSaveData? Exploration = null,
    RestShelterSaveData? Shelter = null);

/// <summary>The shelter a Rest outside a Safe place runs under: the item and the level its reduction is read from.</summary>
public sealed record RestShelterSaveData(string ItemId, int Level);

/// <summary>The level an Explore run reached and its victories toward that level's boss.</summary>
public sealed record ExplorationProgressSaveData(int LevelIndex, int Victories, int? VictoriesBeforeBoss);

public sealed record PartyActionRequestSaveData(
    string ActionType,
    string EndType,
    float TimeToExecute,
    int? LimitCount,
    float? EndTime,
    string? ItemName,
    int? ItemLevel,
    float? ItemWeight,
    TilePositionSaveData? Destination,
    IReadOnlyList<TilePositionSaveData> Path,
    string? AutomationActionId,
    bool IsDirectGathering = false,
    IReadOnlyList<float>? TravelStepTimes = null,
    string? RecordingId = null,
    TilePositionSaveData? TravelOrigin = null,
    string? TravelPurpose = null,
    OutboundTravelProgress? OutboundProgress = null,
    bool Cautious = false,
    string? ItemId = null,
    TrainingLesson? Lesson = null,
    CraftingOrder? Crafting = null,
    string? HeroId = null,
    bool Mounted = false);

public sealed record AutomationSaveData(
    MacroRecordingSaveData? Recording,
    IReadOnlyList<PartyMacroSaveData> Macros,
    PartyProgramSaveData Program,
    ProgramRunnerSaveData Runner)
{
    public static AutomationSaveData Empty { get; } = new(
        Recording: null,
        Macros: Array.Empty<PartyMacroSaveData>(),
        Program: new PartyProgramSaveData("Once", 1, null, 0, Array.Empty<ProgramStepSaveData>()),
        Runner: ProgramRunnerSaveData.Idle);
}

public sealed record MacroRecordingSaveData(
    string Id,
    int NextActionNumber,
    IReadOnlyList<MacroActionSaveData> Actions);

public sealed record PartyMacroSaveData(
    string Id,
    string Name,
    IReadOnlyList<MacroActionSaveData> Actions);

/// <summary>
/// An action of a macro. Saves made before macros and plans shared their steps have no <paramref name="Step"/>: the fields from
/// <paramref name="Kind"/> on describe it, and <see cref="FormerMacroAction"/> reads them.
/// </summary>
public sealed record MacroActionSaveData(
    string Id,
    RepeatPolicySaveData? Repeat,
    PartyPlanStep? Step = null,
    string? Kind = null,
    TilePositionSaveData? Destination = null,
    string? ItemName = null,
    int? ItemLevel = null,
    float? ItemWeight = null,
    bool Cautious = false,
    string? ItemId = null,
    IReadOnlyList<BackpackConditionSaveData>? Conditions = null,
    string? HeroId = null);

public sealed record BackpackConditionSaveData(string Kind, float Value);

public sealed record RepeatPolicySaveData(string Mode, int? RepeatCount, float? Seconds);

public sealed record PartyProgramSaveData(
    string RepeatMode,
    int? RepeatCount,
    float? RepeatSeconds,
    int NextStepNumber,
    IReadOnlyList<ProgramStepSaveData> Steps);

public sealed record ProgramStepSaveData(
    string Id,
    string MacroId,
    RepeatPolicySaveData Repeat);

public sealed record ProgramRunnerSaveData(
    string State,
    string? ErrorMessage,
    IReadOnlyList<MacroActionSaveData> CurrentMacroActions,
    MacroActionSaveData? CurrentAction,
    int ProgramStepIndex,
    int MacroActionIndex,
    int StepIteration,
    int ProgramIteration,
    int ActionIteration,
    double ProgramElapsedSeconds,
    double StepElapsedSeconds,
    double ActionElapsedSeconds,
    string? CurrentExecutionId)
{
    public static ProgramRunnerSaveData Idle { get; } = new(
        State: "Idle",
        ErrorMessage: null,
        CurrentMacroActions: Array.Empty<MacroActionSaveData>(),
        CurrentAction: null,
        ProgramStepIndex: 0,
        MacroActionIndex: 0,
        StepIteration: 0,
        ProgramIteration: 0,
        ActionIteration: 0,
        ProgramElapsedSeconds: 0,
        StepElapsedSeconds: 0,
        ActionElapsedSeconds: 0,
        CurrentExecutionId: null);
}

public sealed record CombatSaveData(
    string PartyId,
    string State,
    IReadOnlyList<HeroCombatantSaveData> Heroes,
    IReadOnlyList<MonsterCombatantSaveData> Monsters,
    string? EncounterId = null);

public sealed record HeroCombatantSaveData(
    int MemberIndex,
    IReadOnlyList<WeaponCooldownSaveData> Cooldowns,
    CombatPowerCastSaveData? ActiveCast = null,
    IReadOnlyList<ActiveEffectSaveData>? ActiveEffects = null,
    bool IsCompanion = false,
    float PowerDelayRemaining = 0);

public sealed record ActiveEffectSaveData(
    string EffectId,
    float Scaling,
    float RemainingSeconds,
    float ElapsedSeconds,
    string? SourceCreatureId = null,
    BonusType? BonusType = null);

public sealed record CombatPowerCastSaveData(
    CombatPower Power,
    string TargetCreatureId,
    float RemainingSeconds,
    string? PowerId = null,
    string? ItemId = null);

public sealed record MonsterCombatantSaveData(
    CreatureSaveData Creature,
    IReadOnlyList<WeaponCooldownSaveData> Cooldowns,
    CombatPowerCastSaveData? ActiveCast = null,
    string? TemplateName = null,
    string? TemplateId = null,
    IReadOnlyList<ActiveEffectSaveData>? ActiveEffects = null,
    float PowerDelayRemaining = 0);

public sealed record WeaponCooldownSaveData(
    string Slot,
    WeaponInstance Weapon,
    float CurrentCooldown,
    float TotalCooldown)
{
    /// <summary>The slot of an extra main-hand weapon is this prefix followed by its position in the equipment.</summary>
    public const string ExtraMainHandSlotPrefix = "ExtraMainHand";
}
