using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Discovery;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Data;

public static class SaveValidation
{
    public static void Validate(SaveData save, PowerCatalog? powers = null)
    {
        if (save.SaveVersion != SaveData.CurrentVersion)
        {
            throw new InvalidOperationException($"Unsupported save version: {save.SaveVersion}.");
        }

        if (!Enum.TryParse<Screen>(save.CurrentScreen, ignoreCase: false, out _))
        {
            throw new InvalidOperationException($"CurrentScreen is invalid in save: {save.CurrentScreen}.");
        }

        if (save.CombatStatistics is { } statistics)
        {
            ValidateCombatCounts(statistics.EncountersFaced);
            ValidateCombatCounts(statistics.MonstersKilled);
        }

        ValidateBestiary(save.Bestiary);

        var activeCombatPartyIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var combat in save.ActiveCombats)
        {
            if (!activeCombatPartyIds.Add(combat.PartyId))
            {
                throw new InvalidOperationException($"Duplicate active combat for party: {combat.PartyId}.");
            }
        }

        var partyIds = new HashSet<string>(StringComparer.Ordinal);
        var partiesById = new Dictionary<string, PartySaveData>(StringComparer.Ordinal);
        foreach (var party in save.Parties)
        {
            if (!partyIds.Add(party.PartyId))
            {
                throw new InvalidOperationException($"Duplicate PartyId in save: {party.PartyId}.");
            }

            partiesById.Add(party.PartyId, party);

            ValidateQueue(party.PartyId, party.ActionQueue);
            ValidatePlan(party);
            ValidateAutomation(party.PartyId, party.Automation);
            ValidateEncounterState(party);
            foreach (var member in party.Members)
            {
                ValidateCreature(member, powers);
                ValidateInventory(member.Name, member.InventoryItems ?? []);
                if (member.Companion is { } animal)
                {
                    ValidateCreature(animal.Creature, powers);
                }

                if (member.Mount is { } mount)
                {
                    ValidateCreature(mount, powers);
                    ValidateInventory(mount.Name, mount.InventoryItems ?? []);
                }
            }

            if (party.Coins < 0)
            {
                throw new InvalidOperationException($"Party {party.PartyId} has a negative coin balance.");
            }

            if (party.IsInCombat && !activeCombatPartyIds.Contains(party.PartyId))
            {
                throw new InvalidOperationException($"Party {party.PartyId} is marked in combat but missing active combat.");
            }
        }

        if (save.SelectedPartyId is not null && !partyIds.Contains(save.SelectedPartyId))
        {
            throw new InvalidOperationException($"SelectedPartyId not found in save: {save.SelectedPartyId}.");
        }

        ValidateHouse(save.House, powers);

        foreach (var loot in save.GroundLoot ?? [])
        {
            if (loot is null || loot.Item is null || loot.Position is null || loot.Item.Quantity <= 0 || !float.IsFinite(loot.Item.Weight)
                || loot.Item.Weight < 0 || !double.IsFinite(loot.ExpiresAtSeconds) || loot.ExpiresAtSeconds < 0
                || loot.Item.Uses is { } uses && !uses.IsValid())
            {
                throw new InvalidOperationException("The save has invalid loot on the ground.");
            }
        }

        foreach (var entry in save.ActivityHistory ?? [])
        {
            if (entry is null || !partyIds.Contains(entry.PartyId) || !Enum.IsDefined(entry.Kind)
                || !double.IsFinite(entry.PlayTimeSeconds) || entry.PlayTimeSeconds < 0
                || entry.PlayTimeSeconds > save.PlayTimeSeconds || entry.Quantity < 0 || entry.Coins < 0
                || entry.Sequence < 0 || (entry.Kind == ActivityEventKind.Roll) != entry.Roll.HasValue)
            {
                throw new InvalidOperationException("Save has an invalid activity history entry.");
            }

            if (entry.Roll is { } roll && (!Enum.IsDefined(roll.Kind) || roll.Value < roll.Min || roll.Value > roll.Max
                || (roll.Total is { } total && !float.IsFinite(total))
                || (roll.Threshold is { } threshold && !float.IsFinite(threshold))))
            {
                throw new InvalidOperationException("Save has an invalid activity history roll.");
            }
        }

        foreach (var combat in save.ActiveCombats)
        {
            if (!partiesById.TryGetValue(combat.PartyId, out var party))
            {
                throw new InvalidOperationException($"ActiveCombat.PartyId not found in save: {combat.PartyId}.");
            }

            if (!party.IsInCombat)
            {
                throw new InvalidOperationException($"Active combat party is not marked in combat: {combat.PartyId}.");
            }

            ValidateCombatCasts(party, combat, powers);
        }
    }

    private static void ValidateBestiary(IReadOnlyList<BestiaryEntry>? entries)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (entries is not null && entries.Any(entry => entry is null || entry.Progress < 0
            || string.IsNullOrWhiteSpace(entry.MonsterId) || string.IsNullOrWhiteSpace(entry.Name) || !ids.Add(entry.MonsterId)))
        {
            throw new InvalidOperationException("Invalid bestiary in save.");
        }
    }

    private static void ValidateCombatCounts(IReadOnlyList<CombatCount>? counts)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (counts is null || counts.Any(entry => entry is null || entry.Count <= 0
            || string.IsNullOrWhiteSpace(entry.Id) || string.IsNullOrWhiteSpace(entry.Name) || !ids.Add(entry.Id)))
        {
            throw new InvalidOperationException("Invalid combat statistics in save.");
        }
    }

    private static void ValidateCreature(CreatureSaveData creature, PowerCatalog? powers)
    {
        if (creature.SpiritPoints is < 0 || !Creature.IsValidRecoveryProgress(creature.PassiveSpiritRecoverySeconds)
            || !Creature.IsValidRecoveryProgress(creature.PassiveLifeRecoverySeconds))
        {
            throw new InvalidOperationException($"Creature {creature.Name} has invalid Spirit Points or passive recovery progress.");
        }

        if (creature.CombatStrategy?.Any(rule => rule is null || !rule.IsValid()) == true)
        {
            throw new InvalidOperationException($"Creature {creature.Name} has an invalid combat strategy.");
        }

        if (creature.Knowledge?.IsValid() == false)
        {
            throw new InvalidOperationException($"Creature {creature.Name} has invalid combat knowledge.");
        }

        if (creature.KnownPlaceIds?.Any(string.IsNullOrWhiteSpace) == true)
        {
            throw new InvalidOperationException($"Creature {creature.Name} has invalid known place IDs.");
        }

        if (creature.GossipProgress?.Any(pair => string.IsNullOrWhiteSpace(pair.Key) || pair.Value < 0) == true)
        {
            throw new InvalidOperationException($"Creature {creature.Name} has invalid gossip progress.");
        }

        if (creature.Traits?.IsValid() == false)
        {
            throw new InvalidOperationException($"Creature {creature.Name} has an invalid innate effect or damage reaction.");
        }

        if (powers is not null)
        {
            foreach (var rule in creature.CombatStrategy ?? [])
            {
                powers.Get(rule.Power, rule.PowerId);
            }

            if (creature.Knowledge?.PowerIds?.FirstOrDefault(id => !powers.Contains(id)) is { } unknownPower)
            {
                throw new InvalidOperationException($"Creature {creature.Name} knows an unknown power: {unknownPower}.");
            }
        }

        var equipment = creature.Equipment;
        if ((equipment.MainHand is { } mainHand && (mainHand.Level <= 0 || !Equipment.CanEquip(EquipmentSlot.MainHand, mainHand)))
            || (equipment.Offhand is { } offhand && (offhand.Level <= 0 || !Equipment.CanEquip(EquipmentSlot.Offhand, offhand)))
            || (equipment.Chest is { } chest && chest.Level <= 0))
        {
            throw new InvalidOperationException($"Creature {creature.Name} has an incompatible weapon.");
        }

        if (equipment.AdditionalItems is not { Count: > 0 } additionalItems)
        {
            return;
        }

        var occupied = new HashSet<EquipmentSlot>();
        if (equipment.Offhand is not null)
        {
            occupied.Add(EquipmentSlot.Offhand);
        }

        foreach (var item in additionalItems)
        {
            if (item is null || item.Level <= 0 || string.IsNullOrWhiteSpace(item.Name)
                || !Equipment.CanEquip(item.Slot, item) || !occupied.Add(item.Slot))
            {
                throw new InvalidOperationException($"Creature {creature.Name} has invalid or duplicate equipment.");
            }
        }
    }

    private static void ValidateCombatCasts(PartySaveData party, CombatSaveData combat, PowerCatalog? powers)
    {
        foreach (var monster in combat.Monsters)
        {
            ValidateCreature(monster.Creature, powers);
        }

        ValidateCombatEffects(party, combat);

        if (combat.Heroes.Any(hero => !float.IsFinite(hero.PowerDelayRemaining) || hero.PowerDelayRemaining < 0)
            || combat.Monsters.Any(monster => !float.IsFinite(monster.PowerDelayRemaining) || monster.PowerDelayRemaining < 0))
        {
            throw new InvalidOperationException($"Party {party.PartyId} has an invalid power delay in combat.");
        }

        if (!combat.Heroes.Any(hero => hero.ActiveCast is not null)
            && !combat.Monsters.Any(monster => monster.ActiveCast is not null))
        {
            return;
        }

        if (combat.Heroes.Any(hero => hero.MemberIndex < 0 || hero.MemberIndex >= party.Members.Count))
        {
            throw new InvalidOperationException($"Party {party.PartyId} has an invalid hero member index in combat.");
        }

        var casts = combat.Heroes.Where(hero => hero.ActiveCast is not null)
            .Select(hero => (Cast: hero.ActiveCast!, HeroCaster: true, CasterId: HeroCombatantId(party, hero)))
            .Concat(combat.Monsters.Where(monster => monster.ActiveCast is not null)
                .Select(monster => (Cast: monster.ActiveCast!, HeroCaster: false, CasterId: monster.Creature.Id)));
        foreach (var (cast, heroCaster, casterId) in casts)
        {
            if (!Enum.IsDefined(cast.Power) || string.IsNullOrWhiteSpace(cast.TargetCreatureId)
                || (cast.PowerId is not null && string.IsNullOrWhiteSpace(cast.PowerId))
                || !float.IsFinite(cast.RemainingSeconds) || cast.RemainingSeconds <= 0)
            {
                throw new InvalidOperationException($"Party {party.PartyId} has an invalid active combat cast.");
            }

            powers?.Get(cast.Power, cast.PowerId);

            var heroMatches = combat.Heroes.Count(candidate => HeroCombatantId(party, candidate) == cast.TargetCreatureId);
            var monsterMatches = combat.Monsters.Count(candidate => candidate.Creature.Id == cast.TargetCreatureId);
            var targetSide = cast.TargetCreatureId == casterId ? CombatRuleTarget.Self
                : heroCaster == (heroMatches == 1) ? CombatRuleTarget.Allies
                : CombatRuleTarget.Enemies;
            if (heroMatches + monsterMatches != 1 || !cast.Power.AllowedTargets().Contains(targetSide))
            {
                throw new InvalidOperationException($"Party {party.PartyId} has an invalid active combat cast target.");
            }
        }
    }

    /// <summary>The creature id of a hero side combatant: the hero at its member index, or that hero's animal.</summary>
    private static string? HeroCombatantId(PartySaveData party, HeroCombatantSaveData hero) =>
        hero.IsCompanion ? party.Members[hero.MemberIndex].Companion?.Creature.Id : party.Members[hero.MemberIndex].Id;

    private static void ValidateCombatEffects(PartySaveData party, CombatSaveData combat)
    {
        var effects = combat.Heroes.SelectMany(hero => hero.ActiveEffects ?? [])
            .Concat(combat.Monsters.SelectMany(monster => monster.ActiveEffects ?? []));
        if (effects.Any(effect => effect is null || string.IsNullOrWhiteSpace(effect.EffectId) || !float.IsFinite(effect.Scaling)
            || !float.IsFinite(effect.RemainingSeconds) || effect.RemainingSeconds <= 0
            || !float.IsFinite(effect.ElapsedSeconds) || effect.ElapsedSeconds < 0))
        {
            throw new InvalidOperationException($"Party {party.PartyId} has an invalid active effect in combat.");
        }
    }

    private static void ValidateQueue(string partyId, ActionQueueSaveData queue)
    {
        if (queue.Current is not null)
        {
            ValidateState(partyId, queue.Current);
        }

        foreach (var pending in queue.Pending)
        {
            ValidateRequest(partyId, pending);
        }
    }

    private static void ValidatePlan(PartySaveData party)
    {
        if (party.Plan is not { } plan)
        {
            return;
        }

        if (!Enum.IsDefined(plan.Status) || plan.Steps is null || plan.Steps.Any(step => step?.IsValid() != true)
            || plan.CompletedSteps < 0 || plan.CompletedSteps > plan.Steps.Count
            || (plan.Status == PartyPlanStatus.Draft && plan.CompletedSteps != 0)
            || (plan.Status == PartyPlanStatus.Running && plan.CompletedSteps == plan.Steps.Count)
            || (plan.Status == PartyPlanStatus.Completed && plan.CompletedSteps != plan.Steps.Count)
            || (plan.IsWorking && plan.Status != PartyPlanStatus.Running))
        {
            throw new InvalidOperationException($"Party {party.PartyId} has an invalid action plan.");
        }
    }

    private static void ValidateRequest(string partyId, PartyActionRequestSaveData request)
    {
        if (!float.IsFinite(request.TimeToExecute) || request.TimeToExecute < 0)
        {
            throw new InvalidOperationException($"Party {partyId} action TimeToExecute cannot be negative.");
        }

        if (request.EndTime is not null && (!float.IsFinite(request.EndTime.Value) || request.EndTime.Value < 0))
        {
            throw new InvalidOperationException($"Party {partyId} action EndTime must be finite and non-negative.");
        }

        if (request.ItemWeight is not null && (!float.IsFinite(request.ItemWeight.Value) || request.ItemWeight.Value < 0))
        {
            throw new InvalidOperationException($"Party {partyId} action ItemWeight must be finite and non-negative.");
        }

        if (request.ActionType == "Travel" && request.Destination is null)
        {
            throw new InvalidOperationException($"Party {partyId} Travel action missing Destination.");
        }

        var timeLimited = request.EndType == nameof(PartyActionEndType.ByTime) && request.EndTime is > 0;
        var indefinite = request.EndType == nameof(PartyActionEndType.UntilStopped);
        if (request.ActionType is nameof(PartyActionType.Explore) or nameof(PartyActionType.Rest)
            && ((!indefinite && !timeLimited) || request.TimeToExecute <= 0))
        {
            throw new InvalidOperationException($"Party {partyId} has an invalid {request.ActionType} action.");
        }

        var isTraining = request.ActionType == nameof(PartyActionType.Train);
        if (isTraining != request.Lesson is not null
            || request.Lesson is { } lesson && (string.IsNullOrWhiteSpace(lesson.MasterId) || string.IsNullOrWhiteSpace(lesson.MasterName)
                || string.IsNullOrWhiteSpace(lesson.HeroId) || lesson.Technique?.IsValid() != true
                || request.EndType != nameof(PartyActionEndType.ByCount) || request.LimitCount is not > 0 || request.TimeToExecute <= 0))
        {
            throw new InvalidOperationException($"Party {partyId} has an invalid training action.");
        }

        var isCrafting = request.ActionType == nameof(PartyActionType.Craft);
        if (isCrafting != request.Crafting is not null
            || request.Crafting is { } order && (!order.IsValid() || request.EndType != nameof(PartyActionEndType.ByCount)
                || request.LimitCount is not > 0 || request.TimeToExecute <= 0))
        {
            throw new InvalidOperationException($"Party {partyId} has an invalid crafting action.");
        }

        if (request.ActionType == nameof(PartyActionType.Build) && (!Enum.TryParse<HousePart>(request.ItemId, out _)
            || request.EndType is not (nameof(PartyActionEndType.ByCount) or nameof(PartyActionEndType.UntilStopped)) || request.TimeToExecute <= 0))
        {
            throw new InvalidOperationException($"Party {partyId} has an invalid building action.");
        }

        if (request.ActionType == nameof(PartyActionType.Gossip) && (string.IsNullOrWhiteSpace(request.ItemId)
            || request.EndType != nameof(PartyActionEndType.ByCount) || request.LimitCount is not > 0 || request.TimeToExecute <= 0))
        {
            throw new InvalidOperationException($"Party {partyId} has an invalid gossip action.");
        }

        if (request.TravelStepTimes is { } steps && (request.ActionType != nameof(PartyActionType.Travel)
            || request.EndType != nameof(PartyActionEndType.ByCount) || steps.Count == 0
            || steps.Count != request.Path.Count || steps.Count != request.LimitCount
            || steps.Any(step => !float.IsFinite(step) || step <= 0)))
        {
            throw new InvalidOperationException($"Party {partyId} travel action has invalid step durations.");
        }

        if (request.TravelPurpose is not null && (request.TravelStepTimes is null
            || request.TravelPurpose is not (nameof(TravelPurpose.ReturnToOrigin) or nameof(TravelPurpose.ManualSpiritToChurch))))
        {
            throw new InvalidOperationException($"Party {partyId} travel action has an invalid return purpose.");
        }

        if (request.OutboundProgress is { } outbound && (request.TravelPurpose != nameof(TravelPurpose.ReturnToOrigin)
            || !float.IsFinite(outbound.Duration) || outbound.Duration <= 0
            || !float.IsFinite(outbound.Elapsed) || outbound.Elapsed <= 0 || outbound.Elapsed > outbound.Duration))
        {
            throw new InvalidOperationException($"Party {partyId} has invalid outbound progress for the return trip.");
        }

        var isGathering = Enum.TryParse<PartyActionType>(request.ActionType, out var actionType) && GatheringAction.IsGathering(actionType);
        var tileDecidesMaterial = isGathering && request.ItemName is null && request.ItemLevel is null
            && request.ItemWeight is null && request.EndType != nameof(PartyActionEndType.ByItemQuantity);
        if (isGathering && !tileDecidesMaterial
            && (string.IsNullOrWhiteSpace(request.ItemName) || request.ItemLevel is null || request.ItemWeight is null))
        {
            throw new InvalidOperationException($"Party {partyId} collection action missing item fields.");
        }

        var countLimited = request.EndType == nameof(PartyActionEndType.ByCount) && request.LimitCount is > 0;
        if (request.IsDirectGathering && (!isGathering || (!indefinite && !countLimited) || request.TimeToExecute <= 0))
        {
            throw new InvalidOperationException($"Party {partyId} direct gathering action has invalid settings.");
        }
    }

    private static void ValidateState(string partyId, PartyActionStateSaveData state)
    {
        if (!float.IsFinite(state.CurrentTime) || !double.IsFinite(state.PassedTime) || state.CurrentTime < 0 || state.PassedTime < 0 || state.ExecutedCount < 0
            || state.ConsecutiveFailures < 0 || state.ExplorationSecondsSinceReset is { } explorationSeconds
                && (!double.IsFinite(explorationSeconds) || explorationSeconds < 0))
        {
            throw new InvalidOperationException($"Party {partyId} action state has invalid progress values.");
        }

        if (state.Exploration is { } exploration && (state.Request.ActionType != nameof(PartyActionType.Explore)
            || exploration.LevelIndex < 0 || exploration.Victories < 0 || exploration.VictoriesBeforeBoss <= 0))
        {
            throw new InvalidOperationException($"Party {partyId} has invalid exploration progress.");
        }

        if (state.Shelter is { } shelter && (state.Request.ActionType != nameof(PartyActionType.Rest)
            || string.IsNullOrWhiteSpace(shelter.ItemId) || shelter.Level < 1))
        {
            throw new InvalidOperationException($"Party {partyId} has an invalid rest shelter.");
        }

        if (state.CautiousSpeed is { } speed && (!state.Request.Cautious || !float.IsFinite(speed) || speed <= 0 || speed > 1))
        {
            throw new InvalidOperationException($"Party {partyId} has invalid cautious speed.");
        }

        ValidateRequest(partyId, state.Request);
    }

    private static void ValidateAutomation(string partyId, AutomationSaveData automation)
    {
        var macroIds = new HashSet<string>(automation.Macros.Select(macro => macro.Id), StringComparer.Ordinal);
        foreach (var step in automation.Program.Steps)
        {
            if (!macroIds.Contains(step.MacroId))
            {
                throw new InvalidOperationException($"Party {partyId} Program step references missing Macro: {step.MacroId}.");
            }
        }
    }

    private static void ValidateHouse(HouseSaveData? house, PowerCatalog? powers)
    {
        if (house is null)
        {
            return;
        }

        var parts = house.Site?.Parts ?? [];
        if (house.Position is null || string.IsNullOrWhiteSpace(house.BuiltTypeId) && house.Site is null
            || house.Site is { } site && (string.IsNullOrWhiteSpace(site.TypeId) || site.Parts.Select(part => part.Part).Distinct().Count() != parts.Count
                || parts.Any(part => !Enum.IsDefined(part.Part) || part.Progress < 0)))
        {
            throw new InvalidOperationException("The save has an invalid house.");
        }

        ValidateInventory("The house storage", house.Storage ?? []);
        ValidateInventory("The house furniture", house.Furniture ?? []);
        if ((house.Workstations ?? []).Any(workshop => !Enum.IsDefined(workshop)) || house.Site is { Workstation: { } installing } && !Enum.IsDefined(installing))
        {
            throw new InvalidOperationException("The save has an invalid workstation.");
        }

        if ((house.StableClocks ?? []).Any(clock => string.IsNullOrWhiteSpace(clock.CreatureId) || !double.IsFinite(clock.SinceSeconds) || clock.SinceSeconds < 0))
        {
            throw new InvalidOperationException("The save has an invalid stable clock.");
        }

        if ((house.Garden ?? []).Any(plot => !new GardenPlot(plot.HerbId, plot.SeedLevel, plot.PlantedAtSeconds, plot.Harvested).IsValid()))
        {
            throw new InvalidOperationException("The save has an invalid garden plot.");
        }

        foreach (var deposit in parts.SelectMany(part => part.Deposits ?? []))
        {
            ValidateInventory("The house site", [deposit]);
        }

        foreach (var animal in house.KeptAnimals ?? [])
        {
            ValidateCreature(animal.Creature, powers);
        }

        foreach (var mount in house.KeptMounts ?? [])
        {
            ValidateCreature(mount, powers);
            ValidateInventory(mount.Name, mount.InventoryItems ?? []);
        }
    }

    private static void ValidateInventory(string heroName, IReadOnlyList<ItemSaveData> items)
    {
        foreach (var item in items)
        {
            if (item.Quantity <= 0 || !float.IsFinite(item.Weight) || item.Weight < 0 || item.Uses is { } uses && !uses.IsValid()
                || item.Batches is { Count: > 0 } batches && (batches.Sum(batch => batch.Quantity) != item.Quantity
                    || batches.Any(batch => batch.Quantity <= 0 || !double.IsFinite(batch.AcquiredAtSeconds) || batch.AcquiredAtSeconds < 0)))
            {
                throw new InvalidOperationException($"Hero {heroName} carries an invalid item: {item.Name}.");
            }
        }
    }

    private static void ValidateEncounterState(PartySaveData party)
    {
        if (!float.IsFinite(party.TravelSecondsSinceEncounterReset) || party.TravelSecondsSinceEncounterReset < 0)
        {
            throw new InvalidOperationException($"Party {party.PartyId} TravelSecondsSinceEncounterReset must be finite and non-negative.");
        }

        if (!float.IsFinite(party.GatheringSecondsSinceEncounterReset) || party.GatheringSecondsSinceEncounterReset < 0)
        {
            throw new InvalidOperationException($"Party {party.PartyId} GatheringSecondsSinceEncounterReset must be finite and non-negative.");
        }
    }
}
