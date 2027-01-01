using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Loot;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Data;

public static class SaveRestorer
{
    private static readonly HashSet<string> RemovedSkills = new(StringComparer.OrdinalIgnoreCase)
    {
        "Armorcrafting", "Bowcrafting", "Jewelcrafting", SaveRemovedPowers.LegacyMeditationSkill
    };

    public static GameApplication Restore(
        SaveData save,
        WorldState world,
        GameConfig config,
        Func<CreatureTemplate, int, Creature> monsterFactory,
        IRandomSource? randomSource = null,
        IReadOnlyList<WeaponTemplate>? currentWeapons = null,
        IRandomSource? progressionRandomSource = null,
        PowerCatalog? powers = null,
        IReadOnlyList<MaterialItem>? currentMaterials = null,
        IReadOnlyList<IEquipmentTemplate>? currentEquipment = null,
        IReadOnlyList<CraftingRecipe>? recipes = null,
        CombatValueCatalog? combatValues = null,
        EffectCatalog? effects = null,
        ItemCatalog? currentItems = null,
        IMonsterDrops? monsterDrops = null,
        IReadOnlyList<Race>? races = null,
        Func<string, MonsterTemplate?>? monsterOf = null,
        IReadOnlyList<HouseType>? houseTypes = null)
    {
        powers ??= PowerCatalog.Default;
        currentItems ??= ItemCatalog.Empty;
        effects ??= EffectCatalog.Empty;
        save = SaveRemovedPowers.Forget(save, powers);
        SaveValidation.Validate(save, powers);
        progressionRandomSource ??= new SystemRandomSource();

        save = save with
        {
            Parties = save.Parties.Select(party => party with
            {
                Members = party.Members.Select(member => member with
                {
                    Companion = member.Companion is { } animal ? animal with { Creature = RefreshFromTemplate(animal.Creature, null, monsterOf) } : null,
                    Mount = member.Mount is { } mount ? RefreshFromTemplate(mount, null, monsterOf) : null
                }).ToArray()
            }).ToArray(),
            House = save.House is { } savedHouse ? savedHouse with
            {
                KeptAnimals = savedHouse.KeptAnimals?.Select(animal => animal with { Creature = RefreshFromTemplate(animal.Creature, null, monsterOf) }).ToArray(),
                KeptMounts = savedHouse.KeptMounts?.Select(mount => RefreshFromTemplate(mount, null, monsterOf)).ToArray()
            } : null,
            ActiveCombats = save.ActiveCombats.Select(combat => combat with
            {
                Monsters = combat.Monsters.Select(monster => monster with
                {
                    Creature = RefreshFromTemplate(monster.Creature, monster.TemplateId, monsterOf)
                }).ToArray()
            }).ToArray()
        };
        var equipmentById = (currentEquipment ?? []).Where(item => !string.IsNullOrWhiteSpace(item.Id))
            .ToDictionary(item => item.Id, StringComparer.OrdinalIgnoreCase);
        var craftingRecipes = CraftingRecipe.WithProcessing(recipes ?? [], config);
        var materials = new MaterialRegistry(currentMaterials ?? [], craftingRecipes);
        var equipmentResolver = new EquipmentResolver(currentWeapons ?? [], equipmentById.Values, materials);
        var materialsById = (currentMaterials ?? []).Where(item => !string.IsNullOrWhiteSpace(item.Id))
            .ToDictionary(item => item.Id, StringComparer.OrdinalIgnoreCase);
        var itemResolver = new ItemResolver(materials, currentItems, craftingRecipes, equipmentById.Values.Concat(currentWeapons ?? []));
        var racesById = (races ?? []).ToDictionary(race => race.Id, StringComparer.OrdinalIgnoreCase);
        Func<string, Race?> findRace = id => racesById.GetValueOrDefault(id);
        Func<string, LifeConfig?> findLife = id => monsterOf?.Invoke(id)?.Life;
        var parties = save.Parties.Select(party => RestoreParty(party, config, equipmentResolver, materialsById, itemResolver, powers, combatValues, save.PlayTimeSeconds, findRace, findLife)).ToArray();
        RestoreLastingEffects(save.Parties, parties, effects);
        KeepEachPowerWithItsFirstHero(parties, powers);
        var application = new GameApplication(
            world,
            parties,
            config,
            monsterFactory,
            randomSource,
            save.PlayTimeSeconds,
            progressionRandomSource,
            powers: powers,
            recipes: recipes,
            combatValues: combatValues,
            effects: effects,
            items: currentItems,
            monsterDrops: monsterDrops,
            equipment: new EquipmentCatalog(currentWeapons ?? [], equipmentById.Values, materials),
            monsterOf: monsterOf,
            houseTypes: houseTypes);
        foreach (var typeId in save.HousePermits ?? [])
        {
            world.GrantHousePermit(typeId);
        }

        if (save.House is { } houseSave)
        {
            world.RestoreHouse(RestoreHouse(houseSave, itemResolver, equipmentResolver, config, findRace, findLife, powers, effects, save.PlayTimeSeconds));
        }

        application.Ground.Restore((save.GroundLoot ?? []).Select(loot => new GroundLoot(
            RestorePosition(loot.Position), itemResolver.Resolve(loot.Item), loot.ExpiresAtSeconds)));
        application.ActivityHistory.Restore(save.ActivityHistory ?? []);
        if (save.CombatStatistics is { } statistics)
        {
            application.CombatStatistics.Restore(statistics.EncountersFaced, statistics.MonstersKilled);
        }
        application.Bestiary.Restore(save.Bestiary ?? []);
        application.SetAdvancedHistoryEnabled(save.AdvancedHistoryEnabled);

        if (save.SelectedPartyId is not null)
        {
            application.SelectParty(save.SelectedPartyId);
        }

        foreach (var combat in save.ActiveCombats)
        {
            var party = application.Parties.Get(combat.PartyId);
            application.RestoreActiveCombat(combat.PartyId,
                RestoreCombat(combat, party, config, randomSource, progressionRandomSource, equipmentResolver, powers, effects, currentItems, findRace, findLife));
        }

        application.UI.CurrentScreen = ParseEnum<Screen>(save.CurrentScreen);

        return application;
    }

    /// <summary>
    /// A saved creature made from a monster template (a monster of a combat in progress or a tamed animal) reads what its kind
    /// gives (rank, race, own traits and bonuses) from the current template, so a change to the template reaches it. A template
    /// that left the content keeps what the save says.
    /// </summary>
    private static CreatureSaveData RefreshFromTemplate(CreatureSaveData creature, string? templateId, Func<string, MonsterTemplate?>? monsterOf)
    {
        var id = creature.TemplateId ?? templateId;
        return id is not null && monsterOf?.Invoke(id) is { } template
            ? creature with
            {
                TemplateId = id,
                Rank = template.Rank,
                RaceId = template.Race?.Id,
                Traits = template.OwnTraits.IsEmpty ? null : template.OwnTraits,
                InnateBonuses = template.InnatePropertyBonuses.Count == 0 ? null : template.InnatePropertyBonuses,
                OwnAttributeBonuses = template.OwnAttributeBonuses.Count == 0 ? null : template.OwnAttributeBonuses,
                OwnSkillBonuses = template.SkillBonuses.Count == 0 ? null : template.SkillBonuses
            }
            : creature;
    }

    /// <summary>Puts back the effects heroes and their animals carry beyond combat. An effect removed from the catalog is forgotten.</summary>
    private static void RestoreLastingEffects(IEnumerable<PartySaveData> saved, IEnumerable<GameParty> parties, EffectCatalog effects)
    {
        foreach (var (save, party) in saved.Zip(parties))
        foreach (var (member, hero) in save.Members.Zip(party.Members))
        {
            RestoreLastingEffects(hero, member, effects);
            if (member.Companion is { } animal && hero.Companion is { } companion)
            {
                RestoreLastingEffects(companion.Creature, animal.Creature, effects);
            }

            if (member.Mount is { } savedMount && hero.Mount is { } mount)
            {
                RestoreLastingEffects(mount, savedMount, effects);
            }
        }
    }

    private static void RestoreLastingEffects(Creature creature, CreatureSaveData save, EffectCatalog effects) =>
        creature.LastingEffects.Restore(
            (save.LastingEffects ?? []).Select(effect => (effect.EffectId, effect.RemainingSeconds, effect.ElapsedSeconds, effect.Elixir, effect.Bonus)), effects.Find);

    private static GameParty RestoreParty(
        PartySaveData save,
        GameConfig config,
        EquipmentResolver resolver,
        IReadOnlyDictionary<string, MaterialItem> materialsById,
        ItemResolver items,
        PowerCatalog powers,
        CombatValueCatalog? combatValues,
        double playTimeSeconds,
        Func<string, Race?> findRace,
        Func<string, LifeConfig?> findLife)
    {
        var party = new GameParty(save.PartyId, RestorePosition(save.Position), save.Coins, save.Name)
        {
            IsInCombat = save.IsInCombat,
            CautiousMode = save.CautiousMode,
            MountedMode = save.MountedMode,
            Plan = save.Plan
        };

        foreach (var member in save.Members)
        {
            var hero = RestoreCreature(member, resolver, config, findRace, findLife, bonusesCopiedIntoPoints: false);
            RestoreHeroKnowledge(hero, member.Knowledge, config.StartingKnowledge, powers, combatValues);
            hero.LearnPlaces(member.KnownPlaceIds ?? []);
            foreach (var (gossipId, progress) in member.GossipProgress ?? new Dictionary<string, int>())
            {
                hero.RaiseGossipProgress(gossipId, progress);
            }
            RestoreInventory(hero.Inventory, member.InventoryItems ?? [], items, playTimeSeconds);
            if (member.Companion is { } companion)
            {
                hero.SetCompanion(RestoreAnimal(companion, resolver, config, findRace, findLife, powers));
            }

            if (member.Mount is { } mount)
            {
                hero.SetMount(RestoreTamedCreature(mount, resolver, config, findRace, findLife, powers));
                RestoreInventory(hero.Mount!.Inventory, mount.InventoryItems ?? [], items, playTimeSeconds);
            }

            hero.PrioritizesMountInventory = member.PrioritizesMountInventory;

            party.AddMember(hero);
        }

        var current = save.ActionQueue.Current;
        party.ActionQueue.Restore(
            current is not null ? RestoreActionState(current, config, materialsById) : null,
            save.ActionQueue.Pending.Select(request => RestoreRequest(request, config, materialsById)));

        party.Automation.Restore(
            save.Automation.Macros.Select(macro => RestoreMacro(macro, materialsById)),
            save.Automation.Recording is null ? null : RestoreRecording(save.Automation.Recording, materialsById),
            RestoreRepeat(save.Automation.Program.RepeatMode, save.Automation.Program.RepeatCount, save.Automation.Program.RepeatSeconds),
            save.Automation.Program.Steps.Select(RestoreProgramStep),
            save.Automation.Program.NextStepNumber,
            RestoreRunner(save.Automation.Runner, materialsById));

        party.EncounterState.Restore(save.TravelSecondsSinceEncounterReset, save.GatheringSecondsSinceEncounterReset);

        return party;
    }

    private static PlayerHouse RestoreHouse(HouseSaveData save, ItemResolver items, EquipmentResolver resolver, GameConfig config, Func<string, Race?> findRace,
        Func<string, LifeConfig?> findLife, PowerCatalog powers, EffectCatalog effects, double playTimeSeconds)
    {
        var site = save.Site is { } saved
            ? new HouseSite(saved.TypeId, saved.Parts.Select(part =>
                new HousePartSite(part.Part, part.Progress, (part.Deposits ?? []).Select(items.Resolve))), saved.Workstation)
            : null;
        var house = new PlayerHouse(RestorePosition(save.Position), site, save.BuiltTypeId);
        RestoreInventory(house.Storage, save.Storage ?? [], items, playTimeSeconds);
        RestoreInventory(house.Furniture, save.Furniture ?? [], items, playTimeSeconds);
        house.RestoreWorkstations(save.Workstations ?? []);
        house.RestoreStableClocks((save.StableClocks ?? []).Select(clock => KeyValuePair.Create(clock.CreatureId, clock.SinceSeconds)));
        house.RestoreGarden((save.Garden ?? []).Select(plot => new GardenPlot(plot.HerbId, plot.SeedLevel, plot.PlantedAtSeconds, plot.Harvested)));
        var animals = (save.KeptAnimals ?? []).Select(animal =>
        {
            var restored = RestoreAnimal(animal, resolver, config, findRace, findLife, powers);
            RestoreLastingEffects(restored.Creature, animal.Creature, effects);
            return restored;
        }).ToArray();
        var mounts = (save.KeptMounts ?? []).Select(mount =>
        {
            var restored = RestoreTamedCreature(mount, resolver, config, findRace, findLife, powers);
            RestoreLastingEffects(restored, mount, effects);
            RestoreInventory(restored.Inventory, mount.InventoryItems ?? [], items, playTimeSeconds);
            return restored;
        }).ToArray();
        house.Restore(animals, mounts);
        return house;
    }

    private static TamedAnimal RestoreAnimal(TamedAnimalSaveData save, EquipmentResolver resolver, GameConfig config, Func<string, Race?> findRace,
        Func<string, LifeConfig?> findLife, PowerCatalog powers)
    {
        var creature = RestoreTamedCreature(save.Creature, resolver, config, findRace, findLife, powers);
        return AnimalFocus.TryParse(save.TrainingFocus, out var focus)
            ? new TamedAnimal(creature, save.Terrain, focus, Math.Max(0, save.TrainingProgress))
            : new TamedAnimal(creature, save.Terrain);
    }

    /// <summary>A creature a hero tamed, an animal or a mount, with what it knows.</summary>
    private static Creature RestoreTamedCreature(CreatureSaveData save, EquipmentResolver resolver, GameConfig config, Func<string, Race?> findRace,
        Func<string, LifeConfig?> findLife, PowerCatalog powers)
    {
        var creature = RestoreCreature(save, resolver, config, findRace, findLife, !save.PointsExcludeBonuses);
        RestoreKnowledge(creature, save.Knowledge ?? CombatKnowledgeData.Empty, powers);
        if (save.Sex is { } sex)
        {
            creature.AssignSex(sex);
        }

        return creature;
    }

    private static void RestoreInventory(Inventory inventory, IEnumerable<ItemSaveData> items, ItemResolver resolver, double playTimeSeconds)
    {
        foreach (var item in items)
        {
            var batches = item.Batches is { Count: > 0 }
                ? item.Batches.Select(batch => new ItemBatch(batch.Quantity, batch.AcquiredAtSeconds)).ToArray()
                : [new ItemBatch(item.Quantity, playTimeSeconds)];
            inventory.AddItem(resolver.Resolve(item), batches);
        }
    }

    private static Creature RestoreCreature(
        CreatureSaveData save,
        EquipmentResolver resolver,
        GameConfig config,
        Func<string, Race?> findRace,
        Func<string, LifeConfig?> findLife,
        bool bonusesCopiedIntoPoints)
    {
        var equipment = new Equipment
        {
            MainHand = resolver.Weapon(save.Equipment.MainHand),
            Offhand = resolver.Weapon(save.Equipment.Offhand),
            Chest = resolver.Armor(save.Equipment.Chest)
        };
        foreach (var weapon in save.Equipment.ExtraMainHands ?? [])
        {
            equipment.AddExtraMainHand(resolver.Weapon(weapon)!);
        }

        foreach (var item in save.Equipment.AdditionalItems ?? [])
        {
            equipment.Equip(item.Slot, resolver.Slotted(item));
        }

        var race = save.RaceId is null ? null : findRace(save.RaceId);
        var attributes = RestoreStats<AttributeType>(save.Attributes, config.Progression.AttributeValueDivisor);
        var skills = RestoreSkills(save.Skills, config.Progression);
        var ownStatBonuses = OwnStatBonuses.Of(save.OwnAttributeBonuses, save.OwnSkillBonuses);
        if (bonusesCopiedIntoPoints)
        {
            TakeOutCopiedBonuses(attributes, skills, race, ownStatBonuses);
        }

        var creature = Creature.Restore(
            save.Name,
            attributes,
            skills,
            RestoreProperties(save.Properties),
            equipment,
            save.Life,
            save.TemplateId is null ? config.Life : (findLife(save.TemplateId) ?? config.Life),
            save.Id,
            save.ArchetypeId,
            save.SpiritPoints,
            save.PassiveSpiritRecoverySeconds,
            save.PassiveLifeRecoverySeconds,
            config.SpiritPoints,
            new ItemLevelBonusRules(config.ItemLevelBonuses, config.AttackSpeed),
            save.InnateBonuses,
            save.Traits,
            race,
            save.TemplateId,
            save.Rank,
            config.CreatureLevel,
            ownStatBonuses);
        creature.SetCombatStrategy(save.CombatStrategy ?? []);
        creature.PowerCooldowns.Restore(save.PowerCooldowns);
        return creature;
    }

    /// <summary>
    /// Saves made before heroes learned knowledge get the starting knowledge. Values that no longer exist, such as
    /// the status effects that were removed, are forgotten. Rules that use something the hero does not know are
    /// dropped, because a hero can only follow a strategy built from what it has learned.
    /// </summary>
    private static void RestoreHeroKnowledge(
        Creature hero, CombatKnowledgeData? savedKnowledge, CombatKnowledgeData startingKnowledge, PowerCatalog powers,
        CombatValueCatalog? combatValues)
    {
        var knowledge = savedKnowledge ?? startingKnowledge;
        RestoreKnowledge(hero, combatValues is null
            ? knowledge
            : knowledge with { Values = knowledge.Values?.Where(combatValues.Contains).ToArray() }, powers);
        hero.SetCombatStrategy(hero.CombatStrategy.Where(rule => hero.Knowledge.Allows(rule, powers)));
    }

    /// <summary>
    /// A trained power that is not repeatable belongs to one hero. Older saves can have it on several heroes: the first one in
    /// the save keeps it, the others forget it together with the strategy rules that used it.
    /// </summary>
    private static void KeepEachPowerWithItsFirstHero(IEnumerable<GameParty> parties, PowerCatalog powers)
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var hero in parties.SelectMany(party => party.Members))
        {
            foreach (var powerId in hero.Knowledge.PowerIds.ToArray())
            {
                if (powers.IsKnownByOneHero(powerId) && !taken.Add(powerId))
                {
                    hero.UnlearnPower(powerId, powers);
                }
            }
        }
    }

    /// <summary>Properties count one point as one unit.</summary>
    private const float PropertyValueDivisor = 1;

    /// <summary>
    /// Saves written before every creature read its race and kind kept them inside the points of monsters and animals (heroes
    /// never had them there). The creature now reads them itself, so they are taken out once, or they would count twice.
    /// </summary>
    private static void TakeOutCopiedBonuses(StatBlock<AttributeType> attributes, StatBlock<SkillType> skills, Race? race, OwnStatBonuses own)
    {
        foreach (var (attribute, stat) in attributes.All)
        {
            stat.AddPoints(-(race?.AttributeBonuses.GetValueOrDefault(attribute) ?? 0) - own.Attributes.GetValueOrDefault(attribute));
        }

        foreach (var (skill, stat) in skills.All)
        {
            stat.AddPoints(-own.Skills.GetValueOrDefault(skill));
        }
    }

    private static StatBlock<TStat> RestoreStats<TStat>(IReadOnlyDictionary<string, StatSaveData> save, float valueDivisor)
        where TStat : struct, Enum
    {
        return StatBlock<TStat>.FromInstances(ParseStats<TStat>(save, valueDivisor));
    }

    /// <summary>Properties added to the game after the save was written start with no points.</summary>
    private static StatBlock<PropertyType> RestoreProperties(IReadOnlyDictionary<string, StatSaveData> save)
    {
        var properties = ParseStats<PropertyType>(save, PropertyValueDivisor);
        foreach (var property in Enum.GetValues<PropertyType>().Where(property => !properties.ContainsKey(property)))
        {
            properties[property] = new StatInstance(0, PropertyValueDivisor);
        }

        return StatBlock<PropertyType>.FromInstances(properties);
    }

    /// <summary>
    /// Skills added to the game after the save was written start with the initial skill points; skills removed from
    /// the game are dropped.
    /// </summary>
    private static StatBlock<SkillType> RestoreSkills(IReadOnlyDictionary<string, StatSaveData> save, ProgressionConfig progression)
    {
        var skills = ParseStats<SkillType>(save.Where(pair => !RemovedSkills.Contains(pair.Key)).ToDictionary(), progression.SkillValueDivisor);
        foreach (var skill in Enum.GetValues<SkillType>().Where(skill => !skills.ContainsKey(skill)))
        {
            skills[skill] = new StatInstance(progression.InitialSkillPoints, progression.SkillValueDivisor);
        }

        return StatBlock<SkillType>.FromInstances(skills);
    }

    private static Dictionary<TStat, StatInstance> ParseStats<TStat>(IReadOnlyDictionary<string, StatSaveData> save, float valueDivisor)
        where TStat : struct, Enum => save.ToDictionary(
            pair => ParseEnum<TStat>(typeof(TStat) == typeof(PropertyType) ? PropertyTypeJsonConverter.CurrentName(pair.Key) : pair.Key),
            pair => new StatInstance(pair.Value.Points, valueDivisor));

    private static PartyActionState RestoreActionState(PartyActionStateSaveData save, GameConfig config, IReadOnlyDictionary<string, MaterialItem> materials)
    {
        var request = RestoreRequest(save.Request, config, materials);
        var currentTime = save.CurrentTime;
        if (request.TimeToExecute != save.Request.TimeToExecute)
        {
            currentTime = request.ActionType == PartyActionType.Rest
                ? (float)(save.PassedTime % request.TimeToExecute)
                : save.CurrentTime / save.Request.TimeToExecute * request.TimeToExecute;
        }
        var encounterSeconds = request.ActionType == PartyActionType.Explore
            ? save.ExplorationSecondsSinceReset ?? (double)save.ExecutedCount * save.Request.TimeToExecute
            : save.ExplorationSecondsSinceReset ?? 0;
        return PartyActionState.Restore(
            request,
            currentTime,
            save.PassedTime,
            save.ExecutedCount,
            save.Started,
            save.CautiousSpeed,
            save.ConsecutiveFailures,
            encounterSeconds,
            save.Exploration is { } progress
                ? ExplorationProgress.Restore(progress.LevelIndex, progress.Victories, progress.VictoriesBeforeBoss)
                : null,
            save.Shelter is { } shelter ? new RestShelterCover(shelter.ItemId, shelter.Level) : null);
    }

    private static PartyActionRequest RestoreRequest(PartyActionRequestSaveData save, GameConfig config, IReadOnlyDictionary<string, MaterialItem> materials)
    {
        var action = ParseEnum<PartyActionType>(save.ActionType);
        var duration = action switch
        {
            PartyActionType.Rest => config.Recovery.RestSpirit.IntervalSeconds,
            PartyActionType.Explore => config.EncounterInterval,
            PartyActionType.Tame => config.Animals.TamingActionTime,
            PartyActionType.TrainAnimal => config.Animals.TrainingActionTime,
            PartyActionType.Gossip => config.Gossip.TestSeconds,
            PartyActionType.Build => config.Houses.TestSeconds,
            _ => save.IsDirectGathering ? config.Collection.GetGatheringActionTime(action) : save.TimeToExecute
        };
        return new PartyActionRequest(
            action,
            ParseEnum<PartyActionEndType>(save.EndType),
            duration,
            save.LimitCount,
            save.EndTime,
            ResolveMaterialName(save.ItemId, save.ItemName, materials),
            save.ItemLevel,
            save.ItemWeight,
            save.Destination is null ? null : RestorePosition(save.Destination),
            save.Path.Select(RestorePosition).ToArray(),
            save.AutomationActionId,
            save.IsDirectGathering,
            save.TravelStepTimes?.ToArray(),
            save.RecordingId,
            save.TravelOrigin is null ? null : RestorePosition(save.TravelOrigin),
            RestoreTravelPurpose(save.TravelPurpose),
            save.OutboundProgress,
            save.Cautious,
            save.ItemId,
            save.Lesson,
            save.Crafting,
            save.HeroId,
            save.Mounted);
    }

    private static MacroRecordingSession RestoreRecording(MacroRecordingSaveData save, IReadOnlyDictionary<string, MaterialItem> materials)
    {
        return new MacroRecordingSession(save.Id, save.Actions.Select(action => RestoreMacroAction(action, materials)), save.NextActionNumber);
    }

    private static PartyMacro RestoreMacro(PartyMacroSaveData save, IReadOnlyDictionary<string, MaterialItem> materials)
    {
        return new PartyMacro(save.Id, save.Name, save.Actions.Select(action => RestoreMacroAction(action, materials)));
    }

    private static MacroAction RestoreMacroAction(MacroActionSaveData save, IReadOnlyDictionary<string, MaterialItem> materials)
    {
        var step = save.Step ?? FormerMacroAction.ToStep(save);
        if (step.Material is { } material && materials.TryGetValue(material.Id, out var current))
        {
            step = step with { Material = material with { Name = current.Name, Kind = current.Kind } };
        }

        return new MacroAction(save.Id, step, save.Repeat is null ? null : RestoreRepeat(save.Repeat));
    }

    private static ProgramStep RestoreProgramStep(ProgramStepSaveData save)
    {
        return new ProgramStep(save.Id, save.MacroId, RestoreRepeat(save.Repeat));
    }

    private static ProgramRunnerRuntimeState RestoreRunner(ProgramRunnerSaveData save, IReadOnlyDictionary<string, MaterialItem> materials)
    {
        return new ProgramRunnerRuntimeState(
            ParseEnum<ProgramRunnerState>(save.State),
            save.ErrorMessage,
            save.CurrentMacroActions.Select(action => RestoreMacroAction(action, materials)).ToArray(),
            save.CurrentAction is null ? null : RestoreMacroAction(save.CurrentAction, materials),
            save.ProgramStepIndex,
            save.MacroActionIndex,
            save.StepIteration,
            save.ProgramIteration,
            save.ActionIteration,
            save.ProgramElapsedSeconds,
            save.StepElapsedSeconds,
            save.ActionElapsedSeconds,
            save.CurrentExecutionId);
    }

    private static string? ResolveMaterialName(string? id, string? oldName, IReadOnlyDictionary<string, MaterialItem> materials) =>
        !string.IsNullOrEmpty(id) && materials.TryGetValue(id, out var material) ? material.Name : oldName;

    /// <summary>The save keeps only what is left of the cast: the power is read from the current catalog, so a changed power applies to a cast in progress.</summary>
    private static CombatPowerCast RestoreCast(CombatPowerCastSaveData cast, IEnumerable<Combatant> combatants, PowerCatalog powers)
    {
        var target = combatants.Single(combatant => combatant.Creature.Id == cast.TargetCreatureId);
        var definition = powers.Get(cast.Power, cast.PowerId);
        var total = Math.Max(definition.CastingTime, cast.RemainingSeconds);
        return new CombatPowerCast(cast.Power, target, total, cast.RemainingSeconds, cast.PowerId, cast.ItemId);
    }

    private static CombatInstance RestoreCombat(
        CombatSaveData save,
        GameParty party,
        GameConfig config,
        IRandomSource? randomSource,
        IRandomSource progressionRandomSource,
        EquipmentResolver resolver,
        PowerCatalog powers,
        EffectCatalog effects,
        ItemCatalog items,
        Func<string, Race?> findRace,
        Func<string, LifeConfig?> findLife)
    {
        var heroes = save.Heroes.Select(hero => RestoreHeroCombatant(hero, party, resolver, powers, effects)).ToArray();
        var monsters = save.Monsters.Select(monster => RestoreMonsterCombatant(monster, resolver, config, findRace, findLife, powers, effects)).ToArray();
        for (var index = 0; index < heroes.Length; index++)
        {
            if (save.Heroes[index].ActiveCast is { } cast)
            {
                heroes[index].ActiveCast = RestoreCast(cast, heroes.Concat(monsters), powers);
            }
        }

        for (var index = 0; index < monsters.Length; index++)
        {
            if (save.Monsters[index].ActiveCast is { } cast)
            {
                monsters[index].ActiveCast = RestoreCast(cast, heroes.Concat(monsters), powers);
            }
        }

        RestoreEffects(heroes, save.Heroes.Select(hero => hero.ActiveEffects), heroes.Concat(monsters).ToArray(), effects);
        RestoreEffects(monsters, save.Monsters.Select(monster => monster.ActiveEffects), heroes.Concat(monsters).ToArray(), effects);
        var combat = CombatInstance.Restore(heroes, monsters, config.Combat, randomSource, progressionRandomSource, powers, config.Carrying,
            effects, config.SkillTests, items);
        combat.EncounterId = save.EncounterId;
        return combat;
    }

    /// <summary>
    /// Effects that are no longer in the catalog are dropped, unless a creature of the combat applies them through a damage
    /// reaction, which carries its own definition. A source that is gone is the bearer itself.
    /// </summary>
    private static void RestoreEffects(
        IReadOnlyList<Combatant> bearers, IEnumerable<IReadOnlyList<ActiveEffectSaveData>?> saved, IReadOnlyList<Combatant> everybody,
        EffectCatalog catalog)
    {
        var reactionEffects = everybody.SelectMany(combatant => combatant.DamageReactions.OfType<ApplyEffectReaction>())
            .Select(reaction => reaction.Effect).DistinctBy(effect => effect.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(effect => effect.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var (bearer, savedEffects) in bearers.Zip(saved))
        {
            bearer.RestoreEffects((savedEffects ?? [])
                .Select(effect => (Save: effect, Definition: catalog.Find(effect.EffectId) ?? reactionEffects.GetValueOrDefault(effect.EffectId)))
                .Where(effect => effect.Definition is not null)
                .Select(effect => new ActiveEffect(effect.Definition!, effect.Save.Scaling, effect.Save.RemainingSeconds,
                    everybody.FirstOrDefault(source => source.Creature.Id == effect.Save.SourceCreatureId) ?? bearer,
                    effect.Save.ElapsedSeconds, effect.Save.BonusType)));
        }
    }

    /// <summary>Puts back what a saved creature knew, with the passive powers it kept active: what was turned off stays off.</summary>
    private static void RestoreKnowledge(Creature creature, CombatKnowledgeData knowledge, PowerCatalog powers)
    {
        creature.Knowledge.LearnAll(knowledge);
        foreach (var powerId in knowledge.ActivePassiveIds ?? [])
        {
            creature.ActivatePassive(powerId, powers);
        }
    }

    private static Combatant RestoreHeroCombatant(
        HeroCombatantSaveData save,
        GameParty party,
        EquipmentResolver resolver,
        PowerCatalog powers,
        EffectCatalog effects)
    {
        var cooldowns = RestoreCooldowns(save.Cooldowns, resolver);
        var owner = party.Members[save.MemberIndex];
        var hero = save.IsCompanion ? owner.Companion!.Creature : owner;
        return Combatant.Restore(hero, cooldowns.MainHand, cooldowns.Offhand, cooldowns.Extras, PassivePowers.EffectsOf(hero, powers, effects),
            save.IsCompanion, save.PowerDelayRemaining);
    }

    private static Combatant RestoreMonsterCombatant(
        MonsterCombatantSaveData save,
        EquipmentResolver resolver,
        GameConfig config,
        Func<string, Race?> findRace,
        Func<string, LifeConfig?> findLife,
        PowerCatalog powers,
        EffectCatalog effects)
    {
        var cooldowns = RestoreCooldowns(save.Cooldowns, resolver);
        var creature = RestoreCreature(save.Creature with { TemplateId = save.Creature.TemplateId ?? save.TemplateId }, resolver, config, findRace, findLife,
            !save.Creature.PointsExcludeBonuses);
        RestoreKnowledge(creature, save.Creature.Knowledge ?? CombatKnowledgeData.Empty, powers);
        var monster = Combatant.Restore(creature, cooldowns.MainHand, cooldowns.Offhand, cooldowns.Extras, PassivePowers.EffectsOf(creature, powers, effects),
            powerDelayRemaining: save.PowerDelayRemaining);
        monster.MonsterTemplateName = save.TemplateName ?? save.Creature.Name;
        monster.MonsterTemplateId = save.TemplateId ?? monster.MonsterTemplateName;
        return monster;
    }

    private static (WeaponCooldown MainHand, WeaponCooldown? Offhand, IReadOnlyList<WeaponCooldown> Extras) RestoreCooldowns(
        IReadOnlyList<WeaponCooldownSaveData> save,
        EquipmentResolver resolver)
    {
        WeaponCooldown? mainHand = null;
        WeaponCooldown? offhand = null;
        var extras = new List<WeaponCooldown>();
        foreach (var cooldown in save)
        {
            var weapon = resolver.Weapon(cooldown.Weapon)!;
            var savedAttackSpeed = cooldown.Weapon.Stats.AttackSpeed;
            var scale = savedAttackSpeed > 0 ? weapon.Stats.AttackSpeed / savedAttackSpeed : 1;
            var restored = WeaponCooldown.Restore(weapon, cooldown.CurrentCooldown * scale, cooldown.TotalCooldown * scale);
            if (cooldown.Slot == "MainHand")
            {
                mainHand = restored;
            }
            else if (cooldown.Slot == "Offhand")
            {
                offhand = restored;
            }
            else if (cooldown.Slot.StartsWith(WeaponCooldownSaveData.ExtraMainHandSlotPrefix, StringComparison.Ordinal))
            {
                extras.Add(restored);
            }
        }

        return (mainHand ?? throw new InvalidOperationException("Saved combatant missing MainHand cooldown."), offhand, extras);
    }

    private static RepeatPolicy RestoreRepeat(RepeatPolicySaveData save)
    {
        return RestoreRepeat(save.Mode, save.RepeatCount, save.Seconds);
    }

    private static RepeatPolicy RestoreRepeat(string mode, int? count, float? seconds)
    {
        return ParseEnum<RepeatMode>(mode) switch
        {
            RepeatMode.Once => RepeatPolicy.Once,
            RepeatMode.Forever => RepeatPolicy.Forever,
            RepeatMode.Count => RepeatPolicy.Count(count!.Value),
            RepeatMode.Duration => RepeatPolicy.Duration(seconds!.Value),
            _ => throw new ArgumentOutOfRangeException(nameof(mode), "Unknown repeat mode.")
        };
    }

    private static TilePosition RestorePosition(TilePositionSaveData save)
    {
        return new TilePosition(save.X, save.Y);
    }

    private static TravelPurpose RestoreTravelPurpose(string? value) => value switch
    {
        null => TravelPurpose.Outbound,
        _ => ParseEnum<TravelPurpose>(value)
    };

    private static TEnum ParseEnum<TEnum>(string value)
        where TEnum : struct, Enum
    {
        return Enum.TryParse<TEnum>(value, ignoreCase: false, out var parsed)
            ? parsed
            : throw new InvalidOperationException($"Unknown {typeof(TEnum).Name} value in save: {value}.");
    }
}
