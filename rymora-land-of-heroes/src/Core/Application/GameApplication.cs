using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Discovery;
using RymoraLandOfHeroes.Core.Economy;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Journal;
using RymoraLandOfHeroes.Core.Loot;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Training;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Application;

public sealed partial class GameApplication
{
    private readonly Dictionary<string, CombatInstance> _combats = new();
    private readonly Dictionary<string, Action<CombatEvent>> _killListeners = new();
    private readonly MonsterSheetBuilder _monsterSheets;
    private readonly Func<CreatureTemplate, int, Creature> _monsterFactory;
    private readonly IRandomSource _randomSource;
    private readonly IRandomSource _progressionRandomSource;
    private readonly IRandomSource _initiativeRandomSource;
    private readonly IRandomSource _powerDelayRandomSource;
    private readonly SkillTester _skillTests;
    private readonly SkillTester _gatheringAndCraftingTests;
    private readonly ItemCatalog _items;
    private readonly EquipmentCatalog _equipment;
    private readonly IMonsterDrops _monsterDrops;
    private readonly LootRoller _lootRoller;
    private readonly LootDistributor _lootDistributor;
    private int _nextRecordingNumber;

    public GameApplication(
        WorldState world,
        IEnumerable<GameParty> parties,
        GameConfig config,
        Func<CreatureTemplate, int, Creature> monsterFactory,
        IRandomSource? randomSource = null,
        double playTimeSeconds = 0,
        IRandomSource? progressionRandomSource = null,
        IRandomSource? initiativeRandomSource = null,
        PowerCatalog? powers = null,
        IReadOnlyList<CraftingRecipe>? recipes = null,
        CombatValueCatalog? combatValues = null,
        EffectCatalog? effects = null,
        ItemCatalog? items = null,
        IMonsterDrops? monsterDrops = null,
        EquipmentCatalog? equipment = null,
        IRandomSource? powerDelayRandomSource = null)
    {
        if (!double.IsFinite(playTimeSeconds) || playTimeSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(playTimeSeconds), "Play time must be finite and non-negative.");
        }

        config.Validate();
        powers ??= PowerCatalog.Default;
        effects ??= EffectCatalog.Empty;
        powers.ValidateEffects(effects);
        combatValues ??= new CombatValueCatalog(config.CombatStrategy.LifePercents, [], effects.All, powers.All);
        config.ValidateStartingKnowledge(combatValues);

        recipes ??= [];
        if (recipes.Any(recipe => recipe is null || !recipe.IsValid())
            || recipes.DistinctBy(recipe => recipe.EquipmentId, StringComparer.OrdinalIgnoreCase).Count() != recipes.Count)
        {
            throw new ArgumentException("Crafting recipes must be valid and craft different equipment.", nameof(recipes));
        }

        if (recipes.Any(recipe => CraftingRecipe.IsProcessingId(recipe.EquipmentId)))
        {
            throw new ArgumentException("Equipment cannot use an id reserved for material processing.", nameof(recipes));
        }

        World = world;
        Recipes = recipes;
        CraftingRecipes = [.. recipes, .. CraftingRecipe.Processing(config)];
        Parties = new PartyRegistry(parties);
        Config = config;
        Ground = new LootGround(config.GroundLootLifetimeSeconds);
        Powers = powers;
        Effects = effects;
        CombatValues = combatValues;
        UI = new UIState();
        _monsterFactory = monsterFactory;
        _randomSource = randomSource ?? new SystemRandomSource();
        _progressionRandomSource = progressionRandomSource ?? new SystemRandomSource();
        _initiativeRandomSource = initiativeRandomSource ?? new SystemRandomSource();
        _powerDelayRandomSource = powerDelayRandomSource ?? new SystemRandomSource();
        _skillTests = new SkillTester(config.SkillTests, _randomSource, _progressionRandomSource);
        _gatheringAndCraftingTests = new SkillTester(config.SkillTests, _randomSource, _progressionRandomSource, config.SkillTests.GatheringAndCrafting);
        _items = items ?? ItemCatalog.Empty;
        _equipment = equipment ?? EquipmentCatalog.Empty;
        Pricing = new ItemPricing(config.Selling, world.RareMaterials, CraftingRecipes, _items);
        _monsterDrops = monsterDrops ?? NoMonsterDrops.Instance;
        _monsterSheets = new MonsterSheetBuilder(config.Bestiary, powers);
        _lootRoller = new LootRoller(_randomSource);
        _lootDistributor = new LootDistributor(config.Carrying);
        PlayTimeSeconds = playTimeSeconds;
        TeachHeroesTheStartPlace();
    }

    public WorldState World { get; }
    public PartyRegistry Parties { get; }
    public UIState UI { get; }
    public GameConfig Config { get; }
    public PowerCatalog Powers { get; }
    public EffectCatalog Effects { get; }
    public CombatValueCatalog CombatValues { get; }
    /// <summary>The equipment recipes from the content.</summary>
    public IReadOnlyList<CraftingRecipe> Recipes { get; }

    /// <summary>Everything workshops make: the equipment recipes and material processing, such as smelting ingots.</summary>
    public IReadOnlyList<CraftingRecipe> CraftingRecipes { get; }
    public ItemPricing Pricing { get; }

    /// <summary>The loot nobody could carry, lying where the combat was won.</summary>
    public LootGround Ground { get; }
    public ActivityHistory ActivityHistory { get; } = new();
    public CombatStatistics CombatStatistics { get; } = new();
    public Bestiary Bestiary { get; } = new();
    public IReadOnlyDictionary<string, CombatInstance> ActiveCombats => _combats;
    public double PlayTimeSeconds { get; private set; }

    /// <summary>Where every roll of the game is kept for balance analysis. The game keeps none until one is given.</summary>
    public IRollJournal RollJournal { get; set; } = NullRollJournal.Instance;

    public void SetAdvancedHistoryEnabled(bool enabled)
    {
        if (!ActivityHistory.SetAdvancedEnabled(enabled))
        {
            return;
        }

        foreach (var (partyId, combat) in _combats)
        {
            combat.RollObserver = CreateRollRecorder(Parties.Get(partyId));
        }
    }

    /// <summary>Replaces a hero's strategy. Every rule must use only powers, conditions and values the hero knows.</summary>
    public void SetCombatStrategy(Creature hero, IEnumerable<CombatStrategyRule> rules)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(rules);
        if (!Parties.All.Any(party => party.Members.Contains(hero)))
        {
            throw new ArgumentException($"Creature {hero.Name} is not a hero of any party.", nameof(hero));
        }

        var strategy = rules.ToArray();
        if (strategy.Any(rule => rule is null || !rule.IsValid() || !hero.Knowledge.Allows(rule, Powers)))
        {
            throw new InvalidOperationException($"Hero {hero.Name} does not know everything this strategy uses.");
        }

        hero.SetCombatStrategy(strategy);
    }

    /// <summary>
    /// The hero who knows the power, when only one hero at a time can know it; null when nobody does or the power is
    /// repeatable.
    /// </summary>
    public Creature? FindPowerHolder(string powerId) => Powers.IsKnownByOneHero(powerId)
        ? Parties.All.SelectMany(party => party.Members).FirstOrDefault(hero => hero.Knowledge.KnowsPower(powerId))
        : null;

    public AnimaStoneLearning? GetAnimaStoneLearning(string? itemId) =>
        !string.IsNullOrWhiteSpace(itemId) && _items.TryGet(itemId, out var item) ? item.AnimaStone : null;

    public bool CanLearnFromAnimaStone(Creature hero, string? itemId) =>
        FindUsableAnimaStone(hero, itemId) is not null;

    public bool TryLearnFromAnimaStone(Creature hero, string? itemId)
    {
        if (FindUsableAnimaStone(hero, itemId) is not { } usable
            || !hero.Inventory.RemoveItem(usable.Stack.Id, usable.Stack.Level, usable.Learning.RequiredQuantity))
        {
            return false;
        }

        hero.Knowledge.LearnPower(usable.Learning.PowerId, Powers);
        return true;
    }

    private (Item Stack, AnimaStoneLearning Learning)? FindUsableAnimaStone(Creature hero, string? itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId) || !_items.TryGet(itemId, out var stone) || stone.AnimaStone is not { } learning
            || !hero.IsAlive || FindParty(hero) is null
            || !Powers.Contains(learning.PowerId) || FindPowerHolder(learning.PowerId) is not null)
        {
            return null;
        }

        var stack = hero.Inventory.Items.FirstOrDefault(item => item.Level == stone.Level
            && item.Quantity >= learning.RequiredQuantity && string.Equals(item.Id, stone.Id, StringComparison.OrdinalIgnoreCase));
        if (stack is null)
        {
            return null;
        }

        // A paid lesson already in progress must be able to finish without teaching the power to a second hero.
        var beingTaught = Parties.All.Any(party => string.Equals(
            party.ActionQueue.CurrentOrNextRequest?.Lesson?.Technique.PowerId, learning.PowerId, StringComparison.OrdinalIgnoreCase));
        return beingTaught ? null : (stack, learning);
    }

    /// <summary>
    /// Outside combat, a hero gives up a power for free and at once. Its strategy rules that use the power are removed,
    /// and the power can be taught again to this hero or to another one. Returns whether the hero gave up the power.
    /// </summary>
    public bool UnlearnPower(Creature hero, string powerId)
    {
        ArgumentNullException.ThrowIfNull(hero);
        var party = FindParty(hero) ?? throw new ArgumentException($"Creature {hero.Name} is not a hero of any party.", nameof(hero));
        return !party.IsInCombat && hero.UnlearnPower(powerId, Powers);
    }

    /// <summary>
    /// Outside combat, the player turns a known passive power of a hero or an animal on. The active power of the same category, if
    /// any, is turned off. Returns whether the power is now active.
    /// </summary>
    public bool ActivatePassivePower(Creature fighter, string powerId) =>
        CanChangePassives(fighter) && fighter.ActivatePassive(powerId, Powers);

    /// <summary>Outside combat, the player turns a passive power of a hero or an animal off. Returns whether it was active.</summary>
    public bool DeactivatePassivePower(Creature fighter, string powerId) =>
        CanChangePassives(fighter) && fighter.DeactivatePassive(powerId);

    private bool CanChangePassives(Creature fighter)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        var party = Parties.All.FirstOrDefault(candidate => candidate.Fighters.Contains(fighter))
            ?? throw new ArgumentException($"Creature {fighter.Name} is not a fighter of any party.", nameof(fighter));
        return !party.IsInCombat;
    }

    public SaveData CreateSaveData(DateTimeOffset savedAtUtc)
    {
        return SaveSnapshotBuilder.Create(this, savedAtUtc);
    }

    public bool SetCautiousMode(string partyId, bool enabled)
    {
        if (!Parties.TryGet(partyId, out var party))
        {
            return false;
        }

        party.CautiousMode = enabled;
        return true;
    }

    public void SelectParty(string partyId)
    {
        Parties.Select(partyId);
        UI.SelectedPartyId = partyId;
        SyncScreen();
    }

    public bool CanMoveHero(string sourcePartyId, Creature hero, string targetPartyId) =>
        CheckHeroMove(sourcePartyId, hero, targetPartyId).Refusal == HeroMoveRefusal.None;

    /// <summary>
    /// Why a hero can't move between two parties right now: the location is checked first, then each party's activity.
    /// An empty party has no location, so any hero can join it.
    /// </summary>
    public HeroMoveCheck CheckHeroMove(string sourcePartyId, Creature hero, string targetPartyId)
    {
        if (sourcePartyId == targetPartyId || !Parties.TryGet(sourcePartyId, out var source)
            || !Parties.TryGet(targetPartyId, out var target) || !source.Members.Contains(hero))
        {
            return new HeroMoveCheck(HeroMoveRefusal.Invalid, null);
        }

        if (target.HasHero && source.Position != target.Position)
        {
            return new HeroMoveCheck(HeroMoveRefusal.DifferentLocation, null);
        }

        return BusyRefusal(source) is { } sourceBusy ? new HeroMoveCheck(sourceBusy, source.Id)
            : BusyRefusal(target) is { } targetBusy ? new HeroMoveCheck(targetBusy, target.Id)
            : hero.Companion is not null && target.IsAnimalOwned ? new HeroMoveCheck(HeroMoveRefusal.AnimalLimit, target.Id)
            : new HeroMoveCheck(HeroMoveRefusal.None, null);
    }

    public bool MoveHero(string sourcePartyId, Creature hero, string targetPartyId)
    {
        if (!CanMoveHero(sourcePartyId, hero, targetPartyId))
        {
            return false;
        }

        var source = Parties.Get(sourcePartyId);
        var target = Parties.Get(targetPartyId);
        RecordActivity(source, ActivityEventKind.HeroLeftParty, subject: source.Name, actor: hero);
        source.RemoveMember(hero);
        if (!target.HasHero)
        {
            target.Position = source.Position;
        }

        ShareKnownPlaces(target.Members.Append(hero));
        target.AddMember(hero);
        RecordActivity(target, ActivityEventKind.HeroJoinedParty, subject: target.Name, actor: hero);

        if (!source.IsAlive)
        {
            var previous = source.Automation.Runner.State;
            HandlePartyDeath(source);
            RecordProgramTransition(source, previous);
        }

        PromoteLivingLeader(source);
        PromoteLivingLeader(target);
        if (Parties.Selected == source && !source.HasHero)
        {
            SelectParty(target.Id);
        }
        return true;
    }

    public bool CanSetPartyLeader(string partyId, Creature hero) => Parties.TryGet(partyId, out var party)
        && CanChangePartyMembers(party) && hero.IsAlive && party.Leader != hero && party.Members.Contains(hero);

    public bool SetPartyLeader(string partyId, Creature hero)
    {
        if (!CanSetPartyLeader(partyId, hero))
        {
            return false;
        }

        SetPartyLeader(Parties.Get(partyId), hero);
        return true;
    }

    private static bool CanChangePartyMembers(GameParty party) => BusyRefusal(party) is null;

    private static HeroMoveRefusal? BusyRefusal(GameParty party) =>
        party.IsInCombat ? HeroMoveRefusal.InCombat
        : party.IsTraveling ? HeroMoveRefusal.Traveling
        : party.IsTraining ? HeroMoveRefusal.Training
        : null;

    private void SetPartyLeader(GameParty party, Creature hero)
    {
        party.SetLeader(hero);
        RecordActivity(party, ActivityEventKind.PartyLeaderChanged, subject: party.Name, actor: hero);
    }

    private void PromoteLivingLeader(GameParty party)
    {
        if (party.Leader is { IsAlive: false } && party.Members.FirstOrDefault(member => member.IsAlive) is { } survivor)
        {
            SetPartyLeader(party, survivor);
        }
    }

    public void HandleInput(PlayerIntent intent)
    {
        switch (intent)
        {
            case SelectPartyIntent selectParty:
                SelectParty(selectParty.PartyId);
                break;
            case EnqueueActionIntent enqueueAction:
                EnqueueAction(enqueueAction.PartyId, enqueueAction.Request);
                break;
            case ExecuteMapActionIntent:
                throw new NotSupportedException("ExecuteMapActionIntent needs item/action parameters; use EnqueueActionIntent for now.");
            case StartRecordingMacroIntent startRecording:
                StartRecordingMacro(startRecording.PartyId);
                break;
            case SaveRecordingMacroIntent saveRecording:
                SaveRecordingMacro(saveRecording.PartyId, saveRecording.Name);
                break;
            case CancelRecordingMacroIntent cancelRecording:
                CancelRecordingMacro(cancelRecording.PartyId);
                break;
            case RecordMoveActionIntent recordMove:
                RecordMoveAction(recordMove.PartyId, recordMove.Target);
                break;
            case RecordGatherActionIntent recordGather:
                RecordGatherAction(recordGather.PartyId, recordGather.Target, recordGather.Kind, recordGather.ItemName, recordGather.ItemLevel, recordGather.ItemWeight, recordGather.ItemId);
                break;
            case PlayProgramIntent playProgram:
                PlayProgram(playProgram.PartyId);
                break;
            case PauseProgramIntent pauseProgram:
                PauseProgram(pauseProgram.PartyId);
                break;
            case StopProgramIntent stopProgram:
                StopProgram(stopProgram.PartyId);
                break;
            case AddMacroToProgramIntent addMacroToProgram:
                AddMacroToProgram(addMacroToProgram.PartyId, addMacroToProgram.MacroId, addMacroToProgram.Repeat);
                break;
            case MoveProgramStepIntent moveProgramStep:
                MoveProgramStep(moveProgramStep.PartyId, moveProgramStep.StepId, moveProgramStep.NewIndex);
                break;
            case RemoveProgramStepIntent removeProgramStep:
                RemoveProgramStep(removeProgramStep.PartyId, removeProgramStep.StepId);
                break;
            case RenameMacroIntent renameMacro:
                RenameMacro(renameMacro.PartyId, renameMacro.MacroId, renameMacro.Name);
                break;
            case RemoveMacroActionIntent removeMacroAction:
                RemoveMacroAction(removeMacroAction.PartyId, removeMacroAction.MacroId, removeMacroAction.ActionId);
                break;
            case MoveMacroActionIntent moveMacroAction:
                MoveMacroAction(moveMacroAction.PartyId, moveMacroAction.MacroId, moveMacroAction.ActionId, moveMacroAction.NewIndex);
                break;
            case SetMoveActionDestinationIntent setMoveActionDestination:
                SetMoveActionDestination(setMoveActionDestination.PartyId, setMoveActionDestination.MacroId, setMoveActionDestination.ActionId, setMoveActionDestination.Destination);
                break;
            case SetGatherActionRepeatIntent setGatherActionRepeat:
                SetGatherActionRepeat(setGatherActionRepeat.PartyId, setGatherActionRepeat.MacroId, setGatherActionRepeat.ActionId, setGatherActionRepeat.Repeat);
                break;
            case SetProgramRepeatIntent setProgramRepeat:
                SetProgramRepeat(setProgramRepeat.PartyId, setProgramRepeat.Repeat);
                break;
            case SetProgramStepRepeatIntent setProgramStepRepeat:
                SetProgramStepRepeat(setProgramStepRepeat.PartyId, setProgramStepRepeat.StepId, setProgramStepRepeat.Repeat);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(intent), "Unknown player intent.");
        }
    }

    public bool EnqueueAction(string partyId, PartyActionRequest request)
    {
        var party = Parties.Get(partyId);
        if (party.IsReturning || party.IsTraining || party.Plan?.Status == PartyPlanStatus.Running
            || request.TravelPurpose != TravelPurpose.Outbound
            || request.ActionType is PartyActionType.Train or PartyActionType.Craft or PartyActionType.Rest)
        {
            return false;
        }

        var prepared = PrepareAction(party, request);
        if (prepared is null)
        {
            return false;
        }

        party.ActionQueue.Enqueue(prepared);
        return true;
    }

    private void RecordActionStarted(GameParty party, PartyActionRequest request)
    {
        if (request.ActionType == PartyActionType.Travel && request.Path is { Count: > 0 }
            && request.TravelPurpose != TravelPurpose.ReturnToOrigin)
        {
            var kind = request.TravelPurpose == TravelPurpose.ManualSpiritToChurch
                ? ActivityEventKind.SpiritTravelStarted
                : ActivityEventKind.TravelStarted;
            RecordActivity(party, kind, position: request.Destination);
        }
        else if (request.AutomationActionId is null && GatheringAction.IsGathering(request.ActionType))
        {
            var kind = request.ActionType switch
            {
                PartyActionType.Mine => ActivityEventKind.MiningStarted,
                PartyActionType.Hunt => ActivityEventKind.HuntingStarted,
                PartyActionType.Fish => ActivityEventKind.FishingStarted,
                PartyActionType.GatherHerbs => ActivityEventKind.HerbGatheringStarted,
                PartyActionType.Prospect => ActivityEventKind.ProspectingStarted,
                _ => ActivityEventKind.WoodcuttingStarted
            };
            RecordActivity(party, kind, subject: World.DecidesGatheredMaterial(request.ActionType) ? null : request.ItemName,
                actor: ActingHero(party, request), materialKind: GatheringAction.For(request.ActionType).MaterialKind);
        }
        else if (request.ActionType == PartyActionType.Explore)
        {
            RecordActivity(party, ActivityEventKind.ExplorationStarted);
        }
    }

    public void ClearActionQueueForManualAction(string partyId)
    {
        var party = Parties.Get(partyId);
        if (party.IsReturning)
        {
            return;
        }

        if (party.Automation.Runner.State is ProgramRunnerState.Running
            or ProgramRunnerState.PauseRequested
            or ProgramRunnerState.Paused
            or ProgramRunnerState.StopRequested)
        {
            var previous = party.Automation.Runner.State;
            party.Automation.Runner.Fail("Program interrupted by manual action.");
            RecordProgramTransition(party, previous);
        }

        StopRunningPlan(party, "Plan interrupted by a manual action.");
        party.ActionQueue.Clear();
    }

    /// <summary>Hero <paramref name="heroId"/> gathers until stopped; the materials go to their backpack.</summary>
    public bool StartGatheringActivity(string partyId, string heroId, PartyActionType action, MaterialItem? material, bool cautious = false)
    {
        var duration = Config.Collection.GetGatheringActionTime(action);
        var party = Parties.Get(partyId);
        if (FindLivingMember(party, heroId) is not { } gatherer || !CanStartLocalActivity(party)
            || !CanGatherAt(party.Position, action, string.IsNullOrEmpty(material?.Id) ? material?.Name : material.Id, material?.Level)
            || material is not null && !CanCarry(gatherer, material.Weight))
        {
            return false;
        }

        ClearActionQueueForManualAction(partyId);
        party.ActionQueue.Enqueue(new PartyActionRequest(
            action, PartyActionEndType.UntilStopped, duration,
            ItemName: material?.Name, ItemLevel: material?.Level, ItemWeight: material?.Weight,
            IsDirectGathering: true, RecordingId: party.Automation.Recording?.Id, Cautious: cautious, ItemId: material?.Id, HeroId: gatherer.Id));
        return true;
    }

    public bool StartCombatActivity(string partyId, EncounterTemplate encounter)
    {
        var party = Parties.Get(partyId);
        if (!CanStartLocalActivity(party))
        {
            return false;
        }

        var localEncounter = World.GetEncounters(party.Position, EncounterContext.Travel).FirstOrDefault(option => option.Id == encounter.Id);
        if (localEncounter is null)
        {
            return false;
        }

        StartCombat(partyId, DrawCreatures(party, localEncounter));
        ClearActionQueueForManualAction(partyId);
        return true;
    }

    public bool StartExplorationActivity(string partyId)
    {
        var party = Parties.Get(partyId);
        if (!CanStartLocalActivity(party) || !CanExploreCurrentPlace(party) || Config.Carrying.IsImmobile(party.Fighters)
            || party.ActionQueue.CurrentOrNextRequest?.ActionType == PartyActionType.Explore)
        {
            return false;
        }

        ClearActionQueueForManualAction(partyId);
        party.ActionQueue.Enqueue(new PartyActionRequest(PartyActionType.Explore, PartyActionEndType.UntilStopped, Config.EncounterInterval));
        return true;
    }

    public bool StartRestingActivity(string partyId)
    {
        var party = Parties.Get(partyId);
        if (!CanStartLocalActivity(party) || !World.IsSafe(party.Position)
            || party.ActionQueue.CurrentOrNextRequest?.ActionType == PartyActionType.Rest)
        {
            return false;
        }

        ClearActionQueueForManualAction(partyId);
        party.ActionQueue.Enqueue(new PartyActionRequest(PartyActionType.Rest, PartyActionEndType.UntilStopped,
            Config.Recovery.RestSpirit.IntervalSeconds));
        return true;
    }

    public float GetExplorationEncounterChance(string partyId)
    {
        var party = Parties.Get(partyId);
        if (!CanExploreCurrentPlace(party))
        {
            return 0;
        }

        var baseChance = GetExplorationBaseChance(party.ActionQueue.Current);
        return World.GetEncounterProbability(party.Position, baseChance, Config.EncounterPolicy, EncounterContext.Exploration);
    }

    public bool CanExploreCurrentPlace(string partyId) => CanExploreCurrentPlace(Parties.Get(partyId));

    private bool CanExploreCurrentPlace(GameParty party) => CanExplorePlace(party, party.Position);

    public bool CanExplorePlace(string partyId, TilePosition position) => CanExplorePlace(Parties.Get(partyId), position);

    private bool CanExplorePlace(GameParty party, TilePosition position) => KnowsPlace(party.Id, position)
        && World.IsWalkable(position)
        && World.GetEncounters(position, EncounterContext.Exploration).Count > 0;

    /// <summary>Sells items <paramref name="seller"/> carries; the coins go to their group.</summary>
    public bool SellItem(string partyId, Creature seller, string itemName, int itemLevel, int quantity)
    {
        var party = Parties.Get(partyId);
        var soldItem = seller.Inventory.GetItem(itemName, itemLevel);
        if (!TrySellItem(party, seller, itemName, itemLevel, quantity))
        {
            return false;
        }

        party.Automation.Recording?.RecordCompletedSale(party.Position, itemName, itemLevel, soldItem?.Id);
        return true;
    }

    private bool TrySellItem(GameParty party, Creature seller, string itemName, int itemLevel, int quantity)
    {
        var item = seller.Inventory.GetItem(itemName, itemLevel);
        if (quantity <= 0 || item is null || item.Locked || !CanStartLocalActivity(party) || FindBuyer(party.Position, item) is null)
        {
            return false;
        }

        var coins = Pricing.GetPrice(item, quantity);
        if (!party.ExchangeItemsForCoins(seller, itemName, itemLevel, quantity, coins))
        {
            return false;
        }

        RecordActivity(party, ActivityEventKind.ItemSold, subject: item.Name, quantity: quantity, coins: coins, actor: seller,
            material: item.Material, materialKind: item.Kind);
        return true;
    }

    /// <summary>Locks or unlocks every unit of a stack: a locked stack cannot be sold or discarded, but can be handed to another hero.</summary>
    public bool SetItemLocked(Creature hero, string itemName, int itemLevel, bool locked) =>
        hero.Inventory.SetLocked(itemName, itemLevel, locked);

    /// <summary>Throws away units of an unlocked stack a hero carries.</summary>
    public bool DiscardItem(string partyId, Creature hero, string itemName, int itemLevel, int quantity)
    {
        var party = Parties.Get(partyId);
        if (!party.Members.Contains(hero) || !CanExchangeItems(party) || hero.Inventory.GetItem(itemName, itemLevel) is not { Locked: false } item
            || !hero.Inventory.RemoveItem(itemName, itemLevel, quantity))
        {
            return false;
        }

        RecordActivity(party, ActivityEventKind.ItemDiscarded, subject: item.Name, quantity: quantity, actor: hero);
        return true;
    }

    private void DiscardBatches(GameParty party, Creature hero, BackpackDiscard discard)
    {
        var item = discard.Item;
        if (hero.Inventory.RemoveBatches(string.IsNullOrEmpty(item.Id) ? item.Name : item.Id, item.Level, discard.Batches))
        {
            RecordActivity(party, ActivityEventKind.ItemDiscarded, subject: item.Name, quantity: discard.Quantity, actor: hero);
        }
    }

    /// <summary>
    /// Adds an Empty backpack step to the macro being recorded. Nothing is thrown away now: the step discards, from every hero
    /// of the group, the stacks that satisfy all the conditions (locked stacks stay) each time the macro runs. Emptying a
    /// backpack exists only as a macro step.
    /// </summary>
    public void RecordEmptyBackpackAction(string partyId, IReadOnlyList<BackpackCondition> conditions) =>
        RequireRecording(partyId).RecordEmptyBackpack(BackpackEmptying.Validate(conditions));

    private void DiscardMatching(GameParty party, IReadOnlyList<BackpackCondition> conditions)
    {
        foreach (var hero in party.Members)
        {
            foreach (var discard in BackpackEmptying.Plan(hero.Inventory, conditions, PlayTimeSeconds))
            {
                DiscardBatches(party, hero, discard);
            }
        }
    }

    /// <summary>The merchant at <paramref name="position"/> who buys <paramref name="item"/>, when it is worth anything.</summary>
    public MerchantDefinition? FindBuyer(TilePosition position, Item item) =>
        Pricing.GetUnitPrice(item) > 0 ? World.FindBuyer(position, item) : null;

    /// <summary>Heroes in the same place can hand items to each other while neither group is fighting or traveling.</summary>
    public bool CanTransferItems(Creature giver, Creature receiver) =>
        giver != receiver && FindParty(giver) is { } from && FindParty(receiver) is { } to
        && from.Position == to.Position && CanExchangeItems(from) && CanExchangeItems(to);

    public bool TransferItem(Creature giver, Creature receiver, string itemName, int itemLevel, int quantity)
    {
        if (quantity <= 0 || !CanTransferItems(giver, receiver) || giver.Inventory.GetItem(itemName, itemLevel) is not { } item
            || giver.Inventory.TakeItem(itemName, itemLevel, quantity) is not { } taken)
        {
            return false;
        }

        receiver.Inventory.AddItem(item.WithQuantity(quantity), taken);
        SyncScreen();
        return true;
    }

    /// <summary>The heroes, in this group and in other groups at the same place, who can receive items from <paramref name="giver"/>.</summary>
    public IReadOnlyList<Creature> GetItemReceivers(Creature giver) =>
        Parties.All.SelectMany(party => party.Members).Where(hero => CanTransferItems(giver, hero)).ToArray();

    private GameParty? FindParty(Creature hero) => Parties.All.FirstOrDefault(party => party.Members.Contains(hero));

    private static bool CanExchangeItems(GameParty party) => !party.IsInCombat && !party.IsTraveling;

    /// <summary>How the weight each hero carries affects them.</summary>
    public Encumbrance GetEncumbrance(Creature hero) => Config.Carrying.GetEncumbrance(hero);

    public float GetCarryingCapacity(Creature hero) => Config.Carrying.GetCapacity(hero);

    public bool CanCarry(Creature hero, float addedWeight) => Config.Carrying.CanCarry(hero, addedWeight);

    /// <summary>
    /// Whether <paramref name="hero"/> could take at least one of the materials this gathering can bring at the tile: the check
    /// that ends a gathering when the backpack is full. A tile that names no materials never blocks.
    /// </summary>
    public bool CanCarryGathered(Creature hero, TilePosition position, PartyActionType action) =>
        World.GetGatheringMaterials(position, action) is not { Count: > 0 } materials
        || materials.Any(material => CanCarry(hero, material.Weight));

    /// <summary>A group cannot travel or explore while one of its heroes carries more than they can.</summary>
    public bool IsOverloaded(string partyId) => Config.Carrying.IsImmobile(Parties.Get(partyId).Fighters);

    public PartyActionRequest? PlanTravelActivity(string partyId, TilePosition destination) =>
        PlanTravelFrom(Parties.Get(partyId).Position, destination);

    public PartyActionRequest? PreviewTravelActivity(string partyId, TilePosition destination) =>
        PlanTravelFrom(GetActivityPosition(partyId), destination);

    private PartyActionRequest? PlanTravelFrom(TilePosition origin, TilePosition destination)
    {
        var request = new PartyActionRequest(
            PartyActionType.Travel, PartyActionEndType.ByCount, Config.Travel.ActionTime, Destination: destination);
        return PrepareTravel(origin, request, useTerrainTiming: true);
    }

    public bool StartTravelActivity(string partyId, TilePosition destination, bool cautious = false)
    {
        var party = Parties.Get(partyId);
        if (party.IsDefeated)
        {
            if (party.IsInCombat || party.ActionQueue.CurrentOrNextRequest?.TravelPurpose == TravelPurpose.ManualSpiritToChurch
                || !World.HasChurch(destination) || PlanTravelActivity(partyId, destination) is not { } spiritTravel)
            {
                return false;
            }

            var previous = party.Automation.Runner.State;
            HandlePartyDeath(party);
            RecordProgramTransition(party, previous);
            party.ActionQueue.Enqueue(spiritTravel with { TravelPurpose = TravelPurpose.ManualSpiritToChurch });
            return true;
        }

        if (!CanStartLocalActivity(party) || Config.Carrying.IsImmobile(party.Fighters)
            || PlanTravelActivity(partyId, destination) is not { } travel)
        {
            return false;
        }

        ClearActionQueueForManualAction(partyId);
        party.ActionQueue.Enqueue(travel with { RecordingId = party.Automation.Recording?.Id, Cautious = cautious });
        return true;
    }

    private static bool CanStartLocalActivity(GameParty party) =>
        party.CanRunMapActions && !party.IsTraveling && !party.IsTraining;

    /// <summary>Heroes who join in one group each learn the places the others know.</summary>
    private static void ShareKnownPlaces(IEnumerable<Creature> heroes)
    {
        var group = heroes.ToArray();
        var known = group.SelectMany(hero => hero.KnownPlaceIds).ToArray();
        foreach (var hero in group)
        {
            hero.LearnPlaces(known);
        }
    }

    private void TeachHeroesTheStartPlace()
    {
        if (World.StartPlace is not { } start)
        {
            return;
        }

        foreach (var hero in Parties.All.SelectMany(party => party.Members))
        {
            hero.LearnPlaces([start.Id]);
        }
    }

    public bool KnowsPlace(string partyId, TilePosition position) =>
        World.FindPlace(position) is { } place && Parties.Get(partyId).Members.Any(hero => hero.KnowsPlace(place.Id));

    public string? Gossip(string partyId, string tavernId)
    {
        var party = Parties.Get(partyId);
        var tavern = World.GetTaverns(party.Position).FirstOrDefault(tavern =>
            string.Equals(tavern.Id, tavernId, StringComparison.OrdinalIgnoreCase));
        if (!CanStartLocalActivity(party) || tavern?.Gossips is not { Count: > 0 } gossips)
        {
            return null;
        }

        var hero = party.Leader!;
        var test = _skillTests.Roll(hero, SkillType.Persuasion, TrainingConfig.TestLevel, RollKind.Gossip,
            CreateRollRecorder(party), tavern.Name, Config.Training.ProgressionLevel);
        if (!test.Passed)
        {
            return null;
        }

        var gossip = gossips[_randomSource.NextInclusive(0, gossips.Count - 1)];
        foreach (var member in party.Members)
        {
            member.LearnPlaces(gossip.PlaceIds ?? []);
        }

        return gossip.Text;
    }

    public IReadOnlyList<MasterDefinition> GetMasters(string partyId) => World.GetMasters(Parties.Get(partyId).Position);

    /// <summary>A hero of the group trains, one technique at a time, paying up front with the group's coins.</summary>
    public TrainingAvailability GetTrainingAvailability(string partyId, string heroId, string masterId, string techniqueId)
    {
        var party = Parties.Get(partyId);
        if (FindTechnique(party.Position, masterId, techniqueId) is not { Technique: var technique })
        {
            return TrainingAvailability.Unavailable;
        }
        if (technique.PowerId is { } exclusiveId && Powers.Find(exclusiveId) is { Owner: not null })
        {
            return TrainingAvailability.Unavailable;
        }
        if (FindTrainee(party, heroId) is not { IsAlive: true } trainee)
        {
            return TrainingAvailability.HeroUnavailable;
        }
        if (technique.IsKnownBy(trainee.Knowledge))
        {
            return TrainingAvailability.AlreadyKnown;
        }
        if (technique.PowerId is { } powerId && FindPowerHolder(powerId) is not null)
        {
            return TrainingAvailability.PowerKnownByOtherHero;
        }
        if (!CanStartLocalActivity(party))
        {
            return TrainingAvailability.PartyBusy;
        }
        if (IsMasterTraining(masterId))
        {
            return TrainingAvailability.MasterBusy;
        }

        return party.Coins < technique.Price ? TrainingAvailability.NotEnoughCoins : TrainingAvailability.Available;
    }

    /// <summary>A master trains one hero at a time, whichever party the hero belongs to.</summary>
    private bool IsMasterTraining(string masterId) =>
        Parties.All.Any(party => party.ActionQueue.CurrentOrNextRequest?.Lesson is { } lesson
            && string.Equals(lesson.MasterId, masterId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Progress the hero adds on average with each training test; 0 when the hero is not an alive member of the group.</summary>
    public float GetTrainingAverageProgress(string partyId, string heroId) =>
        FindTrainee(Parties.Get(partyId), heroId) is { IsAlive: true } trainee
            ? _skillTests.GetAverageMargin(trainee, SkillType.Lore, TrainingConfig.TestLevel)
            : 0;

    private static Creature? FindTrainee(GameParty party, string heroId) =>
        party.Members.FirstOrDefault(member => string.Equals(member.Id, heroId, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Starts a lesson that cannot be stopped: Lore tests repeat until they gather the progress the technique needs.
    /// The group stays safe from encounters until it ends.
    /// </summary>
    public bool StartTraining(string partyId, string heroId, string masterId, string techniqueId) =>
        StartTraining(partyId, heroId, masterId, techniqueId, fromPlan: false);

    private bool StartTraining(string partyId, string heroId, string masterId, string techniqueId, bool fromPlan)
    {
        var party = Parties.Get(partyId);
        if (GetTrainingAvailability(partyId, heroId, masterId, techniqueId) != TrainingAvailability.Available
            || FindTechnique(party.Position, masterId, techniqueId) is not { Master: var master, Technique: var technique }
            || !party.TrySpendCoins(technique.Price))
        {
            return false;
        }

        var trainee = FindTrainee(party, heroId)!;
        if (!fromPlan)
        {
            ClearActionQueueForManualAction(partyId);
        }
        party.ActionQueue.Enqueue(new PartyActionRequest(
            PartyActionType.Train, PartyActionEndType.ByCount, Config.Training.GetTestSeconds(technique.TrainingSeconds),
            LimitCount: Config.Training.RequiredProgress,
            Lesson: new TrainingLesson(master.Id, master.Name, technique, trainee.Id)));
        RecordActivity(party, ActivityEventKind.TrainingStarted, subject: master.Name, coins: technique.Price, actor: trainee);
        return true;
    }

    private (MasterDefinition Master, TechniqueDefinition Technique)? FindTechnique(TilePosition position, string masterId, string techniqueId)
    {
        var master = World.GetMasters(position)
            .FirstOrDefault(candidate => string.Equals(candidate.Id, masterId, StringComparison.OrdinalIgnoreCase));
        return master?.FindTechnique(techniqueId) is { } technique ? (master, technique) : null;
    }

    /// <summary>
    /// Every recipe of <paramref name="workshop"/> the group's heroes could make from each material they carry, whether
    /// or not they carry enough. A material several heroes carry gives one recipe.
    /// </summary>
    public IReadOnlyList<CraftingOrder> GetCraftingOptions(string partyId, Workshop workshop) =>
        Parties.Get(partyId).Members
            .SelectMany(hero => hero.Inventory.Items)
            .Where(item => item.Kind is not null)
            .Select(ToMaterial)
            .Distinct()
            .SelectMany(material => CraftingRecipes.Where(recipe => recipe.Workshop == workshop && recipe.Accepts(material))
                .Select(recipe => new CraftingOrder(recipe, material)))
            .ToArray();

    /// <summary>
    /// The materials the group's heroes carry that <paramref name="order"/> can be set in, such as the ingots of a ring's
    /// level or higher, lowest level first. Empty when the recipe takes no setting.
    /// </summary>
    public IReadOnlyList<MaterialItem> GetCraftingSettings(string partyId, CraftingOrder order) =>
        order.Recipe.Setting is not { } required
            ? []
            : Parties.Get(partyId).Members
                .SelectMany(hero => hero.Inventory.Items)
                .Where(item => item.Kind is not null)
                .Select(ToMaterial)
                .Where(material => required.Accepts(material, order.Material))
                .Distinct()
                .OrderBy(material => material.Level)
                .ThenBy(material => material.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();

    /// <summary>Hero <paramref name="heroId"/> crafts, in a place with the recipe's workshop, using the materials they carry.</summary>
    public CraftingAvailability GetCraftingAvailability(string partyId, string heroId, CraftingOrder order)
    {
        var party = Parties.Get(partyId);
        if (!IsKnownOrder(order))
        {
            return CraftingAvailability.Unavailable;
        }
        if (!World.HasWorkshop(party.Position, order.Recipe.Workshop))
        {
            return CraftingAvailability.NoWorkshop;
        }
        if (FindLivingMember(party, heroId) is not { } crafter)
        {
            return CraftingAvailability.CrafterAbsent;
        }
        if (!CanStartLocalActivity(party))
        {
            return CraftingAvailability.PartyBusy;
        }
        if (order.CountCraftable(crafter.Inventory) == 0)
        {
            return CraftingAvailability.NotEnoughMaterial;
        }

        return Config.Carrying.CanCarry(crafter, order.WeightChange) ? CraftingAvailability.Available : CraftingAvailability.TooHeavy;
    }

    /// <summary>Chance, from 0 to 1, that one attempt of hero <paramref name="heroId"/> at <paramref name="workshop"/> with this material succeeds.</summary>
    public float GetCraftingSuccessChance(string partyId, string heroId, Workshop workshop, MaterialItem material) =>
        FindLivingMember(Parties.Get(partyId), heroId) is { } crafter
            ? _gatheringAndCraftingTests.GetSuccessChance(crafter, workshop.Skill(), material.Level, allowUnpairedSkill: workshop == Workshop.Tailor)
            : 0;

    /// <summary>Chance, from 0 to 1, that an item hero <paramref name="heroId"/> crafts at <paramref name="workshop"/> with this material loses it.</summary>
    public float GetCraftingMaterialLossChance(string partyId, string heroId, Workshop workshop, MaterialItem material) =>
        FindLivingMember(Parties.Get(partyId), heroId) is null
            ? 0
            : Config.Crafting.GetMaterialLossChance(GetCraftingSuccessChance(partyId, heroId, workshop, material));

    /// <summary>
    /// Starts crafting <paramref name="quantity"/> items. Failed attempts are repeated, and the work stops early when
    /// the material runs out or the next item would weigh the crafter down past what they can carry.
    /// </summary>
    public bool StartCrafting(string partyId, string heroId, CraftingOrder order, int quantity) =>
        StartCrafting(partyId, heroId, order, quantity, fromPlan: false);

    private bool StartCrafting(string partyId, string heroId, CraftingOrder order, int quantity, bool fromPlan)
    {
        var party = Parties.Get(partyId);
        if (quantity <= 0 || GetCraftingAvailability(partyId, heroId, order) != CraftingAvailability.Available)
        {
            return false;
        }

        var crafter = FindLivingMember(party, heroId)!;

        if (!fromPlan)
        {
            ClearActionQueueForManualAction(partyId);
        }
        party.ActionQueue.Enqueue(new PartyActionRequest(
            PartyActionType.Craft, PartyActionEndType.ByCount, Config.Crafting.AttemptSeconds,
            LimitCount: Math.Min(quantity, order.CountCraftable(crafter.Inventory)), Crafting: order, HeroId: crafter.Id));
        RecordCrafting(party, ActivityEventKind.CraftingStarted, order, quantity: 0, crafter);
        return true;
    }

    private bool IsKnownOrder(CraftingOrder order) => order.IsValid() && CraftingRecipes.Contains(order.Recipe);

    private static Creature? FindLivingMember(GameParty party, string? heroId) =>
        party.Members.FirstOrDefault(member => member.Id == heroId && member.IsAlive);

    /// <summary>The hero a gathering or crafting request belongs to. Requests saved before heroes were chosen name none and belong to the leader.</summary>
    private static Creature? ActingHero(GameParty party, PartyActionRequest request) =>
        request.HeroId is null ? party.Leader : party.Members.FirstOrDefault(member => member.Id == request.HeroId);

    /// <summary>The hero a plan step or macro action names, or the leader when it names none (plans and macros saved before heroes were chosen).</summary>
    private static string? HeroIdOrLeader(GameParty party, string? heroId) => heroId ?? party.Leader?.Id;

    private static MaterialItem ToMaterial(Item item) => new(item.Name, item.Level, item.Weight, item.Id, item.Kind);

    private bool CanGatherAt(TilePosition position, PartyActionType action, string? itemName, int? itemLevel, bool requireItem = false)
    {
        bool IsRequested(MaterialItem item) => item.Level == itemLevel
            && (string.Equals(item.Id, itemName, StringComparison.OrdinalIgnoreCase) || string.Equals(item.Name, itemName, StringComparison.OrdinalIgnoreCase));

        if (World.DecidesGatheredMaterial(action))
        {
            var available = World.GetGatheringMaterials(position, action) ?? [];
            return available.Count > 0 && (!requireItem || available.Any(IsRequested));
        }

        return GatheringAction.For(action).IsAllowedOn(World.GetTerrain(position)) && itemName is not null && itemLevel is not null
            && (World.GetGatheringMaterials(position, action) is not { } materials || materials.Any(IsRequested));
    }

    public void StopActivity(string partyId)
    {
        var party = Parties.Get(partyId);
        if (party.IsTraining)
        {
            return;
        }

        if (_combats.Remove(partyId, out var combat))
        {
            DetachCombat(partyId, combat);
            RecordActivity(party, ActivityEventKind.CombatRetreated);
        }

        if (!party.IsReturning)
        {
            var stopped = party.ActionQueue.CurrentOrNextRequest;
            var returnTrip = party.IsDefeated ? null : PlanReturnToOrigin(party);
            ClearActionQueueForManualAction(partyId);
            if (returnTrip is not null)
            {
                party.ActionQueue.Enqueue(returnTrip);
                RecordActivity(party, ActivityEventKind.TravelReturning, position: returnTrip.Destination);
            }
            else if (stopped is not null)
            {
                var kind = stopped.ActionType == PartyActionType.Travel
                    ? ActivityEventKind.TravelCanceled
                    : ActivityEventKind.ActivityStopped;
                RecordActivity(party, kind);
            }
        }

        party.IsInCombat = false;
        PromoteLivingLeader(party);
        SyncScreen();
    }

    private static PartyActionRequest? PlanReturnToOrigin(GameParty party)
    {
        if (party.ActionQueue.Current is not { Request: { ActionType: PartyActionType.Travel, Path: { Count: > 0 } path } } travel)
        {
            return null;
        }

        var returnPath = new List<TilePosition>();
        var stepTimes = new List<float>();
        var partialStepTime = Math.Min(travel.CurrentTime, travel.CurrentDuration) / (travel.CautiousSpeed ?? 1);
        if (partialStepTime > 0 && travel.ExecutedCount < path.Count)
        {
            // Position still points to the last tile reached before turning around mid-step.
            returnPath.Add(party.Position);
            stepTimes.Add(partialStepTime);
        }

        var origin = travel.Request.TravelOrigin;
        // Older saves can retrace the recorded path as far back as its first stored tile.
        var firstLeg = origin is null ? 1 : 0;
        for (var leg = Math.Min(travel.ExecutedCount, path.Count) - 1; leg >= firstLeg; leg--)
        {
            var duration = travel.Request.TravelStepTimes?[leg] ?? travel.Request.TimeToExecute;
            if (duration <= 0)
            {
                break;
            }

            returnPath.Add(leg == 0 ? origin!.Value : path[leg - 1]);
            stepTimes.Add(duration);
        }

        if (returnPath.Count == 0)
        {
            return null;
        }

        var outboundDuration = travel.Request.TravelDuration;
        var outboundProgress = float.IsFinite(outboundDuration) && outboundDuration > 0 && travel.PassedTime > 0
            ? new OutboundTravelProgress(outboundDuration, Math.Min((travel.Request.TravelStepTimes?.Take(travel.ExecutedCount).Sum() ?? travel.ExecutedCount * travel.Request.TimeToExecute) + travel.CurrentTime, outboundDuration))
            : null;
        return new PartyActionRequest(
            PartyActionType.Travel,
            PartyActionEndType.ByCount,
            travel.Request.TimeToExecute,
            LimitCount: returnPath.Count,
            Destination: returnPath[^1],
            Path: returnPath,
            TravelStepTimes: stepTimes,
            TravelPurpose: TravelPurpose.ReturnToOrigin,
            OutboundProgress: outboundProgress,
            Cautious: travel.Request.Cautious);
    }

    public bool CanReviveHero(string partyId) => CanReviveHero(Parties.Get(partyId));

    private bool CanReviveHero(GameParty party) =>
        !party.IsInCombat && !party.IsTraveling && World.HasChurch(party.Position)
        && party.Members.Any(hero => !hero.IsAlive && hero.MaxLife > 0);

    public bool ReviveHero(string partyId)
    {
        var party = Parties.Get(partyId);
        if (!CanReviveHero(party))
        {
            return false;
        }

        var hero = party.Members.First(member => !member.IsAlive && member.MaxLife > 0);
        hero.Heal(hero.MaxLife);
        if (hero.IsAlive)
        {
            PromoteLivingLeader(party);
            RecordActivity(party, ActivityEventKind.HeroRevived, actor: hero);
        }
        return hero.IsAlive;
    }

    public void PlayProgram(string partyId, bool replaceManualAction = false)
    {
        var party = Parties.Get(partyId);
        if (party.IsReturning || party.Plan?.Status == PartyPlanStatus.Running
            || (replaceManualAction && party.Automation.Recording is not null))
        {
            return;
        }

        var runner = party.Automation.Runner;
        if (replaceManualAction && runner.State is not ProgramRunnerState.Paused)
        {
            if (runner.State is not (ProgramRunnerState.Idle or ProgramRunnerState.Error) || !CanStartLocalActivity(party))
            {
                return;
            }

            if (party.Automation.Program.Steps.Count > 0)
            {
                party.ActionQueue.Clear();
            }
        }

        var previous = runner.State;
        runner.Play();
        RecordProgramTransition(party, previous);
    }

    public void PauseProgram(string partyId)
    {
        var party = Parties.Get(partyId);
        var previous = party.Automation.Runner.State;
        party.Automation.Runner.Pause();
        RecordProgramTransition(party, previous);
    }

    public void StopProgram(string partyId)
    {
        var party = Parties.Get(partyId);
        var previous = party.Automation.Runner.State;
        party.Automation.Runner.Stop();
        RecordProgramTransition(party, previous);
    }

    public void StartRecordingMacro(string partyId)
    {
        var party = Parties.Get(partyId);
        party.Automation.StartRecording(NextMacroId(party));
    }

    public void RecordMoveAction(string partyId, TilePosition target, bool useTerrainTiming = false)
    {
        RequireRecording(partyId).RecordMove(target, useTerrainTiming);
    }

    public void RecordGatherAction(string partyId, TilePosition target, MacroActionKind kind, string? itemName, int? itemLevel, float? itemWeight, string? itemId = null)
    {
        RequireRecording(partyId).RecordGather(target, kind, itemName, itemLevel, itemWeight, itemId);
    }

    public void RecordLocalGatherAction(string partyId, MacroActionKind kind, MaterialItem material, RepeatPolicy repeat) =>
        RequireRecording(partyId).RecordLocalGather(kind, material, repeat);

    public void RecordSellAction(string partyId, MaterialItem material) =>
        RequireRecording(partyId).RecordSell(material.Name, material.Level, material.Id);

    private MacroRecordingSession RequireRecording(string partyId) =>
        Parties.Get(partyId).Automation.Recording ?? throw new InvalidOperationException("No Macro recording session is active.");

    public PartyMacro SaveRecordingMacro(string partyId, string name)
    {
        return Parties.Get(partyId).Automation.SaveRecording(name);
    }

    public void CancelRecordingMacro(string partyId)
    {
        Parties.Get(partyId).Automation.CancelRecording();
    }

    public ProgramStep AddMacroToProgram(string partyId, string macroId, RepeatPolicy repeat)
    {
        var party = Parties.Get(partyId);
        party.Automation.GetMacro(macroId);
        return party.Automation.Program.AddStep(macroId, repeat);
    }

    public void MoveProgramStep(string partyId, string stepId, int newIndex)
    {
        Parties.Get(partyId).Automation.Program.MoveStep(stepId, newIndex);
    }

    public void RemoveProgramStep(string partyId, string stepId)
    {
        Parties.Get(partyId).Automation.Program.RemoveStep(stepId);
    }

    public void RenameMacro(string partyId, string macroId, string name)
    {
        Parties.Get(partyId).Automation.GetMacro(macroId).Rename(name);
    }

    public void RemoveMacroAction(string partyId, string macroId, string actionId)
    {
        Parties.Get(partyId).Automation.GetMacro(macroId).RemoveAction(actionId);
    }

    public void MoveMacroAction(string partyId, string macroId, string actionId, int newIndex)
    {
        Parties.Get(partyId).Automation.GetMacro(macroId).MoveAction(actionId, newIndex);
    }

    public void SetGatherActionRepeat(string partyId, string macroId, string actionId, RepeatPolicy repeat)
    {
        Parties.Get(partyId).Automation.GetMacro(macroId).SetGatherActionRepeat(actionId, repeat);
    }

    public void SetMoveActionDestination(string partyId, string macroId, string actionId, TilePosition destination)
    {
        Parties.Get(partyId).Automation.GetMacro(macroId).SetMoveActionDestination(actionId, destination);
    }

    public void SetProgramRepeat(string partyId, RepeatPolicy repeat)
    {
        Parties.Get(partyId).Automation.Program.SetProgramRepeat(repeat);
    }

    public void SetProgramStepRepeat(string partyId, string stepId, RepeatPolicy repeat)
    {
        Parties.Get(partyId).Automation.Program.SetStepRepeat(stepId, repeat);
    }

    public void Update(float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaTime), "Delta time must be finite and non-negative.");
        }

        PlayTimeSeconds += deltaTime;
        Ground.RemoveExpired(PlayTimeSeconds);
        AdvanceLastingEffects(deltaTime);
        AdvancePowerCooldowns(deltaTime);

        foreach (var party in Parties.All)
        {
            var previous = party.Automation.Runner.State;
            if (!party.IsInCombat && !party.IsDefeated && party.ActionQueue.IsIdle && party.Plan?.Status == PartyPlanStatus.Running)
            {
                PromoteLivingLeader(party);
                StartNextPlanStep(party);
            }

            if (party.IsInCombat || party.ActionQueue.CurrentOrNextRequest?.ActionType != PartyActionType.Rest
                || !World.IsSafe(party.Position))
            {
                AdvancePassiveRecovery(party, deltaTime);
            }
            if (party.IsInCombat)
            {
                RunCombatTurn(party, deltaTime);
            }
            else if (party.IsDefeated && party.ActionQueue.CurrentOrNextRequest?.TravelPurpose != TravelPurpose.ManualSpiritToChurch)
            {
                HandlePartyDeath(party);
            }
            else
            {
                PromoteLivingLeader(party);
                RunPartyActions(party, deltaTime);
            }

            RecordProgramTransition(party, previous);
        }

        SyncScreen();
    }

    /// <summary>
    /// Starts a fight against <paramref name="encounter"/> where the party stands. Its monsters take the location's level plus
    /// <paramref name="levelModifier"/>, which a place level adds to the place.
    /// </summary>
    public CombatInstance StartCombat(string partyId, EncounterTemplate encounter, EncounterContext context = EncounterContext.Travel,
        int levelModifier = 0)
    {
        var party = Parties.Get(partyId);
        var level = World.GetLocationLevel(party.Position) + levelModifier;
        var monsters = encounter.Monsters.Select(monster =>
        {
            var creature = _monsterFactory(monster, level);
            if (monster.Strategy is { } strategy)
            {
                foreach (var rule in strategy)
                {
                    Powers.Get(rule.Power, rule.PowerId);
                }
                creature.SetCombatStrategy(strategy);
            }
            return creature;
        }).ToArray();
        var combat = new CombatInstance(
            party.Members.Where(member => member.IsAlive),
            monsters,
            Config.Combat,
            _randomSource,
            _progressionRandomSource,
            _initiativeRandomSource,
            Powers,
            Config.Carrying,
            Effects,
            Config.SkillTests,
            party.Animals.Where(animal => animal.IsAlive),
            _items,
            _powerDelayRandomSource) { EncounterId = encounter.Id };
        for (var index = 0; index < combat.Monsters.Count; index++)
        {
            combat.Monsters[index].MonsterTemplateName = encounter.Monsters[index].CreatureName;
            combat.Monsters[index].MonsterTemplateId = encounter.Monsters[index].CreatureId ?? encounter.Monsters[index].CreatureName;
        }

        party.EncounterState.Reset();
        SetActiveCombat(party, combat);
        CombatStatistics.RecordEncounter(encounter.Id, encounter.Name);
        RecordActivity(party, ActivityEventKind.CombatStarted,
            subject: context == EncounterContext.Exploration
                ? encounter.Name
                : string.Join(", ", monsters.Select(monster => monster.Name).Distinct()));
        if (combat.RollObserver is { } recordRoll)
        {
            foreach (var roll in combat.InitiativeRolls.Concat(combat.PowerDelayRolls))
            {
                recordRoll(roll);
            }
        }

        SyncScreen();
        return combat;
    }

    public void RestoreActiveCombat(string partyId, CombatInstance combat)
    {
        SetActiveCombat(Parties.Get(partyId), combat);
        SyncScreen();
    }

    private void SetActiveCombat(GameParty party, CombatInstance combat)
    {
        if (_combats.TryGetValue(party.Id, out var previous))
        {
            DetachCombat(party.Id, previous);
        }

        _combats[party.Id] = combat;
        party.IsInCombat = true;
        combat.RollObserver = CreateRollRecorder(party);
        Action<CombatEvent> listener = combatEvent => OnCombatEvent(party, combat, combatEvent);
        _killListeners[party.Id] = listener;
        combat.OnEvent += listener;
    }

    private void DetachCombat(string partyId, CombatInstance combat)
    {
        combat.RollObserver = null;
        if (_killListeners.Remove(partyId, out var listener))
        {
            combat.OnEvent -= listener;
        }
    }

    private void OnCombatEvent(GameParty party, CombatInstance combat, CombatEvent combatEvent)
    {
        if (combatEvent is not { Type: CombatEventType.Kill, Target.MonsterTemplateName: { } templateName })
        {
            return;
        }

        var monsterId = combatEvent.Target.MonsterTemplateId ?? templateName;
        CombatStatistics.RecordMonsterKilled(monsterId, templateName);
        StudyMonster(party, combat, monsterId, templateName);
    }

    /// <summary>What the player knows about a monster of a combat, as far as the bestiary progress of its kind reveals.</summary>
    public MonsterSheet GetMonsterSheet(Combatant monster)
    {
        ArgumentNullException.ThrowIfNull(monster);
        var id = monster.MonsterTemplateId ?? monster.MonsterTemplateName ?? monster.Creature.Name;
        return _monsterSheets.Build(monster.Creature, Bestiary.GetProgress(id), _monsterDrops.DropsOf(id));
    }

    /// <summary>What the player knows about a kind of monster, without anything that depends on its level.</summary>
    public MonsterSheet GetMonsterSheet(string monsterId, MonsterTemplate template) =>
        _monsterSheets.BuildKind(template, Bestiary.GetProgress(monsterId));

    /// <summary>Every living hero takes one Lore test for the monster killed; what the tests gather is added to its bestiary entry.</summary>
    private void StudyMonster(GameParty party, CombatInstance combat, string monsterId, string monsterName)
    {
        var progress = 0L;
        foreach (var hero in combat.Heroes.Where(hero => hero.Creature.IsAlive))
        {
            var test = _skillTests.Roll(hero.Creature, SkillType.Lore, BestiaryConfig.TestLevel, RollKind.Discovery,
                CreateRollRecorder(party), monsterName, Config.Bestiary.ProgressionLevel);
            progress += BestiaryConfig.GetProgress(test);
        }

        Bestiary.Record(monsterId, monsterName, progress);
    }

    private PartyActionRequest? PrepareAction(GameParty party, PartyActionRequest request, bool useTerrainTiming = false)
    {
        if (request.ActionType == PartyActionType.Explore)
        {
            return request.EndType == PartyActionEndType.UntilStopped && float.IsFinite(request.TimeToExecute)
                && request.TimeToExecute > 0 && request.TravelStepTimes is null && !request.IsDirectGathering
                && CanExploreCurrentPlace(party) ? request : null;
        }

        if (request.ActionType != PartyActionType.Travel)
        {
            return request.TravelStepTimes is null ? request : null;
        }

        return PrepareTravel(party.Position, request, useTerrainTiming);
    }

    private PartyActionRequest? PrepareTravel(TilePosition origin, PartyActionRequest request, bool useTerrainTiming)
    {
        if (request.Destination is not { } destination)
        {
            return null;
        }

        useTerrainTiming |= request.TravelStepTimes is not null;
        var path = World.FindPath(origin, destination);
        if (path.Count == 0 && (useTerrainTiming || origin != destination))
        {
            return null;
        }

        var travel = request with
        {
            EndType = PartyActionEndType.ByCount,
            LimitCount = path.Count,
            Path = path,
            TravelOrigin = origin
        };
        if (!useTerrainTiming)
        {
            return travel;
        }

        var stepTimes = new float[path.Count];
        var from = origin;
        for (var index = 0; index < path.Count; index++)
        {
            var to = path[index];
            var fromSpeed = World.GetTerrain(from).MoveSpeed;
            var toSpeed = World.GetTerrain(to).MoveSpeed;
            // Each hex-to-hex step crosses half of each terrain.
            stepTimes[index] = (50 / fromSpeed + 50 / toSpeed) / Config.Travel.MovementSpeed;
            if (!float.IsFinite(stepTimes[index]) || stepTimes[index] <= 0)
            {
                return null;
            }
            from = to;
        }

        return travel with { TravelStepTimes = stepTimes };
    }

    private void RunPartyActions(GameParty party, float deltaTime)
    {
        if (party.ActionQueue.IsIdle && party.Plan?.Status != PartyPlanStatus.Running)
        {
            QueueNextAutomationAction(party, deltaTime);
        }

        var starting = party.ActionQueue.Current is null;
        var current = party.ActionQueue.StartNextIfIdle();
        if (current is null)
        {
            return;
        }

        if (current.IsComplete(GetCurrentItemQuantity(party, current.Request)))
        {
            var completed = CompleteCurrentActionIfFinished(party, GetCurrentItemQuantity(party, current.Request));
            NotifyAutomationActionCompleted(party, completed);
            return;
        }

        if (!CanExecuteCurrentAction(party, current.Request))
        {
            if (current.Request.AutomationActionId is not null)
            {
                party.Automation.Runner.Fail("Party cannot run map actions.");
                party.ActionQueue.Clear();
            }

            return;
        }

        if (GatheringAction.IsGathering(current.Request.ActionType)
            && !CanGatherAt(party.Position, current.Request.ActionType, string.IsNullOrEmpty(current.Request.ItemId) ? current.Request.ItemName : current.Request.ItemId, current.Request.ItemLevel,
                requireItem: current.Request.EndType == PartyActionEndType.ByItemQuantity))
        {
            FailAutomationIfCurrentActionIsAutomated(party, current, "Collection action failed its current tile requirements.");
            party.ActionQueue.Clear();
            return;
        }

        if (current.Request.ActionType == PartyActionType.Explore && !CanExploreCurrentPlace(party))
        {
            party.ActionQueue.Clear();
            return;
        }

        if (current.Request.ActionType == PartyActionType.Rest)
        {
            if (!World.IsSafe(party.Position))
            {
                party.ActionQueue.Clear();
                return;
            }

            var restTime = LimitToActionTime(current, deltaTime);
            current.AdvanceFixedCycles(restTime);
            foreach (var fighter in party.Fighters)
            {
                fighter.AdvanceRestRecovery(restTime, Config.Recovery);
            }

            CompleteCurrentActionIfFinished(party);
            return;
        }

        if (MovesTheHeroes(current.Request) && Config.Carrying.IsImmobile(party.Fighters))
        {
            FailAutomationIfCurrentActionIsAutomated(party, current, "A hero in the party is carrying too much weight to move.");
            party.ActionQueue.Clear();
            return;
        }

        var elapsed = deltaTime * GetActionSpeed(party, current.Request);

        if (starting)
        {
            RecordActionStarted(party, current.Request);
        }

        if (current.Request.ActionType == PartyActionType.Explore)
        {
            AdvanceExploration(party, current, elapsed);
            return;
        }

        if (current.Request.ActionType is PartyActionType.Tame or PartyActionType.TrainAnimal)
        {
            AdvanceAnimalAction(party, current, elapsed);
            return;
        }

        if (GatheringAction.IsGathering(current.Request.ActionType))
        {
            AdvanceGathering(party, current, elapsed);
            return;
        }

        if (current.Request.ActionType == PartyActionType.Train)
        {
            AdvanceTraining(party, current, elapsed);
            return;
        }

        if (current.Request.ActionType == PartyActionType.Craft)
        {
            AdvanceCrafting(party, current, elapsed);
            return;
        }

        if (current.Request.TravelStepTimes is not null)
        {
            AdvanceTravelActivity(party, current, elapsed);
            return;
        }

        if (current.Request.ActionType == PartyActionType.Travel)
        {
            party.EncounterState.AddTravelTime(elapsed);
        }

        current.AddProgress(elapsed);
        if (!current.IsReadyToExecute)
        {
            return;
        }

        switch (current.Request.ActionType)
        {
            case PartyActionType.Travel:
                ExecuteTravel(party, current);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(current.Request.ActionType), "Unknown party action type.");
        }
    }

    /// <summary>Spirits travel freely; heroes cannot walk or explore while one of them carries more than they can.</summary>
    private static bool MovesTheHeroes(PartyActionRequest request) =>
        request.ActionType == PartyActionType.Explore
        || request.ActionType == PartyActionType.Travel && request.TravelPurpose != TravelPurpose.ManualSpiritToChurch;

    /// <summary>Everything a group does runs slower while one of its heroes is weighed down.</summary>
    private float GetActionSpeed(GameParty party, PartyActionRequest request) =>
        request.TravelPurpose == TravelPurpose.ManualSpiritToChurch ? 1 : Config.Carrying.GetSpeedMultiplier(party.Fighters);

    private string NextMacroId(GameParty party)
    {
        string id;
        do
        {
            _nextRecordingNumber++;
            id = $"macro-{_nextRecordingNumber}";
        }
        while (party.Automation.TryGetMacro(id) is not null || party.ActionQueue.CurrentOrNextRequest?.RecordingId == id);

        return id;
    }

    private void QueueNextAutomationAction(GameParty party, float deltaTime)
    {
        var execution = party.Automation.Runner.TryStartNextAction(party.Automation);
        if (execution is null)
        {
            return;
        }

        if (execution.Action is SellMacroAction or MoveToMacroAction { UseTerrainTiming: true } && !party.CanRunMapActions)
        {
            party.Automation.Runner.Fail("The hero is unavailable to run the macro.");
            return;
        }

        if (execution.Action is MoveToMacroAction { UseTerrainTiming: true } move && move.Destination == party.Position)
        {
            party.Automation.Runner.CompleteAction(execution.ExecutionId, deltaTime);
            return;
        }

        if (execution.Action is EmptyBackpackMacroAction empty)
        {
            DiscardMatching(party, empty.Conditions);
            party.Automation.Runner.CompleteAction(execution.ExecutionId, deltaTime);
            return;
        }

        if (execution.Action is UseItemMacroAction use)
        {
            RunUseItemStep(party, use);
            party.Automation.Runner.CompleteAction(execution.ExecutionId, deltaTime);
            return;
        }

        if (execution.Action is SellMacroAction sell)
        {
            var runner = party.Automation.Runner;
            if (!World.HasMerchant(party.Position))
            {
                runner.Fail("To sell, the hero must be at a place with a merchant.");
                return;
            }

            var identity = string.IsNullOrEmpty(sell.ItemId) ? sell.ItemName : sell.ItemId;
            foreach (var seller in party.Members)
            {
                var quantity = seller.Inventory.GetQuantity(identity, sell.ItemLevel);
                if (quantity > 0 && !TrySellItem(party, seller, identity, sell.ItemLevel, quantity))
                {
                    runner.Fail($"Couldn't sell {sell.ItemName}.");
                    return;
                }
            }

            runner.CompleteAction(execution.ExecutionId, deltaTime);
            return;
        }

        var request = CreateRequestForAutomationAction(party, execution);
        if (request is null)
        {
            return;
        }

        party.ActionQueue.Enqueue(request);
    }

    private PartyActionRequest? CreateRequestForAutomationAction(GameParty party, MacroActionExecution execution)
    {
        switch (execution.Action)
        {
            case MoveToMacroAction move:
                var travel = new PartyActionRequest(
                    PartyActionType.Travel,
                    PartyActionEndType.ByCount,
                    Config.Travel.ActionTime,
                    Destination: move.Destination,
                    AutomationActionId: execution.ExecutionId, Cautious: move.Cautious);
                var prepared = PrepareAction(party, travel, useTerrainTiming: move.UseTerrainTiming);
                if (prepared is null)
                {
                    party.Automation.Runner.Fail($"No path to destination ({move.Destination.X}, {move.Destination.Y}).");
                }

                return prepared;

            case GatherMacroAction gather:
                return CreateGatherRequestForAutomationAction(party, gather, execution.ExecutionId);

            default:
                party.Automation.Runner.Fail($"Unsupported Macro action: {execution.Action.Kind}.");
                return null;
        }
    }

    private PartyActionRequest? CreateGatherRequestForAutomationAction(GameParty party, GatherMacroAction gather, string executionId)
    {
        if (AnimalAction.Is(gather.Kind))
        {
            return CreateAnimalRequestForAutomationAction(party, gather, executionId);
        }

        var gathering = GatheringAction.For(gather.Kind);
        var action = gathering.ActionType;
        if (!CanGatherAt(party.Position, action, string.IsNullOrEmpty(gather.ItemId) ? gather.ItemName : gather.ItemId, gather.ItemLevel))
        {
            party.Automation.Runner.Fail($"Party cannot {gathering.Verb} at ({party.Position.X}, {party.Position.Y}) for {gather.ItemName}.");
            return null;
        }

        if (FindLivingMember(party, HeroIdOrLeader(party, gather.HeroId)) is not { } gatherer)
        {
            party.Automation.Runner.Fail($"The hero who should {gathering.Verb} is not in the party or cannot act.");
            return null;
        }

        return new PartyActionRequest(
            action,
            PartyActionEndType.ByCount,
            Config.Collection.GetGatheringActionTime(action),
            LimitCount: 1,
            ItemName: gather.ItemName,
            ItemLevel: gather.ItemLevel,
            ItemWeight: gather.ItemWeight,
            AutomationActionId: executionId, Cautious: gather.Cautious, ItemId: gather.ItemId, HeroId: gatherer.Id);
    }

    private static bool CanExecuteCurrentAction(GameParty party, PartyActionRequest request)
    {
        return party.CanRunMapActions
            || (party.IsDefeated && request.TravelPurpose == TravelPurpose.ManualSpiritToChurch);
    }

    private void ExecuteTravel(GameParty party, PartyActionState state)
    {
        var path = state.Request.Path ?? Array.Empty<TilePosition>();
        if (state.ExecutedCount >= path.Count)
        {
            var completed = CompleteCurrentActionIfFinished(party);
            NotifyAutomationActionCompleted(party, completed);
            return;
        }

        var previousPosition = party.Position;
        party.Position = path[state.ExecutedCount];
        state.MarkExecuted();
        var travelCompleted = CompleteCurrentActionIfFinished(party);
        NotifyAutomationActionCompleted(party, travelCompleted);
        if (travelCompleted is not null)
        {
            GetRecordingForAction(party, state.Request)?.RecordMove(party.Position, useTerrainTiming: true, cautious: state.Request.Cautious);
            var kind = state.Request.TravelPurpose switch
            {
                TravelPurpose.ReturnToOrigin => ActivityEventKind.TravelReturned,
                TravelPurpose.ManualSpiritToChurch => ActivityEventKind.SpiritArrived,
                _ => ActivityEventKind.TravelArrived
            };
            RecordActivity(party, kind);
        }

        if (state.Request.TravelPurpose == TravelPurpose.ManualSpiritToChurch || previousPosition == party.Position)
        {
            return;
        }

        if (World.IsSafe(party.Position))
        {
            party.EncounterState.Reset();
            return;
        }

        TryStartEncounter(party, GetEncounterBaseChance(party.EncounterState.TravelSecondsSinceReset), EncounterContext.Travel,
            state.Request.Cautious ? Config.EncounterTuning.CautiousChanceMultiplier : 1);
    }

    private void AdvanceTravelActivity(GameParty party, PartyActionState travel, float deltaTime)
    {
        while (deltaTime > 0 && !party.IsInCombat && ReferenceEquals(party.ActionQueue.Current, travel))
        {
            var destination = travel.Request.Path![travel.ExecutedCount];
            var speed = GetCautiousSpeed(party, travel, destination);
            var elapsed = Math.Min(deltaTime, Math.Max(0, travel.CurrentDuration - travel.CurrentTime) / speed);
            if (travel.Request.TravelPurpose != TravelPurpose.ManualSpiritToChurch)
            {
                party.EncounterState.AddTravelTime(elapsed * speed);
            }
            travel.AddProgress(elapsed, speed);
            if (!travel.IsReadyToExecute)
            {
                return;
            }

            ExecuteTravel(party, travel);
            deltaTime -= elapsed;
        }
    }

    private float GetCautiousSpeed(GameParty party, PartyActionState state, TilePosition position)
    {
        if (!state.Request.Cautious || state.Request.TravelPurpose == TravelPurpose.ManualSpiritToChurch
            || (state.Request.TravelPurpose == TravelPurpose.ReturnToOrigin && position == party.Position))
            return 1;
        if (state.CautiousSpeed is { } existing)
            return existing;

        var cautious = Config.Cautious;
        var zone = World.GetZone(position);
        if (zone is null)
        {
            state.SetCautiousSpeed(cautious.MinimumSpeedMultiplier);
            return cautious.MinimumSpeedMultiplier;
        }
        var test = _skillTests.Roll(party.Leader!, SkillType.Stealth, zone.Level, RollKind.Cautious, CreateRollRecorder(party));
        var margin = Math.Clamp(test.Margin / cautious.MarginForMaximum, 0, 1);
        var speed = cautious.MinimumSpeedMultiplier + (cautious.MaximumSpeedMultiplier - cautious.MinimumSpeedMultiplier) * margin;
        state.SetCautiousSpeed(speed);
        return speed;
    }

    private void AdvanceExploration(GameParty party, PartyActionState exploration, float deltaTime)
    {
        deltaTime = LimitToActionTime(exploration, deltaTime);
        while (deltaTime > 0)
        {
            var elapsed = Math.Min(deltaTime, Math.Max(0, exploration.CurrentDuration - exploration.CurrentTime));
            exploration.AddProgress(elapsed);
            if (!exploration.IsReadyToExecute)
            {
                break;
            }

            var baseChance = GetExplorationBaseChance(exploration);
            exploration.CompleteExplorationCycle();
            if (TryStartExplorationEncounter(party, exploration, baseChance))
            {
                exploration.ResetExplorationCycles();
                return;
            }

            deltaTime -= elapsed;
        }
        CompleteCurrentActionIfFinished(party);
    }

    /// <summary>Rolls the chance of a gathering action to yield its bonus material along with <paramref name="material"/>.</summary>
    private bool RollBonusMaterial(Creature gatherer, GatheringBonus bonus, MaterialItem material, Action<RollResult> recordRoll)
    {
        var roll = _randomSource.NextInclusive(1, 100);
        var yielded = roll <= bonus.ChancePercent;
        recordRoll(new RollResult(RollKind.BonusMaterial, roll, 1, 100, Threshold: bonus.ChancePercent, Success: yielded,
            Actor: gatherer.Name, Subject: bonus.Material.Name,
            Detail: RollDetails.Of(gatherer, material.Level, terms: RollDetail.TermsOf(("chancePercent", bonus.ChancePercent)))));
        return yielded;
    }

    private bool TryStartEncounter(GameParty party, float baseChance, EncounterContext context, float chanceMultiplier = 1)
    {
        if (RollEncounter(party, baseChance, context, chanceMultiplier) is not { } encounter)
        {
            return false;
        }

        StartCombat(party.Id, context == EncounterContext.Travel ? DrawCreatures(party, encounter) : encounter, context);
        return true;
    }

    /// <summary>Picks which creatures of an encounter take part: everywhere but when exploring a place.</summary>
    private EncounterTemplate DrawCreatures(GameParty party, EncounterTemplate encounter) =>
        World.DrawCreatures(encounter, CreateRollRecorder(party), Config.EncounterTuning);

    private EncounterTemplate? RollEncounter(GameParty party, float baseChance, EncounterContext context, float chanceMultiplier = 1)
    {
        if (context == EncounterContext.Travel && IsProtectedByAnimal(party))
        {
            return null;
        }

        var recordRoll = CreateRollRecorder(party);
        return World.ShouldTriggerEncounter(party.Position, baseChance, Config.EncounterPolicy, recordRoll, context, chanceMultiplier)
            ? World.SelectRandomEncounter(party.Position, recordRoll, context, Config.EncounterTuning.SecondaryPoolChance)
            : null;
    }

    /// <summary>Rolls the ambush a finished gathering cycle of <paramref name="cycleSeconds"/> may bring.</summary>
    private EncounterTemplate? RollGatheringAmbush(GameParty party, float cycleSeconds, bool cautious)
    {
        if (World.GetEncounters(party.Position, EncounterContext.Travel).Count == 0)
        {
            return null;
        }

        party.EncounterState.AddGatheringTime(cycleSeconds);
        var baseChance = GetEncounterBaseChance(party.EncounterState.GatheringSecondsSinceReset);
        return RollEncounter(party, baseChance, EncounterContext.Travel, Config.EncounterTuning.GatheringChanceMultiplier
            * (cautious ? Config.EncounterTuning.CautiousChanceMultiplier : 1));
    }

    private float GetExplorationBaseChance(PartyActionState? exploration)
    {
        var seconds = exploration?.Request.ActionType == PartyActionType.Explore
            ? (float)exploration.ExplorationSecondsSinceReset
            : 0;
        return GetEncounterBaseChance(seconds);
    }

    private float GetEncounterBaseChance(float seconds)
    {
        var temporalBonus = Math.Min(seconds * Config.EncounterRampPerSecond, Config.EncounterRampMaxBonus);
        return Config.EncounterProbability + temporalBonus;
    }

    private void AdvanceGathering(GameParty party, PartyActionState state, float deltaTime)
    {
        var request = state.Request;
        var gathering = GatheringAction.For(request.ActionType);
        var tileDecidesMaterial = World.DecidesGatheredMaterial(request.ActionType);
        var fixedMaterial = tileDecidesMaterial ? null : GetRequestedMaterial(party.Position, request, gathering.MaterialKind);
        if (tileDecidesMaterial ? World.GetGatheringMaterials(party.Position, request.ActionType) is not { Count: > 0 } : fixedMaterial is null)
        {
            FailAutomationIfCurrentActionIsAutomated(party, state, "Collection action failed its current tile requirements.");
            party.ActionQueue.Clear();
            return;
        }

        var progressionChanceMultiplier = Config.Collection.GetProgressionChanceMultiplier(request.ActionType);
        if (ActingHero(party, request) is not { IsAlive: true } gatherer)
        {
            FailAutomationIfCurrentActionIsAutomated(party, state, "The gathering hero is no longer able to gather.");
            party.ActionQueue.Clear();
            return;
        }

        var bonus = World.GetGatheringBonus(request.ActionType);
        var inventoryFull = false;
        var previousCycles = state.ExecutedCount;
        var gathered = 0;
        var tileResults = tileDecidesMaterial ? new Dictionary<(string Name, int? Level, bool Collected), int>() : null;
        Dictionary<int, int>? bonusResults = null;
        var recordRoll = CreateRollRecorder(party);
        var hasEncounters = World.GetEncounters(party.Position, EncounterContext.Travel).Count > 0;
        EncounterTemplate? ambush = null;
        MaterialItem SelectGatheredMaterial() =>
            fixedMaterial ?? World.SelectGatheredMaterial(party.Position, request.ActionType, _randomSource, recordRoll)!;
        bool TryCollect(MaterialItem material) => _gatheringAndCraftingTests.Roll(gatherer, gathering.Skill, material.Level, RollKind.Collection,
            recordRoll, material.Name, progressionChanceMultiplier: progressionChanceMultiplier).Passed;
        do
        {
            if (tileDecidesMaterial)
            {
                state.CurrentMaterial ??= SelectGatheredMaterial();
            }

            var speed = GetCautiousSpeed(party, state, party.Position);
            var elapsed = request.IsDirectGathering
                ? Math.Min(deltaTime, Math.Max(0, state.CurrentDuration - state.CurrentTime) / speed)
                : deltaTime;
            state.AddProgress(elapsed, speed);
            if (!state.IsReadyToExecute)
            {
                break;
            }

            var material = state.CurrentMaterial ?? SelectGatheredMaterial();
            if (!Config.Carrying.CanCarry(gatherer, material.Weight))
            {
                inventoryFull = true;
                break;
            }

            var collected = TryCollect(material) || TryCollect(material);

            if (collected)
            {
                gatherer.Inventory.AddItem(new Item(material.Name, material.Level, material.Weight, 1, material.Id, material.Kind), PlayTimeSeconds);
                gathered++;
                if (bonus is { ChancePercent: > 0 } extra && Config.Carrying.CanCarry(gatherer, extra.Material.Weight)
                    && RollBonusMaterial(gatherer, extra, material, recordRoll))
                {
                    var item = extra.Material;
                    gatherer.Inventory.AddItem(new Item(item.Name, material.Level, item.Weight, 1, item.Id, item.Kind), PlayTimeSeconds);
                    bonusResults ??= new Dictionary<int, int>();
                    bonusResults[material.Level] = bonusResults.GetValueOrDefault(material.Level) + 1;
                }
            }

            if (tileResults is not null)
            {
                var result = (material.Name, Level: LevelToTell(material), collected);
                tileResults[result] = tileResults.GetValueOrDefault(result) + 1;
            }

            state.MarkExecuted();
            if (hasEncounters)
            {
                ambush = RollGatheringAmbush(party, state.CurrentDuration, request.Cautious);
            }

            deltaTime -= elapsed;
        }
        while (request.IsDirectGathering && ambush is null && (deltaTime > 0 || state.IsReadyToExecute)
            && !state.IsComplete(GetCurrentItemQuantity(party, request)));

        var cycles = state.ExecutedCount - previousCycles;
        if (cycles == 0)
        {
            if (inventoryFull)
            {
                StopBecauseInventoryIsFull(party, state, gatherer);
            }

            return;
        }

        if (tileResults is not null)
        {
            foreach (var (result, quantity) in tileResults)
            {
                RecordActivity(party, result.Collected ? ActivityEventKind.ItemGathered : ActivityEventKind.CollectionFailed,
                    subject: result.Name, quantity: quantity, actor: gatherer, materialKind: gathering.MaterialKind, level: result.Level);
            }
        }
        else if (gathered > 0)
        {
            RecordActivity(party, ActivityEventKind.ItemGathered, subject: request.ItemName, quantity: gathered,
                actor: gatherer, materialKind: gathering.MaterialKind);
        }
        else
        {
            RecordActivity(party, ActivityEventKind.CollectionFailed, subject: request.ItemName, quantity: cycles,
                actor: gatherer, materialKind: gathering.MaterialKind);
        }

        if (bonus is { Material: var bonusMaterial } && bonusResults is not null)
        {
            foreach (var (level, quantity) in bonusResults)
            {
                RecordActivity(party, ActivityEventKind.ItemGathered, subject: bonusMaterial.Name, quantity: quantity,
                    actor: gatherer, materialKind: bonusMaterial.Kind, level: level);
            }
        }

        if (GetRecordingForAction(party, request) is { } recording)
        {
            recording.RecordCollectionCycles(party.Position, gathering.MacroKind, fixedMaterial, cycles, request.Cautious, gatherer.Id);
        }

        if (inventoryFull)
        {
            StopBecauseInventoryIsFull(party, state, gatherer);
            return;
        }

        var completed = CompleteCurrentActionIfFinished(party, GetCurrentItemQuantity(party, request));
        NotifyAutomationActionCompleted(party, completed);
        if (ambush is not null)
        {
            StartCombat(party.Id, DrawCreatures(party, ambush), EncounterContext.Travel);
        }
    }

    /// <summary>The material a gathering request names: the tile's own record of it, or else the copy kept in the request.</summary>
    private MaterialItem? GetRequestedMaterial(TilePosition position, PartyActionRequest request, MaterialKind kind)
    {
        if (!string.IsNullOrEmpty(request.ItemId)
            && World.GetGatheringMaterials(position, request.ActionType)?
                .FirstOrDefault(item => item.Id.Equals(request.ItemId, StringComparison.OrdinalIgnoreCase)) is { } tileMaterial)
        {
            return tileMaterial;
        }

        return request.ItemName is { } name && request.ItemLevel is { } level && request.ItemWeight is { } weight
            ? new MaterialItem(name, level, weight, request.ItemId ?? "", kind)
            : null;
    }

    private void AdvanceTraining(GameParty party, PartyActionState state, float deltaTime)
    {
        if (state.Request.Lesson is not { } lesson
            || !Powers.SupportsValue(lesson.Technique.Value)
            || party.Members.FirstOrDefault(member => member.Id == lesson.HeroId) is not { IsAlive: true } hero)
        {
            party.ActionQueue.Clear();
            return;
        }

        while (true)
        {
            var remaining = Math.Max(0, state.CurrentDuration - state.CurrentTime);
            if (deltaTime < remaining)
            {
                state.AddProgress(deltaTime);
                return;
            }

            state.AddProgress(remaining);
            deltaTime -= remaining;
            state.MarkExecuted(TakeTrainingTest(party, hero, lesson));
            if (CompleteCurrentActionIfFinished(party) is not null)
            {
                lesson.Technique.TeachTo(hero.Knowledge, Powers);
                RecordActivity(party, ActivityEventKind.TrainingCompleted, subject: lesson.MasterName, actor: hero);
                return;
            }
        }
    }

    /// <summary>Rolls one Lore test of a lesson and returns the progress it adds.</summary>
    private int TakeTrainingTest(GameParty party, Creature hero, TrainingLesson lesson)
    {
        var test = _skillTests.Roll(hero, SkillType.Lore, TrainingConfig.TestLevel, RollKind.Training, CreateRollRecorder(party),
            lesson.MasterName, Config.Training.ProgressionLevel);
        return TrainingConfig.GetProgress(test);
    }

    private void AdvanceCrafting(GameParty party, PartyActionState state, float deltaTime)
    {
        if (state.Request.Crafting is not { } order || ActingHero(party, state.Request) is not { IsAlive: true } crafter)
        {
            party.ActionQueue.Clear();
            return;
        }

        var outcomes = new Dictionary<CraftingOutcome, int>();
        while (true)
        {
            if (order.CountCraftable(crafter.Inventory) == 0)
            {
                party.ActionQueue.Clear();
                break;
            }

            if (!Config.Carrying.CanCarry(crafter, order.WeightChange))
            {
                StopBecauseInventoryIsFull(party, state, crafter);
                break;
            }

            var remaining = Math.Max(0, state.CurrentDuration - state.CurrentTime);
            if (deltaTime < remaining)
            {
                state.AddProgress(deltaTime);
                break;
            }

            state.AddProgress(remaining);
            deltaTime -= remaining;
            var outcome = AttemptCraft(party, crafter, order, state.ConsecutiveFailures);
            outcomes[outcome] = outcomes.GetValueOrDefault(outcome) + 1;
            if (outcome == CraftingOutcome.Failed)
            {
                state.RecordFailure();
            }
            else
            {
                state.ClearFailures();
            }

            if (outcome != CraftingOutcome.Crafted)
            {
                state.RestartCycle();
                continue;
            }

            state.MarkExecuted();
            if (CompleteCurrentActionIfFinished(party) is not null)
            {
                break;
            }
        }

        foreach (var (outcome, count) in outcomes)
        {
            var kind = outcome switch
            {
                CraftingOutcome.Crafted => ActivityEventKind.ItemCrafted,
                CraftingOutcome.MaterialLost => ActivityEventKind.CraftingMaterialLost,
                _ => ActivityEventKind.CraftingFailed
            };
            RecordCrafting(party, kind, order, count, crafter);
        }
    }

    /// <summary>
    /// History names processed materials, such as ingots, by their own kind, catalog items, such as potions, by their own
    /// name, and equipment by its material.
    /// </summary>
    private void RecordCrafting(GameParty party, ActivityEventKind kind, CraftingOrder order, int quantity, Creature crafter)
    {
        if (order.Recipe.ProductItemId is not null)
        {
            RecordActivity(party, kind, subject: order.ProductName, quantity: quantity, actor: crafter);
            return;
        }

        if (order.Recipe.Produces is { } product)
        {
            RecordActivity(party, kind, subject: order.ProductName, quantity: quantity, actor: crafter, materialKind: product);
            return;
        }

        RecordActivity(party, kind, subject: order.Recipe.EquipmentName, quantity: quantity, actor: crafter, material: order.Material.Name);
    }

    private CraftingOutcome AttemptCraft(GameParty party, Creature crafter, CraftingOrder order, int previousFailures)
    {
        var test = _gatheringAndCraftingTests.Roll(crafter, order.Recipe.Workshop.Skill(), order.Material.Level, RollKind.Crafting,
            CreateRollRecorder(party), order.Recipe.EquipmentName, allowUnpairedSkill: order.Recipe.Workshop == Workshop.Tailor);
        var outcome = Config.Crafting.Resolve(test, previousFailures);
        if (outcome != CraftingOutcome.Failed)
        {
            order.TryConsumeMaterial(crafter.Inventory);
        }
        if (outcome == CraftingOutcome.Crafted)
        {
            crafter.Inventory.AddItem(order.CreateItem(_items), PlayTimeSeconds);
        }

        return outcome;
    }

    /// <summary>Ends a gathering or crafting action once its hero cannot carry what it would produce next.</summary>
    private void StopBecauseInventoryIsFull(GameParty party, PartyActionState state, Creature hero)
    {
        FailAutomationIfCurrentActionIsAutomated(party, state, $"{hero.Name} can't carry anything else.");
        party.ActionQueue.Clear();
        RecordActivity(party, ActivityEventKind.InventoryFull, actor: hero);
    }

    private static void NotifyAutomationActionCompleted(GameParty party, PartyActionState? completed)
    {
        if (completed?.Request.AutomationActionId is null)
        {
            return;
        }

        party.Automation.Runner.CompleteAction(completed.Request.AutomationActionId, completed.PassedTime);
    }

    private static MacroRecordingSession? GetRecordingForAction(GameParty party, PartyActionRequest request) =>
        party.Automation.Recording is { } recording && recording.Id == request.RecordingId ? recording : null;

    private static void FailAutomationIfCurrentActionIsAutomated(GameParty party, PartyActionState state, string message)
    {
        if (state.Request.AutomationActionId is not null)
        {
            party.Automation.Runner.Fail(message);
        }
    }

    private static void FailActiveAutomationForDefeatedParty(GameParty party)
    {
        if (party.Automation.Runner.State is ProgramRunnerState.Running
            or ProgramRunnerState.PauseRequested
            or ProgramRunnerState.Paused
            or ProgramRunnerState.StopRequested)
        {
            party.Automation.Runner.Fail("Party cannot run map actions.");
        }
    }

    /// <summary>
    /// The fighters of the party (heroes and animals) and, while the party fights, the monsters recover life and Spirit Points passively. A creature in combat is read through its
    /// combatant, so its active effects count.
    /// </summary>
    private void AdvancePassiveRecovery(GameParty party, float deltaTime)
    {
        var combat = party.IsInCombat && _combats.TryGetValue(party.Id, out var active) ? active : null;
        foreach (var hero in party.Fighters)
        {
            var combatant = combat?.Heroes.FirstOrDefault(candidate => candidate.Creature == hero);
            if (combatant is null)
            {
                hero.AdvancePassiveRecovery(deltaTime, Config.Recovery);
            }
            else
            {
                combatant.AdvancePassiveRecovery(deltaTime, Config.Recovery);
            }
        }

        foreach (var monster in combat?.Monsters ?? [])
        {
            monster.AdvancePassiveRecovery(deltaTime, Config.Recovery);
        }
    }

    /// <summary>Power cooldowns run in play time; in combat the combat runs them, for monsters too.</summary>
    private void AdvancePowerCooldowns(float deltaTime)
    {
        foreach (var fighter in Parties.All.Where(party => !party.IsInCombat).SelectMany(party => party.Fighters))
        {
            fighter.PowerCooldowns.Advance(deltaTime);
        }
    }

    private void RunCombatTurn(GameParty party, float deltaTime)
    {
        if (!_combats.TryGetValue(party.Id, out var combat))
        {
            party.IsInCombat = false;
            return;
        }

        combat.RunTurn(deltaTime);
        if (combat.State == CombatState.Ongoing)
        {
            return;
        }

        _combats.Remove(party.Id);
        DetachCombat(party.Id, combat);
        party.IsInCombat = false;
        RemoveFallenAnimals(party);

        if (combat.State == CombatState.MonstersVictory)
        {
            RecordActivity(party, ActivityEventKind.HeroDefeated);
            HandlePartyDeath(party);
        }
        else if (combat.State == CombatState.HeroesVictory)
        {
            RecordActivity(party, ActivityEventKind.CombatWon);
            PromoteLivingLeader(party);
            CollectCombatLoot(party, combat);
            RecordExplorationVictory(party);
        }
    }

    /// <summary>Rolls what the defeated monsters drop and hands it to the heroes.</summary>
    private void CollectCombatLoot(GameParty party, CombatInstance combat)
    {
        var sources = combat.Monsters.Select(monster =>
            (Monster: (Creature?)monster.Creature, Drops: _monsterDrops.DropsOf(monster.MonsterTemplateId ?? monster.Creature.Name)));
        HandOutLoot(party, _lootRoller.Roll(sources, CreateRollRecorder(party)));
    }

    /// <summary>Hands <paramref name="loot"/> to the heroes; what they cannot carry stays on the ground.</summary>
    private void HandOutLoot(GameParty party, IEnumerable<Item> loot)
    {
        foreach (var stack in loot)
        {
            var leftover = GiveLoot(party, stack);
            if (leftover > 0)
            {
                Ground.Drop(party.Position, stack.WithQuantity(leftover), PlayTimeSeconds);
                RecordActivity(party, ActivityEventKind.LootLeftOnGround, subject: stack.Name, quantity: leftover);
            }
        }
    }

    /// <summary>Whether the group stands where loot lies on the ground.</summary>
    public bool HasGroundLoot(string partyId)
    {
        var party = Parties.Get(partyId);
        return Ground.At(party.Position, PlayTimeSeconds).Count > 0;
    }

    /// <summary>
    /// Picks up the loot lying where the group stands, as much as the heroes can carry without being slowed.
    /// Returns whether anything was picked up.
    /// </summary>
    public bool CollectGroundLoot(string partyId)
    {
        var party = Parties.Get(partyId);
        if (!CanExchangeItems(party) || !party.CanRunMapActions)
        {
            return false;
        }

        var collected = false;
        Ground.Collect(party.Position, PlayTimeSeconds, stack =>
        {
            var leftover = GiveLoot(party, stack);
            collected |= leftover < stack.Quantity;
            return leftover;
        });
        return collected;
    }

    /// <summary>Gives a stack to the living heroes in order and returns how many units nobody could take.</summary>
    private int GiveLoot(GameParty party, Item stack)
    {
        var distribution = _lootDistributor.Give(party.Members.Where(member => member.IsAlive), stack, PlayTimeSeconds);
        foreach (var (hero, quantity) in distribution.Shares)
        {
            RecordActivity(party, ActivityEventKind.ItemLooted, subject: stack.Name, quantity: quantity, actor: hero);
        }

        return distribution.Leftover;
    }

    private void HandlePartyDeath(GameParty party)
    {
        StopRunningPlan(party, "The party was defeated.");
        FailActiveAutomationForDefeatedParty(party);
        party.ActionQueue.Clear();
        party.EncounterState.Reset();
    }

    private void RecordProgramTransition(GameParty party, ProgramRunnerState previous)
    {
        var runner = party.Automation.Runner;
        if (runner.State == previous)
        {
            return;
        }

        ActivityEventKind? kind = runner.State switch
        {
            ProgramRunnerState.Running when previous == ProgramRunnerState.Paused => ActivityEventKind.ProgramResumed,
            ProgramRunnerState.Running => ActivityEventKind.ProgramStarted,
            ProgramRunnerState.Paused => ActivityEventKind.ProgramPaused,
            ProgramRunnerState.Idle => ActivityEventKind.ProgramEnded,
            ProgramRunnerState.Error => ActivityEventKind.ProgramFailed,
            _ => null
        };
        if (kind is { } activity)
        {
            RecordActivity(party, activity, subject: runner.ErrorMessage);
        }
    }

    private void RecordActivity(GameParty party, ActivityEventKind kind, TilePosition? position = null,
        string? subject = null, int quantity = 0, long coins = 0, Creature? actor = null, RollResult? roll = null,
        string? material = null, MaterialKind? materialKind = null, int? level = null, float? value = null)
    {
        ActivityHistory.Add(new ActivityHistoryEntry(PlayTimeSeconds, party.Id, kind, position ?? party.Position,
            subject, quantity, coins, roll, ActorName: (actor ?? party.Leader)?.Name,
            HeroIds: party.Members.Select(member => member.Id).ToArray(), Material: material, MaterialKind: materialKind, Level: level, Value: value));
    }

    /// <summary>The history names the level only of materials whose level is not fixed by the catalog.</summary>
    private static int? LevelToTell(MaterialItem material) => material.Kind is { } kind && !kind.HasCatalogLevel() ? material.Level : null;

    /// <summary>
    /// Notes every roll in the roll journal, in the party's history when the advanced view is on, and always notes the points
    /// a hero gains.
    /// </summary>
    private Action<RollResult> CreateRollRecorder(GameParty party) => roll =>
    {
        var hero = party.Members.FirstOrDefault(member => member.Name == roll.Actor);
        RollJournal.Record(RollJournalEntry.From(roll, CreateJournalContext(party, hero is not null, roll.Actor is not null), DateTime.UtcNow));
        if (hero is not null && roll is { Success: true, Kind: RollKind.SkillProgression or RollKind.AttributeProgression })
        {
            RecordStatIncrease(party, hero, roll);
        }

        if (ActivityHistory.AdvancedEnabled)
        {
            RecordActivity(party, ActivityEventKind.Roll, actor: hero, roll: roll with { Detail = null });
        }
    };

    private RollJournalContext CreateJournalContext(GameParty party, bool actorIsHero, bool hasActor) => new(
        party.Id, PlayTimeSeconds, party.Position.X, party.Position.Y, World.GetZone(party.Position)?.Level,
        _combats.GetValueOrDefault(party.Id)?.EncounterId,
        !hasActor ? null : actorIsHero ? RollActorSide.Hero : RollActorSide.Monster);

    private void RecordStatIncrease(GameParty party, Creature hero, RollResult roll)
    {
        if (roll.Kind == RollKind.SkillProgression && Enum.TryParse<SkillType>(roll.Subject, out var skill))
        {
            RecordActivity(party, ActivityEventKind.SkillIncreased, subject: roll.Subject, actor: hero, value: hero.Skills[skill].Points);
        }
        else if (roll.Kind == RollKind.AttributeProgression && Enum.TryParse<AttributeType>(roll.Subject, out var attribute))
        {
            RecordActivity(party, ActivityEventKind.AttributeIncreased, subject: roll.Subject, actor: hero, value: hero.Attributes[attribute].Points);
        }
    }

    private int GetCurrentItemQuantity(GameParty party, PartyActionRequest request)
    {
        return request.ItemName is null || request.ItemLevel is null || ActingHero(party, request) is not { } gatherer
            ? 0
            : gatherer.Inventory.GetQuantity(string.IsNullOrEmpty(request.ItemId) ? request.ItemName : request.ItemId, request.ItemLevel.Value);
    }

    private void SyncScreen()
    {
        UI.CurrentScreen = Parties.Selected?.IsInCombat == true ? Screen.Combat : Screen.Map;
    }
}
