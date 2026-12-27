using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Loot;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Data;

public static class SaveSnapshotBuilder
{
    public static SaveData Create(GameApplication application, DateTimeOffset savedAtUtc)
    {
        var save = new SaveData(
            SaveData.CurrentVersion,
            savedAtUtc,
            application.PlayTimeSeconds,
            application.UI.SelectedPartyId,
            application.UI.CurrentScreen.ToString(),
            application.Parties.All.Select(CreateParty).ToArray(),
            application.ActiveCombats.Select(pair => CreateCombat(pair.Key, pair.Value, application.Parties.Get(pair.Key))).ToArray(),
            application.ActivityHistory.EntriesWithRolls.ToArray(),
            application.ActivityHistory.AdvancedEnabled,
            new CombatStatisticsSaveData(
                application.CombatStatistics.EncountersFaced.ToArray(),
                application.CombatStatistics.MonstersKilled.ToArray()),
            application.Ground.All.Select(loot => new GroundLootSaveData(
                new TilePositionSaveData(loot.Position.X, loot.Position.Y), CreateItem(loot.Item), loot.ExpiresAtSeconds)).ToArray(),
            application.Bestiary.Entries.ToArray());

        SaveValidation.Validate(save);
        return save;
    }

    private static PartySaveData CreateParty(GameParty party)
    {
        return new PartySaveData(
            party.Id,
            CreatePosition(party.Position),
            party.IsInCombat,
            party.Members.Select(CreateCreature).ToArray(),
            CreateQueue(party.ActionQueue),
            CreateAutomation(party.Automation),
            party.EncounterState.TravelSecondsSinceReset,
            party.Coins,
            party.Name,
            party.OriginalHeroId,
            party.EncounterState.GatheringSecondsSinceReset,
            party.CautiousMode,
            party.Plan);
    }

    private static CreatureSaveData CreateCreature(Creature creature)
    {
        return new CreatureSaveData(
            creature.Name,
            creature.Life,
            CreateStats(creature.Attributes),
            CreateStats(creature.Skills),
            CreateStats(creature.Properties),
            new EquipmentSaveData(
                creature.Equipment.MainHand,
                creature.Equipment.Offhand,
                creature.Equipment.Chest,
                creature.Equipment.AdditionalItems.Values.OrderBy(item => item.Slot).ToArray(),
                creature.Equipment.ExtraMainHands.Count == 0 ? null : creature.Equipment.ExtraMainHands.ToArray()),
            creature.Id,
            creature.CombatStrategy.ToArray(),
            creature.Knowledge.ToData(),
            creature.Inventory.Items.Select(item => CreateItem(item, creature.Inventory)).ToArray(),
            creature.ArchetypeId,
            creature.KnownPlaceIds.Count == 0 ? null : creature.KnownPlaceIds.Order(StringComparer.OrdinalIgnoreCase).ToArray(),
            creature.SpiritPoints,
            creature.SpiritRecoverySeconds,
            creature.LifeRecoverySeconds,
            creature.OwnInnateBonuses.Count == 0 ? null : creature.OwnInnateBonuses,
            creature.OwnTraits.IsEmpty ? null : creature.OwnTraits,
            creature.Race?.Id,
            creature.TemplateId,
            LastingEffects: creature.LastingEffects.All.Count == 0
                ? null
                : creature.LastingEffects.All.Select(effect => new LastingEffectSaveData(effect.EffectId, effect.RemainingSeconds, effect.ElapsedSeconds, effect.Elixir)).ToArray(),
            PointsExcludeBonuses: true,
            OwnAttributeBonuses: creature.OwnStatBonuses.Attributes.Count == 0 ? null : creature.OwnStatBonuses.Attributes,
            OwnSkillBonuses: creature.OwnStatBonuses.Skills.Count == 0 ? null : creature.OwnStatBonuses.Skills,
            PowerCooldowns: creature.PowerCooldowns.All.Count == 0 ? null : creature.PowerCooldowns.All.ToDictionary(),
            Companion: creature.Companion is { } animal ? new TamedAnimalSaveData(CreateCreature(animal.Creature), animal.Terrain, animal.Focus?.Id, animal.TrainingProgress) : null);
    }

    private static IReadOnlyDictionary<string, StatSaveData> CreateStats<TStat>(StatBlock<TStat> stats)
        where TStat : struct, Enum
    {
        return stats.All.ToDictionary(
            pair => pair.Key.ToString(),
            pair => new StatSaveData(pair.Value.BasePoints));
    }

    private static ItemSaveData CreateItem(Item item, Inventory inventory) =>
        CreateItem(item) with
        {
            Batches = inventory.GetBatches(string.IsNullOrEmpty(item.Id) ? item.Name : item.Id, item.Level)
                .Select(batch => new ItemBatchSaveData(batch.Quantity, batch.AcquiredAtSeconds)).ToArray()
        };

    private static ItemSaveData CreateItem(Item item)
    {
        return new ItemSaveData(item.Name, item.Level, item.Weight, item.Quantity, item.Id, item.Kind, item.Material, item.Uses, item.Locked);
    }

    private static ActionQueueSaveData CreateQueue(PartyActionQueue queue)
    {
        return new ActionQueueSaveData(
            queue.Current is null ? null : CreateActionState(queue.Current),
            queue.PendingRequests.Select(CreateRequest).ToArray());
    }

    private static PartyActionStateSaveData CreateActionState(PartyActionState state)
    {
        return new PartyActionStateSaveData(
            CreateRequest(state.Request),
            state.CurrentTime,
            state.PassedTime,
            state.ExecutedCount,
            state.Started,
            state.CautiousSpeed,
            state.ConsecutiveFailures,
            state.Request.ActionType == PartyActionType.Explore || state.Shelter is not null ? state.EncounterSecondsSinceReset : null,
            state.Exploration is { } progress
                ? new ExplorationProgressSaveData(progress.LevelIndex, progress.Victories, progress.VictoriesBeforeBoss)
                : null,
            state.Shelter is { } shelter ? new RestShelterSaveData(shelter.ItemId, shelter.Level) : null);
    }

    private static PartyActionRequestSaveData CreateRequest(PartyActionRequest request)
    {
        return new PartyActionRequestSaveData(
            request.ActionType.ToString(),
            request.EndType.ToString(),
            request.TimeToExecute,
            request.LimitCount,
            request.EndTime,
            request.ItemName,
            request.ItemLevel,
            request.ItemWeight,
            request.Destination is null ? null : CreatePosition(request.Destination.Value),
            request.Path?.Select(CreatePosition).ToArray() ?? Array.Empty<TilePositionSaveData>(),
            request.AutomationActionId,
            request.IsDirectGathering,
            request.TravelStepTimes?.ToArray(),
            request.RecordingId,
            request.TravelOrigin is { } origin ? CreatePosition(origin) : null,
            request.TravelPurpose == TravelPurpose.Outbound ? null : request.TravelPurpose.ToString(),
            request.OutboundProgress,
            request.Cautious,
            request.ItemId,
            request.Lesson,
            request.Crafting,
            request.HeroId);
    }

    private static AutomationSaveData CreateAutomation(PartyAutomation automation)
    {
        return new AutomationSaveData(
            automation.Recording is null ? null : CreateRecording(automation.Recording),
            automation.Macros.Select(CreateMacro).ToArray(),
            CreateProgram(automation.Program),
            CreateRunner(automation.Runner.CaptureState()));
    }

    private static MacroRecordingSaveData CreateRecording(MacroRecordingSession recording)
    {
        return new MacroRecordingSaveData(
            recording.Id,
            recording.NextActionNumber,
            recording.Actions.Select(CreateMacroAction).ToArray());
    }

    private static PartyMacroSaveData CreateMacro(PartyMacro macro)
    {
        return new PartyMacroSaveData(
            macro.Id,
            macro.Name,
            macro.Actions.Select(CreateMacroAction).ToArray());
    }

    private static MacroActionSaveData CreateMacroAction(MacroAction action)
    {
        return action switch
        {
            MoveToMacroAction move => new MacroActionSaveData(
                action.Id,
                action.Kind.ToString(),
                CreatePosition(move.Destination),
                ItemName: null,
                ItemLevel: null,
                ItemWeight: null,
                Repeat: null,
                UseTerrainTiming: move.UseTerrainTiming, Cautious: move.Cautious),
            GatherMacroAction gather => new MacroActionSaveData(
                action.Id,
                action.Kind.ToString(),
                Destination: null,
                gather.ItemName,
                gather.ItemLevel,
                gather.ItemWeight,
                CreateRepeat(gather.Repeat), Cautious: gather.Cautious, ItemId: gather.ItemId, HeroId: gather.HeroId),
            SellMacroAction sell => new MacroActionSaveData(
                action.Id, action.Kind.ToString(), Destination: null, sell.ItemName, sell.ItemLevel,
                ItemWeight: null, Repeat: null, ItemId: sell.ItemId),
            EmptyBackpackMacroAction empty => new MacroActionSaveData(
                action.Id, action.Kind.ToString(), Destination: null, ItemName: null, ItemLevel: null, ItemWeight: null, Repeat: null,
                Conditions: empty.Conditions.Select(condition => new BackpackConditionSaveData(condition.Kind.ToString(), condition.Value)).ToArray()),
            UseItemMacroAction use => new MacroActionSaveData(
                action.Id, action.Kind.ToString(), Destination: null, use.ItemName, use.ItemLevel,
                ItemWeight: null, Repeat: null, ItemId: use.ItemId, HeroId: use.HeroId),
            _ => throw new ArgumentOutOfRangeException(nameof(action), "Unknown Macro action type.")
        };
    }

    private static PartyProgramSaveData CreateProgram(PartyProgram program)
    {
        return new PartyProgramSaveData(
            program.Repeat.Mode.ToString(),
            program.Repeat.RepeatCount,
            program.Repeat.Seconds,
            program.NextStepNumber,
            program.Steps.Select(CreateProgramStep).ToArray());
    }

    private static ProgramStepSaveData CreateProgramStep(ProgramStep step)
    {
        return new ProgramStepSaveData(step.Id, step.MacroId, CreateRepeat(step.Repeat));
    }

    private static RepeatPolicySaveData CreateRepeat(RepeatPolicy repeat)
    {
        return new RepeatPolicySaveData(repeat.Mode.ToString(), repeat.RepeatCount, repeat.Seconds);
    }

    private static ProgramRunnerSaveData CreateRunner(ProgramRunnerRuntimeState state)
    {
        return new ProgramRunnerSaveData(
            state.State.ToString(),
            state.ErrorMessage,
            state.CurrentMacroActions.Select(CreateMacroAction).ToArray(),
            state.CurrentAction is null ? null : CreateMacroAction(state.CurrentAction),
            state.ProgramStepIndex,
            state.MacroActionIndex,
            state.StepIteration,
            state.ProgramIteration,
            state.ActionIteration,
            state.ProgramElapsedSeconds,
            state.StepElapsedSeconds,
            state.ActionElapsedSeconds,
            state.CurrentExecutionId);
    }

    private static CombatSaveData CreateCombat(string partyId, CombatInstance combat, GameParty party)
    {
        return new CombatSaveData(
            partyId,
            combat.State.ToString(),
            combat.Heroes.Select(combatant => CreateHeroCombatant(combatant, party)).ToArray(),
            combat.Monsters.Select(CreateMonsterCombatant).ToArray(),
            combat.EncounterId);
    }

    private static HeroCombatantSaveData CreateHeroCombatant(Combatant combatant, GameParty party)
    {
        var memberIndex = FindMemberIndex(party, combatant.Creature);
        var cast = combatant.ActiveCast;
        return new HeroCombatantSaveData(
            memberIndex,
            CreateCooldowns(combatant).ToArray(),
            cast is null ? null : new CombatPowerCastSaveData(cast.Power, cast.Target.Creature.Id, cast.RemainingSeconds, cast.PowerId, cast.ItemId),
            CreateEffects(combatant),
            party.Members.All(member => !ReferenceEquals(member, combatant.Creature)),
            combatant.PowerDelayRemaining);
    }

    private static MonsterCombatantSaveData CreateMonsterCombatant(Combatant combatant)
    {
        var cast = combatant.ActiveCast;
        return new MonsterCombatantSaveData(CreateCreature(combatant.Creature), CreateCooldowns(combatant).ToArray(),
            cast is null ? null : new CombatPowerCastSaveData(cast.Power, cast.Target.Creature.Id, cast.RemainingSeconds, cast.PowerId, cast.ItemId),
            combatant.MonsterTemplateName, combatant.MonsterTemplateId, CreateEffects(combatant), combatant.PowerDelayRemaining);
    }

    private static ActiveEffectSaveData[] CreateEffects(Combatant combatant)
    {
        return combatant.ActiveEffects.Where(effect => !effect.IsInnate).Select(effect => new ActiveEffectSaveData(
            effect.Definition.Id, effect.Scaling, effect.RemainingSeconds, effect.ElapsedSeconds, effect.Source.Creature.Id, effect.BonusType)).ToArray();
    }

    private static IEnumerable<WeaponCooldownSaveData> CreateCooldowns(Combatant combatant)
    {
        yield return CreateCooldown("MainHand", combatant.MainHandCooldown);
        if (combatant.OffhandCooldown is not null)
        {
            yield return CreateCooldown("Offhand", combatant.OffhandCooldown);
        }

        for (var index = 0; index < combatant.ExtraCooldowns.Count; index++)
        {
            yield return CreateCooldown($"{WeaponCooldownSaveData.ExtraMainHandSlotPrefix}{index}", combatant.ExtraCooldowns[index]);
        }
    }

    private static WeaponCooldownSaveData CreateCooldown(string slot, WeaponCooldown cooldown)
    {
        return new WeaponCooldownSaveData(slot, cooldown.Weapon, cooldown.CurrentCooldown, cooldown.TotalCooldown);
    }

    private static int FindMemberIndex(GameParty party, Creature creature)
    {
        for (var index = 0; index < party.Members.Count; index++)
        {
            if (ReferenceEquals(party.Members[index], creature) || ReferenceEquals(party.Members[index].Companion?.Creature, creature))
            {
                return index;
            }
        }

        throw new InvalidOperationException($"Combat hero is not a member of party {party.Id}.");
    }

    private static TilePositionSaveData CreatePosition(TilePosition position)
    {
        return new TilePositionSaveData(position.X, position.Y);
    }
}
