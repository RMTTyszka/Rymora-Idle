using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Economy;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Training;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.GodotAdapter.Content;

internal static class JsonGameContentLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private const string WeaponsPath = "res://assets/data/content/weapons.json";
    private const string EquipmentPath = "res://assets/data/content/equipment.json";

    public static GameContent LoadDefault()
    {
        var (config, monsterPoints, standardEquipmentOre) = LoadConfig("res://assets/data/game_config.json");
        var powers = new PowerCatalog(ReadJson<List<PowerDefinition>>("res://assets/data/content/powers.json"));
        powers.Get(CombatPower.Heal);
        powers.Get(CombatPower.GoblinPunch);
        var weaponTemplates = LoadWeapons(WeaponsPath);
        var otherEquipment = LoadEquipment(EquipmentPath);
        var materialRecords = ReadJson<List<MaterialDto>>("res://assets/data/content/materials.json");
        var materialItems = ToMaterials(materialRecords);
        var items = LoadItems("res://assets/data/content/items.json");
        var creatureDefinitions = LoadCreatures("res://assets/data/content/creatures.json");
        var (encounterTemplates, legacyEncounterKinds) = LoadEncounters("res://assets/data/content/encounters.json", creatureDefinitions);
        foreach (var encounter in encounterTemplates)
        foreach (var monster in encounter.Monsters)
        foreach (var rule in monster.Strategy ?? [])
            powers.Get(rule.Power, rule.PowerId);
        var regionDefinitions = LoadRegions("res://assets/data/world/regions.json", legacyEncounterKinds);
        var zoneDefinitions = LoadZones("res://assets/data/world/zones.json");
        if (zoneDefinitions.Count != 20 || !zoneDefinitions.Select(zone => zone.Level).Order().SequenceEqual(Enumerable.Range(1, 20)))
            throw new InvalidOperationException("The map requires exactly one hazard level from 1 to 20.");
        var archetypes = LoadMonsterArchetypes("res://assets/data/content/monster_archetypes.json");
        var races = LoadRaces("res://assets/data/content/races.json");
        var terrainTileDefinitions = LoadTerrainTiles("res://assets/data/world/terrain_tiles.json", encounterTemplates);

        ContentValidator.Validate(CreateValidationData(
            weaponTemplates,
            materialItems,
            creatureDefinitions,
            encounterTemplates,
            regionDefinitions,
            zoneDefinitions,
            terrainTileDefinitions));

        var weapons = new RuntimeWeaponCatalog(weaponTemplates);
        var materials = new RuntimeMaterialCatalog(materialItems);
        var oreTables = LoadMiningTables(materials, materialItems);
        var hazardMaterials = LoadHazardMaterials(materialItems, GroupHerbsByTerrain(materialRecords, materialItems), config.Collection);
        var recipes = LoadRecipes();
        var encounters = new RuntimeEncounterCatalog(encounterTemplates, regionDefinitions);
        var regions = new RuntimeRegionCatalog(regionDefinitions, encounters);
        var zones = new RuntimeZoneCatalog(zoneDefinitions);
        var standardMaterial = new StandardEquipmentMaterial(materials.GetMaterial(standardEquipmentOre), config.Smelting, recipes);
        var creatures = new CreatureCatalog(
            config,
            weaponTemplates.Cast<IEquipmentTemplate>().Concat(otherEquipment),
            archetypes,
            races,
            items,
            creatureDefinitions,
            monsterPoints.GetRange,
            standardMaterial.For);
        creatures.ValidateEncounters(encounterTemplates);
        var terrainTiles = new TerrainTileCatalog(terrainTileDefinitions);
        var places = LoadPlaces("res://assets/data/world/places.json", materials, encounters, legacyEncounterKinds, powers);
        ValidateContentIds(weaponTemplates.Cast<IEquipmentTemplate>().Concat(otherEquipment).Select(item => (item.Id, item.Name))
            .Concat(materialItems.Select(item => (item.Id, item.Name)))
            .Concat(items.All.Select(item => (item.Id, item.Name)))
            .Concat(creatureDefinitions.Select(item => (item.Id, item.Name)))
            .Concat(encounterTemplates.Select(item => (item.Id, item.Name)))
            .Concat(archetypes.Select(item => (item.Id, item.Name)))
            .Concat(races.Select(item => (item.Id, item.Name)))
            .Concat(powers.All.Select(item => (item.Id, item.Name)))
            .Concat(regionDefinitions.Select(item => (item.Id, item.Name)))
            .Concat(zoneDefinitions.Select(item => (item.Id, item.Name)))
            .Concat(places.Select(item => (item.Id, item.Name))));

        return new GameContent(config, weapons, materials, encounters, regions, zones, creatures, terrainTiles, places, powers, oreTables, hazardMaterials, otherEquipment, recipes);
    }

    /// <summary>Equipment with a crafting material kind can be crafted from any material of that kind; the rest cannot be crafted.</summary>
    private static IReadOnlyList<CraftingRecipe> LoadRecipes()
    {
        var weapons = ReadJson<List<CraftingDto>>(WeaponsPath).Where(item => item.CraftingMaterialKind is not null)
            .Select(item => CraftingRecipe.Weapon(item.Id, item.Name, RequireEquipmentMaterial(item, EquipmentMaterials), ParseEnum<WeaponSize>(item.Size)));
        var otherEquipment = FileAccess.FileExists(EquipmentPath)
            ? ReadJson<List<CraftingDto>>(EquipmentPath).Where(item => item.CraftingMaterialKind is not null).Select(CreateEquipmentRecipe)
            : [];

        return weapons.Concat(otherEquipment).Select(recipe => recipe.IsValid()
            ? recipe
            : throw new InvalidOperationException($"Equipment {recipe.EquipmentName} has an invalid crafting material.")).ToArray();
    }

    private static CraftingRecipe CreateEquipmentRecipe(CraftingDto item)
    {
        if (ParseEnum<EquipmentSlot>(item.Slot) != EquipmentSlot.Chest)
            return CraftingRecipe.Equipment(item.Id, item.Name, RequireEquipmentMaterial(item, AccessoryMaterials), item.CraftingMaterialQuantity, item.Weight);

        var materialKind = RequireEquipmentMaterial(item, EquipmentMaterials);
        return materialKind == MaterialKind.Timber
            ? throw new InvalidOperationException($"Armor {item.Name} cannot be made of wood.")
            : CraftingRecipe.Armor(item.Id, item.Name, materialKind, ParseEnum<ArmorCategory>(item.Category));
    }

    private static readonly MaterialKind[] EquipmentMaterials = [MaterialKind.Ingot, MaterialKind.Leather, MaterialKind.Timber];

    /// <summary>Gear other than weapons and chest armor, such as rings and necklaces, may also be crafted from gems.</summary>
    private static readonly MaterialKind[] AccessoryMaterials = [.. EquipmentMaterials, MaterialKind.Gem];

    private static MaterialKind RequireEquipmentMaterial(CraftingDto item, MaterialKind[] allowed) => allowed.Contains(item.CraftingMaterialKind!.Value)
        ? item.CraftingMaterialKind.Value
        : throw new InvalidOperationException($"Equipment {item.Name} cannot be crafted from {item.CraftingMaterialKind}.");

    private static void ValidateContentIds(IEnumerable<(string Id, string Name)> records)
    {
        var ids = new HashSet<Guid>();
        foreach (var (id, name) in records)
        {
            if (!Guid.TryParse(id, out var parsed) || parsed == Guid.Empty || !ids.Add(parsed))
                throw new InvalidOperationException($"Content record {name} has an invalid or duplicate GUID: {id}.");
        }
    }

    /// <summary>
    /// A common entry of a mining table stands for its ore's level: every common ore of that level in the catalog shares
    /// the entry's chance. The rare entry yields only its own ore.
    /// </summary>
    private static IReadOnlyDictionary<int, GatheringTable> LoadMiningTables(IMaterialCatalog materials, IReadOnlyList<MaterialItem> materialItems)
    {
        var rows = ReadJson<List<MiningTableDto>>("res://assets/data/world/mining_tables.json");
        if (!rows.Select(row => row.Level).Order().SequenceEqual(Enumerable.Range(1, 20)))
            throw new InvalidOperationException("Mining requires one table for each hazard level from 1 to 20.");

        var rareIds = rows.SelectMany(row => row.Ores).Where(ore => ore.Rare).Select(ore => materials.GetMaterial(ore.Material).Id).ToHashSet();
        var commonOresByLevel = materialItems.Where(material => material.Kind == MaterialKind.Ore && !rareIds.Contains(material.Id))
            .GroupBy(material => material.Level)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<MaterialItem>)group.OrderBy(ore => ore.Name, StringComparer.Ordinal).ToArray());
        var rareByBand = new Dictionary<int, string>();
        var tables = new Dictionary<int, GatheringTable>();
        foreach (var row in rows.OrderBy(row => row.Level))
        {
            var table = new GatheringTable(row.Ores.Select(ore => ore.Rare
                ? new MaterialChance(materials.GetMaterial(ore.Material), ore.Percentage, isRare: true)
                : new MaterialChance(commonOresByLevel[materials.GetMaterial(ore.Material).Level], ore.Percentage)), RollKind.OreSelection);
            var common = table.Chances.Where(ore => !ore.IsRare).ToArray();
            var current = common.SingleOrDefault(ore => ore.Level == row.Level)
                ?? throw new InvalidOperationException($"Mining table {row.Level} needs an ore of its own level.");
            if (common.Any(ore => ore.Level > row.Level) || (row.Level == 20 && current.Percentage > 10))
            {
                throw new InvalidOperationException($"Invalid mining distribution at hazard level {row.Level}.");
            }

            var bandStart = ((row.Level - 1) / 5) * 5 + 1;
            var rare = table.Chances.SingleOrDefault(ore => ore.IsRare);
            if (rare is null)
                throw new InvalidOperationException($"Mining table {row.Level} requires the rare ore for the band starting at level {bandStart}.");
            if (!rareByBand.TryAdd(bandStart, rare.Name) && rareByBand[bandStart] != rare.Name)
                throw new InvalidOperationException($"Mining tables in the band starting at level {bandStart} must share the same rare ore.");

            tables.Add(row.Level, table);
        }

        return tables;
    }

    /// <summary>
    /// Hunting collects the raw leather of the tile's hazard level, so each level from 1 to 20 needs exactly one. Woodcutting,
    /// fishing, herb gathering and prospecting collect the three highest material levels up to the hazard level; woods and
    /// fish start at every level from 1 to 20, and herbs only grow on the terrains they list.
    /// </summary>
    private static IReadOnlyDictionary<PartyActionType, HazardMaterials> LoadHazardMaterials(IReadOnlyList<MaterialItem> materials,
        IReadOnlyDictionary<TerrainType, IReadOnlyList<MaterialItem>> herbsByTerrain, CollectionConfig collection)
    {
        if (!collection.HasValidLevelChances())
            throw new InvalidOperationException("Gathering level chances need one list per level count, each totalling 100.");

        MaterialItem[] OfKind(MaterialKind kind, string action, bool onePerLevel)
        {
            var ofKind = materials.Where(material => material.Kind == kind).ToArray();
            var levels = ofKind.Select(material => material.Level).ToArray();
            var coversEveryLevel = levels.Distinct().Order().SequenceEqual(Enumerable.Range(1, 20));
            if (!coversEveryLevel || (onePerLevel && levels.Length != 20))
                throw new InvalidOperationException($"{action} requires {(onePerLevel ? "exactly" : "at least")} one {kind} for each hazard level from 1 to 20.");
            return ofKind;
        }

        return new Dictionary<PartyActionType, HazardMaterials>
        {
            [PartyActionType.Hunt] = HazardMaterials.OwnLevel(OfKind(MaterialKind.RawLeather, "Hunting", onePerLevel: true)),
            [PartyActionType.CutWood] = HazardMaterials.UpToHazard(OfKind(MaterialKind.Wood, "Woodcutting", onePerLevel: false), collection.LevelChances),
            [PartyActionType.Fish] = HazardMaterials.UpToHazard(OfKind(MaterialKind.Fish, "Fishing", onePerLevel: false), collection.LevelChances),
            [PartyActionType.GatherHerbs] = HazardMaterials.UpToHazardByTerrain(herbsByTerrain, collection.LevelChances),
            [PartyActionType.Prospect] = HazardMaterials.UpToHazard(materials.Where(material => material.Kind == MaterialKind.Gem), collection.LevelChances)
        };
    }

    private static IReadOnlyDictionary<TerrainType, IReadOnlyList<MaterialItem>> GroupHerbsByTerrain(IReadOnlyList<MaterialDto> records,
        IReadOnlyList<MaterialItem> materials) =>
        records.Zip(materials).Where(pair => pair.Second.Kind == MaterialKind.Herb)
            .SelectMany(pair => (pair.First.Terrains ?? []).Select(terrain => (Terrain: ParseEnum<TerrainType>(terrain), Herb: pair.Second)))
            .GroupBy(entry => entry.Terrain)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<MaterialItem>)group.Select(entry => entry.Herb).ToArray());

    private sealed record MiningTableDto(int Level, List<OreChanceDto> Ores);
    private sealed record OreChanceDto(string Material, int Percentage, bool Rare = false);

    private static ContentValidationData CreateValidationData(
        IReadOnlyList<WeaponTemplate> weapons,
        IReadOnlyList<MaterialItem> materials,
        IReadOnlyList<CreatureDefinition> creatures,
        IReadOnlyList<EncounterTemplate> encounters,
        IReadOnlyList<RegionDefinition> regions,
        IReadOnlyList<ZoneDefinition> zones,
        IReadOnlyList<TerrainTileDefinition> terrainTiles)
    {
        return new ContentValidationData(
            Weapons: weapons.Select(weapon => new ContentWeaponData(string.IsNullOrEmpty(weapon.Id) ? weapon.Name : weapon.Id)).ToArray(),
            Materials: materials.Select(material => new ContentMaterialData(string.IsNullOrEmpty(material.Id) ? material.Name : material.Id)).ToArray(),
            Creatures: creatures.Select(creature => new ContentCreatureData(string.IsNullOrEmpty(creature.Id) ? creature.Name : creature.Id,
                creature.EquipmentPools.ContainsKey(EquipmentSlot.MainHand) ? null : creature.MainHandWeapon)).ToArray(),
            Encounters: encounters.Select(encounter => new ContentEncounterData(
                encounter.Id,
                encounter.Monsters.Select(monster => monster.CreatureId ?? monster.CreatureName).ToArray())).ToArray(),
            Regions: regions.Select(region => new ContentRegionData(
                region.Id,
                region.AtlasCoords.X,
                region.AtlasCoords.Y,
                region.IsSafeSpot,
                region.EncounterIdsByTerrain.ToDictionary(
                    pair => pair.Key.ToString(),
                    pair => pair.Value))).ToArray(),
            Zones: zones.Select(zone => new ContentZoneData(zone.Id, zone.AtlasCoords.X, zone.AtlasCoords.Y)).ToArray(),
            TerrainTiles: terrainTiles.Select(tile => new ContentTerrainTileData(
                tile.AtlasCoords.X,
                tile.AtlasCoords.Y,
                tile.Terrain.Type.ToString(),
                tile.MiningMaterial,
                tile.WoodcuttingMaterial)).ToArray());
    }

    private static (GameConfig Config, MonsterStatProgression MonsterPoints, string StandardEquipmentOre) LoadConfig(string path)
    {
        var config = ReadJson<GameConfigDto>(path);
        var gameConfig = new GameConfig(
            config.EncounterProbability,
            config.EncounterInterval,
            new EncounterPolicy(ParseEnum<EncounterModifierMode>(config.EncounterPolicy.TerrainModifierMode)),
            config.EncounterRampPerSecond,
            config.EncounterRampMaxBonus,
            config.CorpseDecayTime,
            new ProgressionConfig(
                config.Progression.InitialAttributePoints,
                config.Progression.InitialSkillPoints,
                config.Progression.AttributeValueDivisor,
                config.Progression.SkillValueDivisor),
            new LifeConfig(config.Life.BaseLife, config.Life.VitalityLifeMultiplier),
            new CollectionConfig(
                config.Collection.MiningActionTime,
                config.Collection.WoodcuttingActionTime,
                config.Collection.HuntingActionTime,
                config.Collection.FishingActionTime,
                config.Collection.HerbGatheringActionTime,
                config.Collection.ProspectingActionTime,
                config.Collection.ProgressionReferenceTime)
            {
                LevelChances = config.Collection.LevelChances
            },
            new TravelConfig(config.Travel.ActionTime, config.Travel.MovementSpeed),
            new CombatConfig(
                new RollRange(config.Combat.HitRollRange.Min, config.Combat.HitRollRange.Max),
                new RollRange(config.Combat.EvadeRollRange.Min, config.Combat.EvadeRollRange.Max),
                config.Combat.BaseCriticalMultiplier,
                new TargetingConfig(config.Combat.Targeting.LowLifeWeight, config.Combat.Targeting.ThreatWeight,
                    config.Combat.Targeting.RangedThreatModifier, config.Combat.Targeting.ExoticThreatModifier)),
            new SaveConfig(config.Save.AutoSaveIntervalSeconds))
        {
            SkillTests = config.SkillTests.ToConfig(),
            Cautious = config.Cautious,
            StartingKnowledge = config.StartingKnowledge,
            Training = config.Training,
            Crafting = config.Crafting,
            Smelting = config.Smelting,
            Tanning = config.Tanning,
            Sawing = config.Sawing,
            Carrying = config.Carrying,
            Selling = config.Selling.ToConfig(),
            Currency = config.Currency
        };

        gameConfig.Validate();
        var monsterPoints = new MonsterStatProgression(config.MonsterProgression.PointsPerLevel,
            config.MonsterProgression.RangesByLevel.ToDictionary(entry => entry.Key, entry => new RollRange(entry.Value.Min, entry.Value.Max)));
        return (gameConfig, monsterPoints, config.StandardEquipmentOre);
    }

    private static IReadOnlyList<WeaponTemplate> LoadWeapons(string path)
    {
        var weapons = ReadJson<List<WeaponDto>>(path);
        return weapons.ConvertAll(weapon =>
        {
            var slot = ParseEnum<EquipmentSlot>(weapon.Slot);
            if (slot is not (EquipmentSlot.MainHand or EquipmentSlot.Offhand) || !IsValidWeight(weapon.Weight))
            {
                throw new InvalidOperationException($"Weapon {weapon.Name} has an invalid slot or weight.");
            }

            return new WeaponTemplate(
                weapon.Name,
                ParseEnum<WeaponSize>(weapon.Size),
                ParseEnum<WeaponDamageCategory>(weapon.DamageCategory),
                slot,
                ParseWeaponTraits(weapon.Traits, weapon.Name), weapon.Id, weapon.Weight);
        });
    }

    private static WeaponTrait ParseWeaponTraits(List<string>? traits, string name)
    {
        var result = WeaponTrait.None;
        foreach (var value in traits ?? [])
        {
            if (!Enum.TryParse<WeaponTrait>(value, true, out var trait)
                || trait is not (WeaponTrait.Ranged or WeaponTrait.Exotic) || (result & trait) != 0)
                throw new InvalidOperationException($"Weapon {name} has an invalid or duplicate trait: {value}.");
            result |= trait;
        }
        return result;
    }

    private static IReadOnlyList<IEquipmentTemplate> LoadEquipment(string path)
    {
        if (!FileAccess.FileExists(path))
        {
            return Array.Empty<IEquipmentTemplate>();
        }

        return ReadJson<List<EquipmentDto>>(path).ConvertAll<IEquipmentTemplate>(item =>
        {
            var slot = ParseEnum<EquipmentSlot>(item.Slot);
            var kind = ParseEnum<EquipmentKind>(item.Kind);
            if (slot is EquipmentSlot.None or EquipmentSlot.MainHand)
            {
                throw new InvalidOperationException($"Equipment {item.Name} is not a weapon and cannot use slot {slot}.");
            }

            if (!IsValidWeight(item.Weight))
            {
                throw new InvalidOperationException($"Equipment {item.Name} requires a finite non-negative weight.");
            }

            if (kind != EquipmentKind.Other && slot != EquipmentSlot.Offhand)
            {
                throw new InvalidOperationException($"Equipment {item.Name} of type {kind} requires the offhand slot.");
            }

            if (slot != EquipmentSlot.Chest)
            {
                return new SlottedEquipmentTemplate(item.Name, slot, kind, item.Id, item.Weight);
            }

            return new ArmorTemplate(item.Name, ParseEnum<ArmorCategory>(item.Category), item.Id, item.Weight);
        });
    }

    private static bool IsValidWeight(float weight) => float.IsFinite(weight) && weight >= 0;

    private static IReadOnlyList<MaterialItem> ToMaterials(List<MaterialDto> materials) =>
        materials.ConvertAll(material => new MaterialItem(material.Name, material.Level, material.Weight, material.Id,
            material.Kind ?? throw new InvalidOperationException($"Material {material.Name} has no kind.")));

    private static ItemCatalog LoadItems(string path) =>
        new(ReadJson<List<ItemDto>>(path).ConvertAll(item => new ItemTemplate(item.Id, item.Name, item.Level, item.Weight,
            (item.Ingredient ? ItemUses.Ingredient : ItemUses.None)
            | (item.Sellable ? ItemUses.Sellable : ItemUses.None)
            | (item.Consumable ? ItemUses.Consumable : ItemUses.None),
            item.Icon)));

    private static IReadOnlyList<MonsterArchetype> LoadMonsterArchetypes(string path) =>
        ReadJson<List<MonsterArchetypeDto>>(path).ConvertAll(archetype => new MonsterArchetype(archetype.Id, archetype.Name,
            archetype.SkillBonuses?.ToDictionary(item => ParseEnum<SkillType>(item.Key), item => item.Value)));

    private static IReadOnlyList<Race> LoadRaces(string path) =>
        ReadJson<List<RaceDto>>(path).ConvertAll(race => new Race(race.Id, race.Name,
            race.AttributeBonuses?.ToDictionary(item => ParseEnum<AttributeType>(item.Key), item => item.Value)));

    private static IReadOnlyList<CreatureDefinition> LoadCreatures(string path)
    {
        var creatures = ReadJson<List<CreatureDto>>(path);
        return creatures.ConvertAll(creature => new CreatureDefinition(
            creature.Name,
            creature.Archetype,
            creature.Race,
            creature.BaseLife,
            creature.VitalityLifeMultiplier,
            creature.MainHandWeapon,
            new SpriteReference(creature.Sprite?.Id ?? string.Empty),
            creature.AttributeBonuses?.ToDictionary(item => ParseEnum<AttributeType>(item.Key), item => item.Value),
            creature.SkillBonuses?.ToDictionary(item => ParseEnum<SkillType>(item.Key), item => item.Value),
            (creature.EquipmentPools ?? new Dictionary<string, List<string>>()).ToDictionary(
                item => ParseEnum<EquipmentSlot>(item.Key),
                item => (IReadOnlyList<string>)(item.Value ?? throw new InvalidOperationException(
                    $"Creature {creature.Name} has a missing item list for {item.Key}."))),
            (creature.Drops ?? []).ConvertAll(drop => new DropDefinition(drop.Item, drop.Chance, drop.Quantity)),
            creature.Id));
    }

    private static (IReadOnlyList<EncounterTemplate> Templates, IReadOnlyDictionary<string, string?> LegacyKinds)
        LoadEncounters(string path, IReadOnlyList<CreatureDefinition> creatures)
    {
        var encounters = ReadJson<List<EncounterDto>>(path);
        var namesById = creatures.Where(creature => !string.IsNullOrWhiteSpace(creature.Id))
            .ToDictionary(creature => creature.Id, creature => creature.Name, StringComparer.OrdinalIgnoreCase);
        var templates = encounters.ConvertAll(encounter => new EncounterTemplate(
            encounter.Id,
            encounter.Name,
            encounter.Monsters.ConvertAll(monster => CreateEncounterMonster(monster, namesById))));
        return (templates, encounters.ToDictionary(encounter => encounter.Id, encounter => encounter.Kind,
            StringComparer.OrdinalIgnoreCase));
    }

    private static CreatureTemplate CreateEncounterMonster(EncounterMonsterDto monster, IReadOnlyDictionary<string, string> namesById)
    {
        if (monster.Strategy?.Any(rule => rule is null || !rule.IsValid()) == true)
        {
            throw new InvalidOperationException($"Monster {monster.CreatureName} has an invalid encounter strategy.");
        }
        var name = monster.CreatureId is not null && namesById.TryGetValue(monster.CreatureId, out var resolved) ? resolved : monster.CreatureName;
        return new CreatureTemplate(name, new SpriteReference(monster.Sprite?.Id ?? string.Empty),
            monster.Strategy?.ToArray(), monster.CreatureId);
    }

    private static IReadOnlyList<RegionDefinition> LoadRegions(string path, IReadOnlyDictionary<string, string?> legacyEncounterKinds)
    {
        var regions = ReadJson<List<RegionDto>>(path);
        return regions.ConvertAll(region => new RegionDefinition(
            new Vector2I(region.AtlasX, region.AtlasY),
            region.Id,
            region.Name,
            region.IsSafeSpot,
            region.EncounterProbabilityModifier,
            region.EncountersByTerrain.ToDictionary(
                pair => ParseEnum<TerrainType>(pair.Key),
                pair => ReadTerrainEncounterTable(pair.Value, legacyEncounterKinds, $"Region {region.Id} terrain {pair.Key}")),
            GodotColorParser.ParseHex(region.Color)));
    }

    private static ContentEncounterTable ReadTerrainEncounterTable(JsonElement value,
        IReadOnlyDictionary<string, string?> legacyEncounterKinds, string source)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            return SplitLegacyEncounterIds(ReadEncounterIds(value, source)!, legacyEncounterKinds, source);
        }

        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"{source} requires an encounter table object.");
        }

        var table = value.Deserialize<RegionEncounterTableDto>(JsonOptions)!;
        return new ContentEncounterTable(table.Travel ?? [], table.Exploration ?? [], table.TravelChances, table.ExplorationChances);
    }

    private static ContentEncounterTable SplitLegacyEncounterIds(IReadOnlyList<string?> ids,
        IReadOnlyDictionary<string, string?> legacyEncounterKinds, string source)
    {
        var travel = new List<string>();
        var exploration = new List<string>();
        foreach (var id in ids)
        {
            if (string.IsNullOrWhiteSpace(id) || !legacyEncounterKinds.TryGetValue(id, out var kind))
            {
                throw new InvalidOperationException($"{source} references unknown encounter '{id}' in its legacy table.");
            }

            var table = kind?.Trim().ToUpperInvariant() switch
            {
                null or "RANDOM" or "0" => travel,
                "EXPLORATION" or "1" => exploration,
                _ => throw new InvalidOperationException($"{source} references encounter '{id}' with unknown legacy kind '{kind}'.")
            };
            table.Add(id);
        }

        return new ContentEncounterTable(travel, exploration);
    }

    private static IReadOnlyList<string>? ReadEncounterIds(JsonElement value, string source) => value.ValueKind switch
    {
        JsonValueKind.Null => null,
        JsonValueKind.Array => value.Deserialize<List<string>>(JsonOptions)!,
        _ => throw new InvalidOperationException($"{source} requires an array of encounter IDs or null.")
    };

    private static IReadOnlyList<ZoneDefinition> LoadZones(string path)
    {
        var zones = ReadJson<List<ZoneDto>>(path);
        return zones.ConvertAll(zone =>
        {
            if (string.IsNullOrWhiteSpace(zone.Id) || string.IsNullOrWhiteSpace(zone.Name)
                || zone.Level <= 0 || !float.IsFinite(zone.EncounterProbabilityModifier))
            {
                throw new InvalidOperationException($"Zone {zone.Id} has invalid data.");
            }

            return new ZoneDefinition(
                new Vector2I(zone.AtlasX, zone.AtlasY),
                zone.Id,
                zone.Name,
                zone.Level,
                zone.EncounterProbabilityModifier,
                GodotColorParser.ParseHex(zone.Color),
                (zone.Cells ?? []).Select(cell => new TilePosition(cell.X, cell.Y)).ToArray());
        });
    }

    private static IReadOnlyList<PlaceDefinition> LoadPlaces(
        string path, RuntimeMaterialCatalog materials, RuntimeEncounterCatalog encounters,
        IReadOnlyDictionary<string, string?> legacyEncounterKinds, PowerCatalog powers)
    {
        if (!FileAccess.FileExists(path))
        {
            return Array.Empty<PlaceDefinition>();
        }

        var entries = ReadJson<List<PlaceDto?>>(path);
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var positions = new HashSet<TilePosition>();
        var masterIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var merchantIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var churchIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var workshopIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var places = new List<PlaceDefinition>(entries.Count);
        foreach (var entry in entries)
        {
            if (entry is null || string.IsNullOrWhiteSpace(entry.Id) || string.IsNullOrWhiteSpace(entry.Name))
            {
                throw new InvalidOperationException("Every place must have an id and a name.");
            }
            if (entry.Level is <= 0)
            {
                throw new InvalidOperationException($"Place {entry.Id} has an invalid level.");
            }

            var position = new TilePosition(entry.X, entry.Y);
            if (!ids.Add(entry.Id))
            {
                throw new InvalidOperationException($"Duplicate place id: {entry.Id}.");
            }
            if (!positions.Add(position))
            {
                throw new InvalidOperationException($"Duplicate place coordinates: {position}.");
            }

            foreach (var master in entry.Masters ?? [])
            {
                if (master is null)
                {
                    throw new InvalidOperationException($"Place {entry.Id} has an empty master entry.");
                }
                master.Validate(powers);
                if (!masterIds.Add(master.Id))
                {
                    throw new InvalidOperationException($"Duplicate master id: {master.Id}.");
                }
            }

            var merchants = ReadPlaceServices(entry.Merchants, entry.Id, "merchant", merchantIds);
            var churches = ReadPlaceServices(entry.Churches, entry.Id, "church", churchIds);
            var workshops = ReadWorkshops(entry.Forges, Workshop.Forge, entry.Id, workshopIds)
                .Concat(ReadWorkshops(entry.Tanneries, Workshop.Tannery, entry.Id, workshopIds))
                .Concat(ReadWorkshops(entry.Sawmills, Workshop.Sawmill, entry.Id, workshopIds))
                .Concat(ReadWorkshops(entry.Jewelers, Workshop.Jeweler, entry.Id, workshopIds))
                .ToArray();

            var legacy = entry.EncounterIds is not null
                && (entry.TravelEncounterIds.ValueKind == JsonValueKind.Undefined || entry.ExplorationEncounterIds.ValueKind == JsonValueKind.Undefined)
                ? SplitLegacyEncounterIds(entry.EncounterIds, legacyEncounterKinds, $"Place {entry.Id}")
                : null;
            var travel = entry.TravelEncounterIds.ValueKind == JsonValueKind.Undefined
                ? legacy?.Travel
                : ReadEncounterIds(entry.TravelEncounterIds, $"Place {entry.Id} travel table");
            var exploration = entry.ExplorationEncounterIds.ValueKind == JsonValueKind.Undefined
                ? legacy?.Exploration
                : ReadEncounterIds(entry.ExplorationEncounterIds, $"Place {entry.Id} exploration table");
            var place = new PlaceDefinition(
                entry.Id, entry.Name, position,
                WoodcuttingMaterials: ResolvePlaceReferences(entry.WoodcuttingMaterials, materials.GetMaterial, entry.Id, "woodcutting material"),
                TravelEncounters: ResolvePlaceReferences(travel, encounters.GetEncounter, entry.Id, "travel encounter"),
                ExplorationEncounters: ResolvePlaceReferences(exploration, encounters.GetEncounter, entry.Id, "exploration encounter"),
                Level: entry.Level, IsSafe: entry.IsSafe, IsStart: entry.IsStart,
                Masters: entry.Masters?.Cast<MasterDefinition>().ToArray(),
                Merchants: merchants, Churches: churches, Workshops: workshops)
            {
                TravelEncounterChances = entry.TravelEncounterChances,
                ExplorationEncounterChances = entry.ExplorationEncounterChances
            };
            EncounterWeights.Resolve(place.TravelEncounters ?? [], place.TravelEncounterChances);
            EncounterWeights.Resolve(place.ExplorationEncounters ?? [], place.ExplorationEncounterChances);
            places.Add(place);
        }

        if (places.Count(place => place.IsStart) > 1)
        {
            throw new InvalidOperationException("Only one place can be the starting place.");
        }

        return places.AsReadOnly();
    }

    private static IEnumerable<WorkshopDefinition> ReadWorkshops(List<PlaceServiceDto?>? entries, Workshop kind, string placeId,
        HashSet<string> knownIds) =>
        ReadPlaceServices(entries, placeId, kind.ToString().ToLowerInvariant(), knownIds)?
            .Select(entry => new WorkshopDefinition(entry.Id, entry.Name, kind)) ?? [];

    private sealed record PlaceServiceDto(string Id, string Name) : IPlaceService;

    private static IReadOnlyList<T>? ReadPlaceServices<T>(
        List<T?>? entries, string placeId, string serviceType, HashSet<string> knownIds)
        where T : class, IPlaceService
    {
        if (entries is null)
        {
            return null;
        }

        var services = new List<T>(entries.Count);
        foreach (var entry in entries)
        {
            if (entry is null || string.IsNullOrWhiteSpace(entry.Id) || string.IsNullOrWhiteSpace(entry.Name))
            {
                throw new InvalidOperationException($"Place {placeId} has an invalid {serviceType}.");
            }
            if (!knownIds.Add(entry.Id))
            {
                throw new InvalidOperationException($"Duplicate {serviceType} id: {entry.Id}.");
            }
            services.Add(entry);
        }

        return services.AsReadOnly();
    }

    private static IReadOnlyList<T>? ResolvePlaceReferences<T>(
        IReadOnlyList<string?>? references, Func<string, T> getReference, string placeId, string referenceType)
    {
        if (references is null)
        {
            return null;
        }

        var resolved = new List<T>(references.Count);
        foreach (var reference in references)
        {
            if (string.IsNullOrWhiteSpace(reference))
            {
                throw new InvalidOperationException($"Place {placeId} has an empty {referenceType} reference.");
            }

            try
            {
                resolved.Add(getReference(reference));
            }
            catch (KeyNotFoundException exception)
            {
                throw new InvalidOperationException($"Place {placeId} references unknown {referenceType} '{reference}'.", exception);
            }
        }

        return resolved.AsReadOnly();
    }

    private static IReadOnlyList<TerrainTileDefinition> LoadTerrainTiles(string path, IReadOnlyList<EncounterTemplate> encounters)
    {
        var terrainTiles = ReadJson<List<TerrainTileDto>>(path);
        var byId = encounters.ToDictionary(encounter => encounter.Id, StringComparer.OrdinalIgnoreCase);
        return terrainTiles.ConvertAll(tile =>
        {
            var travelEncounters = ResolvePlaceReferences(tile.TravelEncounterIds, id => byId[id], tile.Type, "terrain travel encounter") ?? [];
            EncounterWeights.Resolve(travelEncounters, tile.TravelEncounterChances);
            return new TerrainTileDefinition(
            new Vector2I(tile.AtlasX, tile.AtlasY),
            new TerrainData(
                ParseEnum<TerrainType>(tile.Type),
                tile.IsWalkable,
                tile.MoveSpeed,
                tile.Quality,
                tile.EncounterRateModifier,
                tile.AllowsMining,
                tile.AllowsWoodcutting,
                tile.IsPlace,
                tile.AllowsHunting,
                tile.AllowsFishing,
                tile.AllowsProspecting),
            tile.MiningMaterial,
            tile.WoodcuttingMaterial,
            GodotColorParser.ParseHex(tile.Color),
            tile.SourceId,
            travelEncounters, tile.TravelEncounterChances);
        });
    }

    private static T ReadJson<T>(string path)
    {
        if (!FileAccess.FileExists(path))
        {
            throw new InvalidOperationException($"JSON file not found: {path}.");
        }

        var json = FileAccess.GetFileAsString(path);
        return JsonSerializer.Deserialize<T>(json, JsonOptions)
            ?? throw new InvalidOperationException($"JSON file is empty or invalid: {path}.");
    }

    private static TEnum ParseEnum<TEnum>(string value)
        where TEnum : struct, Enum
    {
        return Enum.TryParse<TEnum>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw new InvalidOperationException($"Unknown {typeof(TEnum).Name} value: {value}.");
    }

    private sealed class PlaceDto
    {
        public Dictionary<string, double>? TravelEncounterChances { get; set; }
        public Dictionary<string, double>? ExplorationEncounterChances { get; set; }
        public bool IsSafe { get; set; }
        public bool IsStart { get; set; }
        public string? Id { get; set; }
        public string? Name { get; set; }
        public required int X { get; set; }
        public required int Y { get; set; }
        public int? Level { get; set; }
        public List<string?>? WoodcuttingMaterials { get; set; }
        public JsonElement TravelEncounterIds { get; set; }
        public JsonElement ExplorationEncounterIds { get; set; }
        // Older places used a single list that depended on each encounter's global kind.
        public List<string?>? EncounterIds { get; set; }
        public List<MasterDefinition?>? Masters { get; set; }
        public List<MerchantDefinition?>? Merchants { get; set; }
        public List<ChurchDefinition?>? Churches { get; set; }
        public List<PlaceServiceDto?>? Forges { get; set; }
        public List<PlaceServiceDto?>? Tanneries { get; set; }
        public List<PlaceServiceDto?>? Sawmills { get; set; }
        public List<PlaceServiceDto?>? Jewelers { get; set; }
    }

    private sealed class GameConfigDto
    {
        public float EncounterProbability { get; set; }
        public float EncounterInterval { get; set; } = 1;
        public EncounterPolicyDto EncounterPolicy { get; set; } = new();
        public float EncounterRampPerSecond { get; set; }
        public float EncounterRampMaxBonus { get; set; }
        public float CorpseDecayTime { get; set; }
        public ProgressionConfigDto Progression { get; set; } = new();
        public LifeConfigDto Life { get; set; } = new();
        public CollectionConfigDto Collection { get; set; } = new();
        public TravelConfigDto Travel { get; set; } = new();
        public CombatConfigDto Combat { get; set; } = new();
        public SaveConfigDto Save { get; set; } = new();
        public MonsterProgressionDto MonsterProgression { get; set; } = new();
        public SkillTestConfigDto SkillTests { get; set; } = new();
        public CautiousConfig Cautious { get; set; } = CautiousConfig.Default;
        public CombatKnowledgeData StartingKnowledge { get; set; } = CombatKnowledgeData.Empty;
        public TrainingConfig Training { get; set; } = TrainingConfig.Default;
        public CraftingConfig Crafting { get; set; } = CraftingConfig.Default;
        public MaterialProcessingConfig Smelting { get; set; } = MaterialProcessingConfig.DefaultSmelting;
        public MaterialProcessingConfig Tanning { get; set; } = MaterialProcessingConfig.DefaultTanning;
        public MaterialProcessingConfig Sawing { get; set; } = MaterialProcessingConfig.DefaultSawing;
        public CarryingConfig Carrying { get; set; } = CarryingConfig.Default;
        public SellingConfigDto Selling { get; set; } = new();
        public CurrencyConfig Currency { get; set; } = CurrencyConfig.Default;
        public string StandardEquipmentOre { get; set; } = string.Empty;
    }

    private sealed class SellingConfigDto
    {
        public Dictionary<string, long>? BasePrices { get; set; }
        public double LevelGrowth { get; set; } = SellingConfig.Default.LevelGrowth;
        public double RareMultiplier { get; set; } = SellingConfig.Default.RareMultiplier;
        public double EquipmentMultiplier { get; set; } = SellingConfig.Default.EquipmentMultiplier;

        public SellingConfig ToConfig() => new(BasePrices is null
                ? SellingConfig.Default.BasePrices
                : BasePrices.ToDictionary(entry => ParseEnum<MaterialKind>(entry.Key), entry => entry.Value),
            LevelGrowth, RareMultiplier, EquipmentMultiplier);
    }

    private sealed class CraftingDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Slot { get; set; } = string.Empty;
        public string Size { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public MaterialKind? CraftingMaterialKind { get; set; }
        public int CraftingMaterialQuantity { get; set; } = 1;
        public float Weight { get; set; }
    }

    private sealed class MonsterProgressionDto
    {
        public int PointsPerLevel { get; set; } = 5;
        public Dictionary<int, RollRangeDto> RangesByLevel { get; set; } = new();
    }

    private sealed class EncounterPolicyDto
    {
        public string TerrainModifierMode { get; set; } = string.Empty;
    }

    private sealed class ProgressionConfigDto
    {
        public float InitialAttributePoints { get; set; }
        public float InitialSkillPoints { get; set; }
        public float AttributeValueDivisor { get; set; }
        public float SkillValueDivisor { get; set; }
    }

    private sealed class LifeConfigDto
    {
        public float BaseLife { get; set; }
        public float VitalityLifeMultiplier { get; set; }
    }

    private sealed class SkillTestConfigDto
    {
        public float BaseDifficulty { get; set; } = SkillTestConfig.Default.BaseDifficulty;
        public float DifficultyPerLevel { get; set; } = SkillTestConfig.Default.DifficultyPerLevel;
        public Dictionary<string, string>? Attributes { get; set; }

        public SkillTestConfig ToConfig() => new(BaseDifficulty, DifficultyPerLevel, Attributes is null
            ? SkillTestConfig.Default.Attributes
            : Attributes.ToDictionary(entry => ParseEnum<SkillType>(entry.Key), entry => ParseEnum<AttributeType>(entry.Value)));
    }

    private sealed class CollectionConfigDto
    {
        public float MiningActionTime { get; set; }
        public float WoodcuttingActionTime { get; set; }
        public float HuntingActionTime { get; set; }
        public float FishingActionTime { get; set; }
        public float HerbGatheringActionTime { get; set; }
        public float ProspectingActionTime { get; set; }
        public float ProgressionReferenceTime { get; set; }
        public List<List<int>> LevelChances { get; set; } = [[100], [90, 10], [30, 60, 10]];
    }

    private sealed class TravelConfigDto
    {
        public float ActionTime { get; set; }
        public float MovementSpeed { get; set; } = 1;
    }

    private sealed class CombatConfigDto
    {
        public RollRangeDto HitRollRange { get; set; } = new();
        public RollRangeDto EvadeRollRange { get; set; } = new();
        public float BaseCriticalMultiplier { get; set; }
        public TargetingConfigDto Targeting { get; set; } = new();
    }

    private sealed class SaveConfigDto
    {
        public float AutoSaveIntervalSeconds { get; set; }
    }

    private sealed class RollRangeDto
    {
        public int Min { get; set; }
        public int Max { get; set; }
    }

    private sealed class TargetingConfigDto
    {
        public float LowLifeWeight { get; set; }
        public float ThreatWeight { get; set; }
        public float RangedThreatModifier { get; set; } = -5;
        public float ExoticThreatModifier { get; set; } = 5;
    }

    private sealed class WeaponDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Size { get; set; } = string.Empty;
        public string DamageCategory { get; set; } = string.Empty;
        public string Slot { get; set; } = nameof(EquipmentSlot.MainHand);
        public List<string>? Traits { get; set; }
        public float Weight { get; set; }
    }

    private sealed class EquipmentDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Slot { get; set; } = string.Empty;
        public string Kind { get; set; } = nameof(EquipmentKind.Other);
        public string Category { get; set; } = string.Empty;
        public float Weight { get; set; }
    }

    private sealed class MaterialDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Level { get; set; }
        public float Weight { get; set; }
        public MaterialKind? Kind { get; set; }
        public List<string>? Terrains { get; set; }
    }

    private sealed class CreatureDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Archetype { get; set; } = string.Empty;
        public string? Race { get; set; }
        public float? BaseLife { get; set; }
        public float? VitalityLifeMultiplier { get; set; }
        public string? MainHandWeapon { get; set; }
        public SpriteDto? Sprite { get; set; }
        public Dictionary<string, float>? AttributeBonuses { get; set; }
        public Dictionary<string, float>? SkillBonuses { get; set; }
        public Dictionary<string, List<string>>? EquipmentPools { get; set; }
        public List<DropDto>? Drops { get; set; }
    }

    private sealed class DropDto
    {
        public string Item { get; set; } = string.Empty;
        public double Chance { get; set; }
        public int Quantity { get; set; } = 1;
    }

    private sealed class ItemDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Level { get; set; }
        public float Weight { get; set; }
        public string Icon { get; set; } = string.Empty;
        public bool Ingredient { get; set; }
        public bool Sellable { get; set; }
        public bool Consumable { get; set; }
    }

    private sealed class MonsterArchetypeDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public Dictionary<string, float>? SkillBonuses { get; set; }
    }

    private sealed class RaceDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public Dictionary<string, float>? AttributeBonuses { get; set; }
    }

    private sealed class EncounterDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Kind { get; set; }
        public List<EncounterMonsterDto> Monsters { get; set; } = new();
    }

    private sealed class RegionDto
    {
        public int AtlasX { get; set; }
        public int AtlasY { get; set; }
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool IsSafeSpot { get; set; }
        public float EncounterProbabilityModifier { get; set; }
        public Dictionary<string, JsonElement> EncountersByTerrain { get; set; } = new();
        public string Color { get; set; } = "#FFFFFF";
    }

    private sealed class RegionEncounterTableDto
    {
        public Dictionary<string, double>? TravelChances { get; set; }
        public Dictionary<string, double>? ExplorationChances { get; set; }
        public List<string>? Travel { get; set; }
        public List<string>? Exploration { get; set; }
    }

    private sealed class ZoneDto
    {
        public int AtlasX { get; set; }
        public int AtlasY { get; set; }
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Level { get; set; }
        public float EncounterProbabilityModifier { get; set; }
        public string Color { get; set; } = "#FFFFFF";
        public List<ZoneCellDto>? Cells { get; set; }
    }

    private sealed class ZoneCellDto
    {
        public required int X { get; set; }
        public required int Y { get; set; }
    }

    private sealed class EncounterMonsterDto
    {
        public string? CreatureId { get; set; }
        public string CreatureName { get; set; } = string.Empty;
        public SpriteDto? Sprite { get; set; }
        public List<CombatStrategyRule>? Strategy { get; set; }
    }

    private sealed class SpriteDto
    {
        public string Id { get; set; } = string.Empty;
    }

    private sealed class TerrainTileDto
    {
        public Dictionary<string, double>? TravelEncounterChances { get; set; }
        public List<string?>? TravelEncounterIds { get; set; }
        public int SourceId { get; set; }
        public int AtlasX { get; set; }
        public int AtlasY { get; set; }
        public string Type { get; set; } = string.Empty;
        public bool IsWalkable { get; set; }
        public float MoveSpeed { get; set; }
        public int Quality { get; set; }
        public int EncounterRateModifier { get; set; }
        public bool AllowsMining { get; set; }
        public bool AllowsWoodcutting { get; set; }
        public bool AllowsHunting { get; set; }
        public bool AllowsFishing { get; set; }
        public bool AllowsProspecting { get; set; }
        public bool IsPlace { get; set; }
        public string? MiningMaterial { get; set; }
        public string? WoodcuttingMaterial { get; set; }
        public string Color { get; set; } = "#FFFFFF";
    }
}
