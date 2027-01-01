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
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Loot;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Training;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.GodotAdapter.Content;

internal static class JsonGameContentLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowOutOfOrderMetadataProperties = true,
        Converters = { new SpriteJsonConverter() }
    };

    private const string WeaponsPath = "res://assets/data/content/weapons.json";
    private const string EquipmentPath = "res://assets/data/content/equipment.json";

    public static GameContent LoadDefault(string? balanceJson = null)
    {
        var (config, monsterPoints, standardEquipmentOre) = LoadConfig(balanceJson is null
            ? ReadJson<GameConfigDto>("res://assets/data/game_config.json")
            : JsonSerializer.Deserialize<GameConfigDto>(balanceJson, JsonOptions)
                ?? throw new InvalidOperationException("The game configuration is empty."));
        var creatureRecords = ReadJson<List<CreatureDto>>("res://assets/data/content/creatures.json");
        var raceRecords = ReadJson<List<RaceDto>>("res://assets/data/content/races.json");
        var powers = LoadPowers(config.SpiritPoints.DefaultPowerCost, creatureRecords, raceRecords);
        var effects = new EffectCatalog(ReadJson<List<EffectDefinition>>("res://assets/data/content/effects.json"));
        powers.ValidateEffects(effects);
        var weaponTemplates = LoadWeapons(WeaponsPath);
        var otherEquipment = LoadEquipment(EquipmentPath);
        var materialRecords = ReadJson<List<MaterialDto>>("res://assets/data/content/materials.json");
        var materialItems = ToMaterials(materialRecords);
        var creatureDefinitions = LoadCreatures(creatureRecords, powers, effects, materialItems);
        var raceStones = LoadRaceStones(raceRecords, powers);
        var creatureNames = creatureDefinitions.Where(creature => !string.IsNullOrWhiteSpace(creature.Id))
            .ToDictionary(creature => creature.Id, creature => creature.Name, StringComparer.OrdinalIgnoreCase);
        var items = new ItemCatalog(LoadItems("res://assets/data/content/items.json", effects)
            .Concat(creatureDefinitions.Where(creature => creature.AnimaStone is not null)
                .Select(creature => creature.AnimaStone!.Item))
            .Concat(raceStones.Values.Select(drop => drop.Item))
            .Concat(materialItems.Where(GardenSeed.HasSeed).Select(GardenSeed.TemplateOf)));
        var regionDefinitions = LoadRegions("res://assets/data/world/regions.json", creatureNames);
        var zoneDefinitions = LoadZones("res://assets/data/world/zones.json");
        if (zoneDefinitions.Count != 20 || !zoneDefinitions.Select(zone => zone.Level).Order().SequenceEqual(Enumerable.Range(1, 20)))
            throw new InvalidOperationException("The map requires exactly one hazard level from 1 to 20.");
        var archetypes = LoadMonsterArchetypes("res://assets/data/content/monster_archetypes.json");
        var races = LoadRaces(raceRecords, effects);
        var houseTypes = LoadHouseTypes("res://assets/data/content/house_types.json");
        var terrainTileDefinitions = LoadTerrainTiles("res://assets/data/world/terrain_tiles.json", creatureNames);

        var weapons = new RuntimeWeaponCatalog(weaponTemplates);
        var materials = new RuntimeMaterialCatalog(materialItems);
        var hazardMaterials = LoadHazardMaterials(materialItems, GroupHerbsByTerrain(materialRecords, materialItems), config.Collection);
        var recipes = LoadRecipes().Concat(LoadBrewRecipes(materialRecords, materialItems, items, config.Alchemy)).Concat(LoadSeedRecipes(materialItems, config.Alchemy)).Concat(LoadItemRecipes(items)).ToArray();
        var regions = new RuntimeRegionCatalog(regionDefinitions);
        var zones = new RuntimeZoneCatalog(zoneDefinitions);
        var standardMaterial = new StandardEquipmentMaterial(materials.GetMaterial(standardEquipmentOre), config.Smelting, recipes);
        var creatures = new CreatureCatalog(
            config,
            weaponTemplates.Cast<IEquipmentTemplate>().Concat(otherEquipment),
            archetypes,
            races,
            items,
            creatureDefinitions,
            raceStones,
            monsterPoints.GetRange,
            standardMaterial.For,
            powers);
        var terrainTiles = new TerrainTileCatalog(terrainTileDefinitions);
        var combatValues = new CombatValueCatalog(config.CombatStrategy.LifePercents, archetypes, effects.All, powers.All);
        config.ValidateStartingKnowledge(combatValues);
        var places = LoadPlaces("res://assets/data/world/places.json", materials, creatureNames, powers, combatValues, items);
        var tileEncounters = LoadTileEncounters("res://assets/data/world/tile_encounters.json", creatureNames);
        var encounterTemplates = regionDefinitions.SelectMany(region => region.Encounters)
            .Concat(terrainTileDefinitions.SelectMany(tile => tile.Encounters))
            .Concat(tileEncounters.SelectMany(tile => tile.Encounters))
            .Concat(places.SelectMany(place => place.Levels.SelectMany(PlaceLevelEncounters)))
            .ToArray();
        ContentValidator.Validate(CreateValidationData(
            weaponTemplates,
            creatureDefinitions,
            encounterTemplates,
            regionDefinitions,
            zoneDefinitions,
            terrainTileDefinitions));
        ValidateMonsterPowers(creatureDefinitions, encounterTemplates, powers);
        creatures.ValidateEncounters(encounterTemplates);
        creatures.ValidateTamableCreatures(terrainTileDefinitions.Select(tile => ($"Terrain {tile.Terrain.Type}", tile.Terrain.Tamables))
            .Concat(regionDefinitions.Select(region => ($"Region {region.Name}", region.Tamables))), config.Animals.MaxLevel);
        ValidateContentIds(weaponTemplates.Cast<IEquipmentTemplate>().Concat(otherEquipment).Select(item => (item.Id, item.Name))
            .Concat(materialItems.Select(item => (item.Id, item.Name)))
            .Concat(items.All.Where(item => !item.Has(ItemUses.Seed)).Select(item => (item.Id, item.Name)))
            .Concat(creatureDefinitions.Select(item => (item.Id, item.Name)))
            .Concat(encounterTemplates.Select(item => (item.Id, item.Name)))
            .Concat(archetypes.Select(item => (item.Id, item.Name)))
            .Concat(races.Select(item => (item.Id, item.Name)))
            .Concat(powers.All.Select(item => (item.Id, item.Name)))
            .Concat(effects.All.Select(item => (item.Id, item.Name)))
            .Concat(regionDefinitions.Select(item => (item.Id, item.Name)))
            .Concat(zoneDefinitions.Select(item => (item.Id, item.Name)))
            .Concat(places.Select(item => (item.Id, item.Name)))
            .Concat(houseTypes.Select(item => (item.Id, item.Name))));

        return new GameContent(config, weapons, materials, items, regions, zones, creatures, terrainTiles, places, powers, effects, combatValues, hazardMaterials, otherEquipment, recipes, races, tileEncounters, houseTypes);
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

    /// <summary>
    /// Alchemy recipes: a herb can name the potion and the elixir it brews, items of the items catalog that must be
    /// consumable. A potion takes <see cref="AlchemyConfig.PotionHerbs"/> herbs and an elixir <see cref="AlchemyConfig.ElixirHerbs"/>.
    /// </summary>
    private static IEnumerable<CraftingRecipe> LoadBrewRecipes(IReadOnlyList<MaterialDto> records, IReadOnlyList<MaterialItem> materials,
        ItemCatalog items, AlchemyConfig alchemy) =>
        records.Zip(materials).SelectMany(pair => new[] { (Product: pair.First.Potion, Herbs: alchemy.PotionHerbs), (Product: pair.First.Elixir, Herbs: alchemy.ElixirHerbs) }
            .Where(brew => !string.IsNullOrWhiteSpace(brew.Product))
            .Select(brew => CraftingRecipe.Brew(RequireBrewProduct(pair.Second, brew.Product!, items), pair.Second, brew.Herbs)));

    /// <summary>The seed every herb that is not rare has: <see cref="AlchemyConfig.SeedHerbs"/> of the herb brew its seed at the Apothecary.</summary>
    private static IEnumerable<CraftingRecipe> LoadSeedRecipes(IReadOnlyList<MaterialItem> materials, AlchemyConfig alchemy) =>
        materials.Where(GardenSeed.HasSeed).Select(herb => CraftingRecipe.Brew(GardenSeed.TemplateOf(herb), herb, alchemy.SeedHerbs));

    /// <summary>Items that name what crafting them takes, such as a sleeping bag: they are made at the workshop of that material.</summary>
    private static IEnumerable<CraftingRecipe> LoadItemRecipes(ItemCatalog items) =>
        items.All.Where(item => item.Crafting is not null).Select(item => EquipmentMaterials.Contains(item.Crafting!.Kind)
            ? CraftingRecipe.Item(item, item.Crafting)
            : throw new InvalidOperationException($"Item {item.Name} cannot be crafted from {item.Crafting.Kind}."));

    private static ItemTemplate RequireBrewProduct(MaterialItem herb, string productId, ItemCatalog items) =>
        herb.Kind == MaterialKind.Herb && items.TryGet(productId, out var product) && product.Has(ItemUses.Consumable)
            ? product
            : throw new InvalidOperationException($"Herb {herb.Name} brews {productId}, which must be a consumable item, and only herbs brew.");

    private static CraftingRecipe CreateEquipmentRecipe(CraftingDto item)
    {
        if (ParseEnum<EquipmentKind>(item.Kind) == EquipmentKind.Shield)
            return CraftingRecipe.Shield(item.Id, item.Name, RequireEquipmentMaterial(item, EquipmentMaterials), ParseEnum<ShieldSize>(item.Size));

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
    /// Every gathering action builds its tables the same way from the materials of its kind. Ores, woods, fish and raw
    /// leather need a common material for each hazard level from 1 to 20; herbs only grow on the terrains they list and take
    /// their level from the hazard level.
    /// </summary>
    private static IReadOnlyDictionary<PartyActionType, HazardMaterials> LoadHazardMaterials(IReadOnlyList<MaterialItem> materials,
        IReadOnlyDictionary<TerrainType, IReadOnlyList<MaterialItem>> herbsByTerrain, CollectionConfig collection)
    {
        var chances = collection.Chances;
        IEnumerable<MaterialItem> OfKind(MaterialKind kind) => materials.Where(material => material.Kind == kind);

        GatheringBonus? Bonus(GatheringBonusConfig? rule)
        {
            if (rule is null || rule.ChancePercent == 0)
                return null;

            var material = materials.SingleOrDefault(item => string.Equals(item.Id, rule.MaterialId, StringComparison.OrdinalIgnoreCase));
            if (material?.Kind is not { } kind || kind.HasCatalogLevel())
                throw new InvalidOperationException($"Gathering bonus {rule.MaterialId} must reference a material that gets its level when gathered.");

            return new GatheringBonus(material, rule.ChancePercent);
        }

        HazardMaterials EveryLevel(MaterialKind kind, string action, GatheringBonus? bonus = null)
        {
            var ofKind = OfKind(kind).ToArray();
            if (!ofKind.Where(material => !material.IsRare).Select(material => material.Level).Distinct().Order().SequenceEqual(Enumerable.Range(1, 20)))
                throw new InvalidOperationException($"{action} requires at least one common {kind} for each hazard level from 1 to 20.");
            return HazardMaterials.Everywhere(ofKind, chances, bonus);
        }

        return new Dictionary<PartyActionType, HazardMaterials>
        {
            [PartyActionType.Mine] = EveryLevel(MaterialKind.Ore, "Mining"),
            [PartyActionType.CutWood] = EveryLevel(MaterialKind.Wood, "Woodcutting"),
            [PartyActionType.Hunt] = EveryLevel(MaterialKind.RawLeather, "Hunting", Bonus(collection.HuntingBonus)),
            [PartyActionType.Fish] = EveryLevel(MaterialKind.Fish, "Fishing"),
            [PartyActionType.GatherHerbs] = HazardMaterials.ByTerrainAtHazardLevel(herbsByTerrain, chances, Bonus(collection.HerbGatheringBonus)),
            [PartyActionType.Prospect] = HazardMaterials.Everywhere(OfKind(MaterialKind.Gem), chances)
        };
    }

    private static IReadOnlyDictionary<TerrainType, IReadOnlyList<MaterialItem>> GroupHerbsByTerrain(IReadOnlyList<MaterialDto> records,
        IReadOnlyList<MaterialItem> materials) =>
        records.Zip(materials).Where(pair => pair.Second.Kind == MaterialKind.Herb)
            .SelectMany(pair => (pair.First.Terrains ?? []).Select(terrain => (Terrain: ParseEnum<TerrainType>(terrain), Herb: pair.Second)))
            .GroupBy(entry => entry.Terrain)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<MaterialItem>)group.Select(entry => entry.Herb).ToArray());

    private static ContentValidationData CreateValidationData(
        IReadOnlyList<WeaponTemplate> weapons,
        IReadOnlyList<CreatureDefinition> creatures,
        IReadOnlyList<EncounterTemplate> encounters,
        IReadOnlyList<RegionDefinition> regions,
        IReadOnlyList<ZoneDefinition> zones,
        IReadOnlyList<TerrainTileDefinition> terrainTiles)
    {
        return new ContentValidationData(
            Weapons: weapons.Select(weapon => new ContentWeaponData(string.IsNullOrEmpty(weapon.Id) ? weapon.Name : weapon.Id)).ToArray(),
            Creatures: creatures.Select(creature => new ContentCreatureData(string.IsNullOrEmpty(creature.Id) ? creature.Name : creature.Id,
                creature.EquipmentPools.ContainsKey(EquipmentSlot.MainHand) ? null : creature.MainHandWeapon)).ToArray(),
            Encounters: encounters.Select(encounter => new ContentEncounterData(
                encounter.Id,
                encounter.Monsters.Select(monster => monster.CreatureId ?? monster.CreatureName).ToArray())).ToArray(),
            Regions: regions.Select(region => new ContentRegionData(
                region.Id,
                region.AtlasCoords.X,
                region.AtlasCoords.Y)).ToArray(),
            Zones: zones.Select(zone => new ContentZoneData(zone.Id, zone.AtlasCoords.X, zone.AtlasCoords.Y)).ToArray(),
            TerrainTiles: terrainTiles.Select(tile => new ContentTerrainTileData(
                tile.AtlasCoords.X,
                tile.AtlasCoords.Y,
                tile.Terrain.Type.ToString())).ToArray());
    }

    private static (GameConfig Config, MonsterStatProgression MonsterPoints, string StandardEquipmentOre) LoadConfig(GameConfigDto config)
    {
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
                Chances = new GatheringChances(config.Collection.LevelChances, config.Collection.RareChance),
                HuntingBonus = config.Collection.HuntingBonus,
                HerbGatheringBonus = config.Collection.HerbGatheringBonus,
                StableActionTime = config.Collection.StableActionTime
            },
            new TravelConfig(config.Travel.ActionTime, config.Travel.MovementSpeed),
            new CombatConfig(
                new RollRange(config.Combat.HitRollRange.Min, config.Combat.HitRollRange.Max),
                config.Combat.DefenseBase,
                config.Combat.BaseCriticalMultiplier,
                new TargetingConfig(config.Combat.Targeting.LowLifeWeight, config.Combat.Targeting.ThreatWeight,
                    config.Combat.Targeting.RangedThreatModifier, config.Combat.Targeting.ExoticThreatModifier))
            {
                PowerTests = config.Combat.PowerTests,
                ChannelingProgressLossPercent = config.Combat.ChannelingProgressLossPercent,
                CastingSpeed = config.CastingSpeed,
                PowerDelay = config.PowerDelay
            },
            new SaveConfig(config.Save.AutoSaveIntervalSeconds))
        {
            SkillTests = config.SkillTests.ToConfig(),
            Cautious = config.Cautious,
            StartingKnowledge = config.StartingKnowledge,
            CombatStrategy = config.CombatStrategy,
            Training = config.Training,
            Bestiary = config.Bestiary,
            Crafting = config.Crafting,
            Smelting = config.Smelting,
            Tanning = config.Tanning,
            Sawing = config.Sawing,
            BandageCrafting = config.BandageCrafting,
            Alchemy = config.Alchemy,
            Carrying = config.Carrying,
            Selling = config.Selling.ToConfig(),
            Currency = config.Currency,
            CharacterCreation = config.CharacterCreation,
            Recovery = config.Recovery,
            SpiritPoints = config.SpiritPoints,
            ItemLevelBonuses = config.ItemLevelBonuses,
            AttackSpeed = config.AttackSpeed,
            MonsterMagicLevels = config.MonsterMagicLevels,
            EncounterTuning = config.EncounterTuning,
            PlaceLevels = config.PlaceLevels,
            Animals = config.Animals,
            Gossip = config.Gossip,
            Houses = config.Houses,
            CreatureLevel = config.CreatureLevel,
            GroundLootLifetimeSeconds = config.GroundLootLifetimeSeconds
        };

        gameConfig.Validate();
        var monsterPoints = new MonsterStatProgression(config.MonsterProgression.PointsPerLevel,
            config.MonsterProgression.RangesByLevel.ToDictionary(entry => entry.Key, entry => new RollRange(entry.Value.Min, entry.Value.Max)));
        return (gameConfig, monsterPoints, config.StandardEquipmentOre);
    }

    private static PowerCatalog LoadPowers(int defaultSpiritPointCost, IReadOnlyList<CreatureDto> creatures, IReadOnlyList<RaceDto> races) =>
        new(ReadJson<List<JsonElement>>("res://assets/data/content/powers.json").Select(entry => ReadPower(entry, defaultSpiritPointCost))
            .Concat(creatures.SelectMany(creature => (creature.ExclusivePowers ?? [])
                .Select(entry => ReadPower(entry, defaultSpiritPointCost, new PowerOwner(PowerOwnerKind.Monster, creature.Id)))))
            .Concat(races.SelectMany(race => (race.ExclusivePowers ?? [])
                .Select(entry => ReadPower(entry, defaultSpiritPointCost, new PowerOwner(PowerOwnerKind.Race, race.Id))))));

    private static PowerDefinition ReadPower(JsonElement entry, int defaultSpiritPointCost, PowerOwner? owner = null)
    {
        var power = entry.Deserialize<PowerDefinition>(JsonOptions)
            ?? throw new InvalidOperationException("The powers catalog contains an empty entry.");
        var costIsSet = entry.EnumerateObject().Any(property => property.Name.Equals("spiritPointCost", StringComparison.OrdinalIgnoreCase));
        return power with { Owner = owner, SpiritPointCost = costIsSet ? power.SpiritPointCost : defaultSpiritPointCost };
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
                ParseWeaponTraits(weapon.Traits, weapon.Name), weapon.Id, weapon.Weight, ParseElement(weapon.Element), weapon.TwoHanded);
        });
    }

    /// <summary>The element of a weapon, or null when it has none. Only elements can replace the physical type.</summary>
    private static DamageType? ParseElement(string? element)
    {
        if (string.IsNullOrWhiteSpace(element))
        {
            return null;
        }

        var type = ParseEnum<DamageType>(element);
        return type.IsElement() ? type : throw new InvalidOperationException($"{element} is not an element a weapon can carry.");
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

            var hasSize = !string.IsNullOrWhiteSpace(item.Size);
            if (hasSize != (kind == EquipmentKind.Shield))
            {
                throw new InvalidOperationException($"Equipment {item.Name} needs a size if and only if it is a shield.");
            }

            if (slot != EquipmentSlot.Chest)
            {
                return new SlottedEquipmentTemplate(item.Name, slot, kind, item.Id, item.Weight, hasSize ? ParseEnum<ShieldSize>(item.Size) : null);
            }

            return new ArmorTemplate(item.Name, ParseEnum<ArmorCategory>(item.Category), item.Id, item.Weight);
        });
    }

    private static bool IsValidWeight(float weight) => float.IsFinite(weight) && weight >= 0;

    private static IReadOnlyList<MaterialItem> ToMaterials(List<MaterialDto> materials) =>
        materials.ConvertAll(material =>
        {
            var kind = material.Kind ?? throw new InvalidOperationException($"Material {material.Name} has no kind.");
            return new MaterialItem(material.Name, kind.HasCatalogLevel() ? material.Level : 0, material.Weight, material.Id, kind, material.Rare);
        });

    private static IReadOnlyList<ItemTemplate> LoadItems(string path, EffectCatalog effects) =>
        ReadJson<List<ItemDto>>(path).ConvertAll(item => new ItemTemplate(item.Id, item.Name, item.Level, item.Weight,
            (item.Ingredient ? ItemUses.Ingredient : ItemUses.None)
            | (item.Sellable ? ItemUses.Sellable : ItemUses.None)
            | (item.Consumable ? ItemUses.Consumable : ItemUses.None),
            item.BasePrice, item.Icon, effect: LoadConsumableEffect(item, effects), restoration: LoadRestoration(item),
            crafting: item.CraftingMaterialKind is { } kind ? new ItemCrafting(kind, item.CraftingMaterialQuantity) : null,
            shelter: item.ShelterCoverage is { } coverage ? new RestShelter(coverage, item.ShelterReductionAtLevel1, item.ShelterReductionAtTopLevel) : null,
            furniture: LoadFurniture(item, effects)));

    /// <summary>The bonus a piece of furniture gives, or null when the item is not furniture. The effect must be in the effects catalog.</summary>
    private static FurnitureBonus? LoadFurniture(ItemDto item, EffectCatalog effects) => string.IsNullOrWhiteSpace(item.FurnitureEffect)
        ? null
        : effects.Contains(item.FurnitureEffect) && item.FurnitureSeconds > 0
            ? new FurnitureBonus(item.FurnitureEffect, item.FurnitureSeconds)
            : throw new InvalidOperationException($"Furniture {item.Name} needs an existing effect and a positive duration.");

    /// <summary>What a consumable item restores at once, or null when it restores nothing.</summary>
    private static ItemRestoration? LoadRestoration(ItemDto item) => item.RestoresLife == 0 && item.RestoresSpiritPoints == 0
        ? null
        : item.Consumable && item.RestoresLife >= 0 && item.RestoresSpiritPoints >= 0
            ? new ItemRestoration(item.RestoresLife, item.RestoresSpiritPoints)
            : throw new InvalidOperationException($"Item {item.Name} needs to be consumable to restore life or Spirit Points, with no negative amount.");

    /// <summary>The effect a consumable item gives, or null when it names none. The effect must be in the effects catalog.</summary>
    private static ConsumableEffect? LoadConsumableEffect(ItemDto item, EffectCatalog effects)
    {
        if (string.IsNullOrWhiteSpace(item.Effect))
        {
            return item.Elixir ? throw new InvalidOperationException($"Elixir {item.Name} needs an effect.") : null;
        }

        return item.Consumable && effects.Contains(item.Effect) && item.EffectSeconds > 0
            ? new ConsumableEffect(item.Effect, item.EffectSeconds, item.Elixir)
            : throw new InvalidOperationException($"Item {item.Name} needs to be consumable, with an existing effect and a positive duration.");
    }

    private static IReadOnlyList<MonsterArchetype> LoadMonsterArchetypes(string path) =>
        ReadJson<List<MonsterArchetypeDto>>(path).ConvertAll(archetype => new MonsterArchetype(archetype.Id, archetype.Name,
            archetype.SkillBonuses?.ToDictionary(item => ParseEnum<SkillType>(item.Key), item => item.Value),
            ParsePropertyBonuses(archetype.PropertyBonuses)));

    private static IReadOnlyList<HouseType> LoadHouseTypes(string path) =>
        ReadJson<List<HouseTypeDto>>(path).ConvertAll(type => new HouseType(type.Id, type.Name, type.TotalPerPart, type.MinimumMaterialLevel,
            type.Parts.ConvertAll(ParseEnum<HousePart>), type.StorageWeight, type.Workstations, type.AllowsPlants, type.RaisesAnimals,
            type.KeptAnimals, type.Sprite, type.PermitPrice, type.FurnitureSlots, type.GardenPlots));

    private static IReadOnlyList<Race> LoadRaces(List<RaceDto> races, EffectCatalog effects) =>
        races.ConvertAll(race => new Race(race.Id, race.Name,
            race.AttributeBonuses?.ToDictionary(item => ParseEnum<AttributeType>(item.Key), item => item.Value), race.IsHeroRace,
            ParsePropertyBonuses(race.PropertyBonuses),
            CreatureTraitsLoader.Load(race.Id, race.Name, race.InnateEffects, race.DamageReactions, effects)));

    private static Dictionary<PropertyType, float>? ParsePropertyBonuses(Dictionary<string, float>? bonuses) =>
        bonuses?.ToDictionary(item => ParseEnum<PropertyType>(PropertyTypeJsonConverter.CurrentName(item.Key)), item => item.Value);

    private static IReadOnlyDictionary<string, ItemDrop> LoadRaceStones(IEnumerable<RaceDto> races, PowerCatalog powers)
    {
        var stones = new Dictionary<string, ItemDrop>(StringComparer.OrdinalIgnoreCase);
        foreach (var race in races)
        {
            if (race.AnimaStone is not { } stone)
                continue;

            if (powers.Find(stone.PowerId)?.Owner is not { Kind: PowerOwnerKind.Race } owner
                || !StringComparer.OrdinalIgnoreCase.Equals(owner.Id, race.Id))
                throw new InvalidOperationException($"Race {race.Name} can teach only one of its own powers through an Anima Stone.");

            stones.Add(race.Id, CreateAnimaStone(race.Name, stone));
        }

        return stones;
    }

    private static IReadOnlyList<CreatureDefinition> LoadCreatures(List<CreatureDto> creatures, PowerCatalog powers, EffectCatalog effects,
        IReadOnlyList<MaterialItem> materials) =>
        creatures.ConvertAll(creature => new CreatureDefinition(
            creature.Name,
            creature.Archetype,
            creature.Race,
            creature.BaseLife,
            creature.VitalityLifeMultiplier,
            creature.MainHandWeapon,
            creature.Sprite,
            creature.AttributeBonuses?.ToDictionary(item => ParseEnum<AttributeType>(item.Key), item => item.Value),
            creature.SkillBonuses?.ToDictionary(item => ParseEnum<SkillType>(item.Key), item => item.Value),
            (creature.EquipmentPools ?? new Dictionary<string, List<string>>()).ToDictionary(
                item => ParseEnum<EquipmentSlot>(item.Key),
                item => (IReadOnlyList<string>)(item.Value ?? throw new InvalidOperationException(
                    $"Creature {creature.Name} has a missing item list for {item.Key}."))),
            (creature.Drops ?? []).ConvertAll(drop => new DropDefinition(drop.Item, drop.Chance, drop.Quantity)),
            creature.Id,
            creature.NaturalGear?.ToDictionary(item => ParseEnum<EquipmentSlot>(item.Key), item => ParseNaturalGear(item.Value)),
            creature.Strategy?.ToArray(),
            (creature.PowerIds ?? []).Concat(powers.All.Where(power => power.Owner is not null
                && powers.CanMonsterUse(power.Id, creature.Id, creature.Race)).Select(power => power.Id))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            creature.AnimaStone is { } stone ? CreateAnimaStone(creature.Name, stone) : null,
            ParsePropertyBonuses(creature.PropertyBonuses),
            CreatureTraitsLoader.Load(creature.Id, creature.Name, creature.InnateEffects, creature.DamageReactions, effects),
            ParseRank(creature),
            (creature.ExtraWeapons ?? []).ConvertAll(weapon => new ExtraWeaponDefinition(weapon.Weapons ?? [],
                weapon.Natural is null ? null : ParseNaturalGear(weapon.Natural))),
            creature.Tamable,
            creature.MountSpeedPercent is { } speed ? new MountTraits(speed) : null,
            (creature.StableMaterials ?? []).ConvertAll(id => materials.FirstOrDefault(material => string.Equals(material.Id, id, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"Creature {creature.Name} gives {id} at a stable, which is not a material."))));

    private static MonsterRankProfile ParseRank(CreatureDto creature) => new(
        string.IsNullOrWhiteSpace(creature.Rank) ? MonsterRank.Normal : ParseEnum<MonsterRank>(creature.Rank),
        (creature.RankAbilities ?? []).Aggregate(MonsterRankAbilities.None, (abilities, name) => abilities | ParseEnum<MonsterRankAbilities>(name)));

    private static NaturalGear ParseNaturalGear(NaturalGearDto gear) => gear.Kind switch
    {
        "Weapon" => new NaturalWeapon(ParseEnum<WeaponSize>(gear.Size), ParseEnum<WeaponDamageCategory>(gear.DamageCategory),
            ParseElement(gear.Element)),
        "Armor" => new NaturalArmor(ParseEnum<ArmorCategory>(gear.Category)),
        "Shield" => new NaturalShield(string.IsNullOrWhiteSpace(gear.Size) ? null : ParseEnum<ShieldSize>(gear.Size)),
        "None" => new NaturalPiece(),
        _ => throw new InvalidOperationException($"Unknown natural gear kind: {gear.Kind}.")
    };

    private static ItemDrop CreateAnimaStone(string ownerName, AnimaStoneDto stone)
    {
        var learning = new AnimaStoneLearning(stone.PowerId, stone.RequiredQuantity);
        var item = new ItemTemplate(stone.ItemId, $"{ownerName} Anima Stone", 1, 0, ItemUses.Consumable,
            animaStone: learning);
        return new ItemDrop(item, stone.Chance);
    }

    /// <summary>A monster's strategy, and an encounter slot's override of it, can only use powers the monster has learned.</summary>
    private static void ValidateMonsterPowers(IReadOnlyList<CreatureDefinition> creatures, IReadOnlyList<EncounterTemplate> encounters,
        PowerCatalog powers)
    {
        var knowledge = new Dictionary<string, CombatKnowledge>(StringComparer.OrdinalIgnoreCase);
        foreach (var creature in creatures)
        {
            var learned = new CombatKnowledge();
            foreach (var powerId in creature.PowerIds ?? [])
            {
                if (!powers.CanMonsterUse(powerId, creature.Id, creature.Race))
                    throw new InvalidOperationException($"Creature {creature.Name} has an unknown or unavailable power: {powerId}.");
                learned.LearnPower(powerId);
            }

            ValidateOnePassivePerCategory(creature.Name, learned, powers);
            if (creature.AnimaStone?.Item.AnimaStone is { } stone
                && (!learned.KnowsPower(stone.PowerId) || powers.Find(stone.PowerId)?.Owner is { Kind: PowerOwnerKind.Race }))
                throw new InvalidOperationException($"Creature {creature.Name} must use its own Anima Stone for a learned shared or monster power: {stone.PowerId}.");

            ValidateStrategyPowers(creature.Name, creature.Strategy, learned, powers);
            knowledge[ContentKey.Of(creature.Id, creature.Name)] = learned;
        }

        foreach (var monster in encounters.SelectMany(encounter => encounter.Monsters))
        {
            var key = monster.CreatureId ?? monster.CreatureName;
            if (knowledge.TryGetValue(key, out var learned))
                ValidateStrategyPowers(monster.CreatureName, monster.Strategy, learned, powers);
        }
    }

    /// <summary>A monster cannot choose between passive powers, so it cannot have two of the same category.</summary>
    private static void ValidateOnePassivePerCategory(string creature, CombatKnowledge learned, PowerCatalog powers)
    {
        var repeated = learned.PowerIds.Select(powers.Find).OfType<PowerDefinition>().Where(power => power.IsPassive)
            .GroupBy(power => power.PassiveCategory).FirstOrDefault(category => category.Count() > 1);
        if (repeated is not null)
            throw new InvalidOperationException($"Creature {creature} has more than one passive power of the category {repeated.Key}.");
    }

    private static void ValidateStrategyPowers(string creature, IEnumerable<CombatStrategyRule>? strategy, CombatKnowledge learned,
        PowerCatalog powers)
    {
        foreach (var rule in strategy ?? [])
        {
            if (!learned.KnowsPower(rule, powers))
                throw new InvalidOperationException($"Creature {creature} uses a power it has not learned: {rule.PowerId ?? rule.Power.ToString()}.");
            if (!powers.Get(rule.Power, rule.PowerId).AllowedTargets.Contains(rule.Target))
                throw new InvalidOperationException($"Creature {creature} aims {rule.PowerId ?? rule.Power.ToString()} at a target it does not allow.");
            if (!powers.SupportsValue(rule.Value))
                throw new InvalidOperationException($"Creature {creature} has a strategy value for an unknown power: {rule.Value!.Key}.");
        }
    }

    /// <summary>
    /// The encounters one owner (a region, a place or a terrain) carries. The chances are keyed by encounter id and
    /// must be consistent with the encounters of the same owner.
    /// </summary>
    private static IReadOnlyList<EncounterTemplate> ReadEncounters(
        IEnumerable<EncounterDto>? records, IReadOnlyDictionary<string, double>? chances,
        IReadOnlyDictionary<string, string> creatureNames, string owner)
    {
        var encounters = (records ?? []).Select(record => string.IsNullOrWhiteSpace(record.Id)
                ? throw new InvalidOperationException($"{owner} has an encounter without an id.")
                : new EncounterTemplate(record.Id, record.Name,
                    record.Monsters.ConvertAll(monster => CreateEncounterMonster(monster, creatureNames))))
            .ToArray();
        try
        {
            EncounterWeights.Resolve(encounters, chances);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException($"{owner}: {exception.Message}", exception);
        }

        return encounters;
    }

    /// <summary>
    /// The levels of a place. A place written before levels existed keeps its encounters as its only level. Once a place has
    /// a boss or more than one level, every level needs encounters, and only the last level can lack a boss.
    /// </summary>
    private static IReadOnlyList<PlaceLevel> ReadPlaceLevels(PlaceDto place, IReadOnlyDictionary<string, string> creatureNames, ItemCatalog items)
    {
        if (place.Levels is not null && (place.Encounters is not null || place.EncounterChances is not null))
        {
            throw new InvalidOperationException($"Place {place.Name} has encounters outside its levels.");
        }

        var records = place.Levels ?? [new PlaceLevelDto { Encounters = place.Encounters, EncounterChances = place.EncounterChances }];
        var levels = records.Select((record, index) =>
            ReadPlaceLevel(record, creatureNames, items, $"Place {place.Name}, level {index + 1}")).ToArray();
        if (levels.Length == 1 && levels[0].Boss is null)
        {
            return levels;
        }

        for (var index = 0; index < levels.Length; index++)
        {
            if (levels[index].Encounters.Count == 0)
            {
                throw new InvalidOperationException($"Place {place.Name}, level {index + 1} needs at least one encounter.");
            }
            if (levels[index].Boss is null && index < levels.Length - 1)
            {
                throw new InvalidOperationException($"Place {place.Name}, level {index + 1} needs a boss to reach level {index + 2}.");
            }
        }

        return levels;
    }

    private static PlaceLevel ReadPlaceLevel(PlaceLevelDto? record, IReadOnlyDictionary<string, string> creatureNames, ItemCatalog items,
        string owner)
    {
        if (record is null || record.LevelModifier < 0)
        {
            throw new InvalidOperationException($"{owner} needs a level modifier of 0 or more.");
        }

        var boss = record.Boss is null ? null : ReadEncounters([record.Boss], null, creatureNames, $"{owner} boss")[0];
        var loot = (record.Loot ?? []).ConvertAll(drop => drop is not null && items.TryGet(drop.Item, out var item) && item.AnimaStone is null
            ? new ItemDrop(item, drop.Chance, drop.Quantity)
            : throw new InvalidOperationException($"{owner} has loot with an unknown item {drop?.Item}."));
        return new PlaceLevel(ReadEncounters(record.Encounters, record.EncounterChances, creatureNames, owner),
            record.LevelModifier, boss, loot)
        {
            EncounterChances = record.EncounterChances
        };
    }

    /// <summary>Every encounter a place level holds, its boss included.</summary>
    private static IEnumerable<EncounterTemplate> PlaceLevelEncounters(PlaceLevel level) =>
        level.Boss is null ? level.Encounters : level.Encounters.Append(level.Boss);

    private static CreatureTemplate CreateEncounterMonster(EncounterMonsterDto monster, IReadOnlyDictionary<string, string> namesById)
    {
        if (monster.Strategy?.Any(rule => rule is null || !rule.IsValid()) == true)
        {
            throw new InvalidOperationException($"Monster {monster.CreatureName} has an invalid encounter strategy.");
        }
        var name = monster.CreatureId is not null && namesById.TryGetValue(monster.CreatureId, out var resolved) ? resolved : monster.CreatureName;
        return new CreatureTemplate(name, monster.Strategy?.ToArray(), monster.CreatureId);
    }

    private static IReadOnlyList<RegionDefinition> LoadRegions(string path, IReadOnlyDictionary<string, string> creatureNames)
    {
        var regions = ReadJson<List<RegionDto>>(path);
        return regions.ConvertAll(region => new RegionDefinition(
            new Vector2I(region.AtlasX, region.AtlasY),
            region.Id,
            region.Name,
            region.EncounterProbabilityModifier,
            ReadEncounters(region.Encounters, region.EncounterChances, creatureNames, $"Region {region.Name}"),
            region.EncounterChances,
            GodotColorParser.ParseHex(region.Color),
            new TamableAnimals(region.TamableCreatures ?? [], region.TamableChances)));
    }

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

    private static IReadOnlyList<TileEncounterDefinition> LoadTileEncounters(string path, IReadOnlyDictionary<string, string> creatureNames)
    {
        if (!FileAccess.FileExists(path))
        {
            return [];
        }

        var positions = new HashSet<TilePosition>();
        return ReadJson<List<TileEncountersDto>>(path).ConvertAll(entry =>
        {
            var position = new TilePosition(entry.X, entry.Y);
            if (!positions.Add(position))
            {
                throw new InvalidOperationException($"Tile {position} has more than one encounter list.");
            }

            var encounters = ReadEncounters(entry.Encounters, entry.EncounterChances, creatureNames, $"Tile {position}");
            if (encounters.Count > 0 && entry.Chance is not (> 0 and <= 100))
            {
                throw new InvalidOperationException($"Tile {position} needs an encounter chance between 0 and 100.");
            }

            return new TileEncounterDefinition(position, entry.Chance ?? 0, encounters, entry.EncounterChances);
        });
    }

    private static IReadOnlyList<PlaceDefinition> LoadPlaces(
        string path, RuntimeMaterialCatalog materials, IReadOnlyDictionary<string, string> creatureNames,
        PowerCatalog powers, CombatValueCatalog combatValues, ItemCatalog items)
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
        var tavernIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var places = new List<PlaceDefinition>(entries.Count);
        foreach (var entry in entries)
        {
            if (entry is null || string.IsNullOrWhiteSpace(entry.Id) || string.IsNullOrWhiteSpace(entry.Name))
            {
                throw new InvalidOperationException("Every place must have an id and a name.");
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

            var masters = entry.Masters?.ConvertAll(master =>
            {
                if (master is null)
                {
                    throw new InvalidOperationException($"Place {entry.Id} has an empty master entry.");
                }
                master = master with { Name = ServiceName(master.Name, "Master") };
                master.Validate(powers, combatValues);
                if (!masterIds.Add(master.Id))
                {
                    throw new InvalidOperationException($"Duplicate master id: {master.Id}.");
                }
                return master;
            });

            var merchants = ReadPlaceServices(entry.Merchants, entry.Id, "merchant", merchantIds,
                merchant => merchant with { Name = ServiceName(merchant.Name, "Merchant") });
            var churches = ReadPlaceServices(entry.Churches, entry.Id, "church", churchIds,
                church => church with { Name = ServiceName(church.Name, "Church") });
            var taverns = ReadPlaceServices(entry.Taverns, entry.Id, "tavern", tavernIds,
                tavern => tavern with { Name = ServiceName(tavern.Name, "Tavern") });
            var workshops = ReadWorkshops(entry.Forges, Workshop.Forge, entry.Id, workshopIds)
                .Concat(ReadWorkshops(entry.Tanneries, Workshop.Tannery, entry.Id, workshopIds))
                .Concat(ReadWorkshops(entry.Sawmills, Workshop.Sawmill, entry.Id, workshopIds))
                .Concat(ReadWorkshops(entry.Jewelers, Workshop.Jeweler, entry.Id, workshopIds))
                .Concat(ReadWorkshops(entry.Tailors, Workshop.Tailor, entry.Id, workshopIds))
                .Concat(ReadWorkshops(entry.Apothecaries, Workshop.Apothecary, entry.Id, workshopIds))
                .ToArray();

            var place = new PlaceDefinition(
                entry.Id, entry.Name, position,
                Levels: ReadPlaceLevels(entry, creatureNames, items),
                IsSafe: entry.IsSafe, IsStart: entry.IsStart,
                Masters: masters?.ToArray(),
                Merchants: merchants, Churches: churches, Workshops: workshops, Taverns: taverns,
                Sprite: entry.Sprite, SellsHousePermits: entry.SellsHousePermits);
            places.Add(place);
        }

        if (places.Count(place => place.IsStart) > 1)
        {
            throw new InvalidOperationException("Only one place can be the starting place.");
        }

        MasterRules.ValidateDistinctPowers(places.SelectMany(place => place.Masters ?? []));
        ValidateGossip(places, ids);

        return places.AsReadOnly();
    }

    private static void ValidateGossip(IEnumerable<PlaceDefinition> places, HashSet<string> knownPlaceIds)
    {
        var gossipIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tavern in places.SelectMany(place => place.Taverns ?? []))
        {
            foreach (var gossip in tavern.Gossips ?? [])
            {
                if (gossip is null || string.IsNullOrWhiteSpace(gossip.Id) || string.IsNullOrWhiteSpace(gossip.Text)
                    || gossip.RequiredProgress <= 0 || !gossipIds.Add(gossip.Id))
                {
                    throw new InvalidOperationException($"Tavern {tavern.Id} has an invalid or duplicate gossip.");
                }

                var placeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var placeId in gossip.PlaceIds ?? [])
                {
                    if (!knownPlaceIds.Contains(placeId) || !placeIds.Add(placeId))
                    {
                        throw new InvalidOperationException($"Gossip {gossip.Id} references an unknown or duplicate place '{placeId}'.");
                    }
                }
            }
        }
    }

    private static IEnumerable<WorkshopDefinition> ReadWorkshops(List<PlaceServiceDto?>? entries, Workshop kind, string placeId,
        HashSet<string> knownIds) =>
        ReadPlaceServices(entries, placeId, kind.ToString().ToLowerInvariant(), knownIds,
            entry => new WorkshopDefinition(entry.Id, ServiceName(entry.Name, kind.ToString()), kind)) ?? [];

    private sealed record PlaceServiceDto(string Id, string Name) : IPlaceService;

    private static string ServiceName(string? name, string defaultName) =>
        string.IsNullOrWhiteSpace(name) ? defaultName : name;

    private static IReadOnlyList<TService>? ReadPlaceServices<T, TService>(
        List<T?>? entries, string placeId, string serviceType, HashSet<string> knownIds, Func<T, TService> toService)
        where T : class, IPlaceService
    {
        if (entries is null)
        {
            return null;
        }

        var services = new List<TService>(entries.Count);
        foreach (var entry in entries)
        {
            if (entry is null || string.IsNullOrWhiteSpace(entry.Id))
            {
                throw new InvalidOperationException($"Place {placeId} has an invalid {serviceType}.");
            }
            if (!knownIds.Add(entry.Id))
            {
                throw new InvalidOperationException($"Duplicate {serviceType} id: {entry.Id}.");
            }
            services.Add(toService(entry));
        }

        return services.AsReadOnly();
    }

    private static IReadOnlyList<TerrainTileDefinition> LoadTerrainTiles(string path, IReadOnlyDictionary<string, string> creatureNames)
    {
        var terrainTiles = ReadJson<List<TerrainTileDto>>(path);
        return terrainTiles.ConvertAll(tile =>
        {
            var terrainEncounters = ReadEncounters(tile.Encounters, tile.EncounterChances, creatureNames, $"Terrain {tile.Type}");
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
                tile.AllowsProspecting,
                tile.TamableCreatures,
                tile.TamableChances),
            GodotColorParser.ParseHex(tile.Color),
            tile.SourceId,
            terrainEncounters, tile.EncounterChances, tile.Sprites ?? []);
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
        public Dictionary<string, double>? EncounterChances { get; set; }
        public bool IsSafe { get; set; }
        public bool IsStart { get; set; }
        public bool SellsHousePermits { get; set; }
        public string? Id { get; set; }
        public string? Name { get; set; }
        public SpriteDefinition? Sprite { get; set; }
        public required int X { get; set; }
        public required int Y { get; set; }
        public List<EncounterDto>? Encounters { get; set; }
        public List<PlaceLevelDto?>? Levels { get; set; }
        public List<MasterDefinition?>? Masters { get; set; }
        public List<MerchantDefinition?>? Merchants { get; set; }
        public List<ChurchDefinition?>? Churches { get; set; }
        public List<TavernDefinition?>? Taverns { get; set; }
        public List<PlaceServiceDto?>? Forges { get; set; }
        public List<PlaceServiceDto?>? Tanneries { get; set; }
        public List<PlaceServiceDto?>? Sawmills { get; set; }
        public List<PlaceServiceDto?>? Jewelers { get; set; }
        public List<PlaceServiceDto?>? Tailors { get; set; }
        public List<PlaceServiceDto?>? Apothecaries { get; set; }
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
        public CombatStrategyConfig CombatStrategy { get; set; } = CombatStrategyConfig.Default;
        public TrainingConfig Training { get; set; } = TrainingConfig.Default;
        public BestiaryConfig Bestiary { get; set; } = BestiaryConfig.Default;
        public CraftingConfig Crafting { get; set; } = CraftingConfig.Default;
        public MaterialProcessingConfig Smelting { get; set; } = MaterialProcessingConfig.DefaultSmelting;
        public MaterialProcessingConfig Tanning { get; set; } = MaterialProcessingConfig.DefaultTanning;
        public MaterialProcessingConfig Sawing { get; set; } = MaterialProcessingConfig.DefaultSawing;
        public MaterialProcessingConfig BandageCrafting { get; set; } = MaterialProcessingConfig.DefaultBandageCrafting;
        public AlchemyConfig Alchemy { get; set; } = AlchemyConfig.Default;
        public CarryingConfig Carrying { get; set; } = CarryingConfig.Default;
        public SellingConfigDto Selling { get; set; } = new();
        public CurrencyConfig Currency { get; set; } = CurrencyConfig.Default;
        public CharacterCreationConfig CharacterCreation { get; set; } = CharacterCreationConfig.Default;
        public RecoveryConfig Recovery { get; set; } = RecoveryConfig.Default;
        public SpiritPointsConfig SpiritPoints { get; set; } = SpiritPointsConfig.Default;
        public ItemLevelBonusConfig ItemLevelBonuses { get; set; } = ItemLevelBonusConfig.Default;
        public AttackSpeedConfig AttackSpeed { get; set; } = AttackSpeedConfig.Default;
        public CastingSpeedConfig CastingSpeed { get; set; } = CastingSpeedConfig.Default;
        public PowerDelayConfig PowerDelay { get; set; } = PowerDelayConfig.Default;
        public MonsterMagicLevelConfig MonsterMagicLevels { get; set; } = MonsterMagicLevelConfig.Default;
        public EncounterTuningConfig EncounterTuning { get; set; } = EncounterTuningConfig.Default;
        public PlaceLevelConfig PlaceLevels { get; set; } = PlaceLevelConfig.Default;
        public AnimalConfig Animals { get; set; } = AnimalConfig.Default;
        public GossipConfig Gossip { get; set; } = GossipConfig.Default;
        public HouseConfig Houses { get; set; } = HouseConfig.Default;
        public CreatureLevelConfig CreatureLevel { get; set; } = CreatureLevelConfig.Default;
        public double GroundLootLifetimeSeconds { get; set; } = LootGround.LifetimeSeconds;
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
        public string Kind { get; set; } = nameof(EquipmentKind.Other);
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
        public SkillTestProfile GatheringAndCrafting { get; set; } = SkillTestConfig.Default.GatheringAndCrafting;
        public StatGainConfig StatGain { get; set; } = StatGainConfig.Default;
        public Dictionary<string, string>? Attributes { get; set; }

        public SkillTestConfig ToConfig()
        {
            var attributes = Attributes is null
                ? new Dictionary<SkillType, AttributeType>(SkillTestConfig.Default.Attributes)
                : Attributes.ToDictionary(entry => ParseEnum<SkillType>(entry.Key), entry => ParseEnum<AttributeType>(entry.Value));
            attributes.TryAdd(SkillType.Persuasion, SkillTestConfig.Default.GetAttribute(SkillType.Persuasion));
            return new SkillTestConfig(BaseDifficulty, DifficultyPerLevel, attributes, GatheringAndCrafting) { StatGain = StatGain };
        }
    }

    private sealed class CollectionConfigDto
    {
        public float MiningActionTime { get; set; }
        public float WoodcuttingActionTime { get; set; }
        public float HuntingActionTime { get; set; }
        public float FishingActionTime { get; set; }
        public float HerbGatheringActionTime { get; set; }
        public float ProspectingActionTime { get; set; }
        public float StableActionTime { get; set; } = 15;
        public float ProgressionReferenceTime { get; set; }
        public List<List<int>> LevelChances { get; set; } = [];
        public int RareChance { get; set; }
        public GatheringBonusConfig? HuntingBonus { get; set; }
        public GatheringBonusConfig? HerbGatheringBonus { get; set; }
    }

    private sealed class TravelConfigDto
    {
        public float ActionTime { get; set; }
        public float MovementSpeed { get; set; } = 1;
    }

    private sealed class CombatConfigDto
    {
        public RollRangeDto HitRollRange { get; set; } = new();
        public int DefenseBase { get; set; }
        public float BaseCriticalMultiplier { get; set; }
        public TargetingConfigDto Targeting { get; set; } = new();
        public PowerTestConfig PowerTests { get; set; } = PowerTestConfig.Default;
        public float ChannelingProgressLossPercent { get; set; } = 20;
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
        public string? Element { get; set; }
        public bool TwoHanded { get; set; }
    }

    private sealed class EquipmentDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Slot { get; set; } = string.Empty;
        public string Kind { get; set; } = nameof(EquipmentKind.Other);
        public string Category { get; set; } = string.Empty;
        public string Size { get; set; } = string.Empty;
        public float Weight { get; set; }
    }

    private sealed class MaterialDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Level { get; set; }
        public float Weight { get; set; }
        public MaterialKind? Kind { get; set; }
        public bool Rare { get; set; }
        public List<string>? Terrains { get; set; }
        public string? Potion { get; set; }
        public string? Elixir { get; set; }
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
        public SpriteDefinition? Sprite { get; set; }
        public Dictionary<string, float>? AttributeBonuses { get; set; }
        public Dictionary<string, float>? SkillBonuses { get; set; }
        public Dictionary<string, float>? PropertyBonuses { get; set; }
        public List<EffectSourceDto>? InnateEffects { get; set; }
        public List<DamageReactionDto>? DamageReactions { get; set; }
        public Dictionary<string, List<string>>? EquipmentPools { get; set; }
        public List<DropDto>? Drops { get; set; }
        public Dictionary<string, NaturalGearDto>? NaturalGear { get; set; }
        public string? Rank { get; set; }
        public List<string>? RankAbilities { get; set; }
        public bool Tamable { get; set; }
        public float? MountSpeedPercent { get; set; }
        public List<string>? StableMaterials { get; set; }
        public List<ExtraWeaponDto>? ExtraWeapons { get; set; }
        public List<CombatStrategyRule>? Strategy { get; set; }
        public List<string>? PowerIds { get; set; }
        public List<JsonElement>? ExclusivePowers { get; set; }
        public AnimaStoneDto? AnimaStone { get; set; }
    }

    private sealed class AnimaStoneDto
    {
        public string ItemId { get; set; } = string.Empty;
        public string PowerId { get; set; } = string.Empty;
        public double Chance { get; set; }
        public int RequiredQuantity { get; set; }
    }

    /// <summary>An extra weapon of a Superior or Elite: main-hand weapon ids to draw from, or a natural weapon.</summary>
    private sealed class ExtraWeaponDto
    {
        public List<string>? Weapons { get; set; }
        public NaturalGearDto? Natural { get; set; }
    }

    private sealed class NaturalGearDto
    {
        public string Kind { get; set; } = string.Empty;
        public string Size { get; set; } = string.Empty;
        public string DamageCategory { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string? Element { get; set; }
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
        public long BasePrice { get; set; }
        public bool Ingredient { get; set; }
        public bool Sellable { get; set; }
        public bool Consumable { get; set; }
        public string? Effect { get; set; }
        public float EffectSeconds { get; set; }
        public bool Elixir { get; set; }
        public int RestoresLife { get; set; }
        public int RestoresSpiritPoints { get; set; }
        public MaterialKind? CraftingMaterialKind { get; set; }
        public int CraftingMaterialQuantity { get; set; } = 1;
        public ShelterCoverage? ShelterCoverage { get; set; }
        public int ShelterReductionAtLevel1 { get; set; }
        public int ShelterReductionAtTopLevel { get; set; }
        public string? FurnitureEffect { get; set; }
        public float FurnitureSeconds { get; set; }
    }

    private sealed class MonsterArchetypeDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public Dictionary<string, float>? SkillBonuses { get; set; }
        public Dictionary<string, float>? PropertyBonuses { get; set; }
    }

    private sealed class HouseTypeDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int TotalPerPart { get; set; }
        public int MinimumMaterialLevel { get; set; } = 1;
        public List<string> Parts { get; set; } = [];
        public float StorageWeight { get; set; }
        public int Workstations { get; set; }
        public bool AllowsPlants { get; set; }
        public bool RaisesAnimals { get; set; }
        public int KeptAnimals { get; set; }
        public SpriteDefinition? Sprite { get; set; }
        public long? PermitPrice { get; set; }
        public int FurnitureSlots { get; set; }
        public int GardenPlots { get; set; }
    }

    private sealed class RaceDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool IsHeroRace { get; set; }
        public Dictionary<string, float>? AttributeBonuses { get; set; }
        public Dictionary<string, float>? PropertyBonuses { get; set; }
        public List<EffectSourceDto>? InnateEffects { get; set; }
        public List<DamageReactionDto>? DamageReactions { get; set; }
        public List<JsonElement>? ExclusivePowers { get; set; }
        public AnimaStoneDto? AnimaStone { get; set; }
    }

    private sealed class PlaceLevelDto
    {
        public int LevelModifier { get; set; }
        public List<EncounterDto>? Encounters { get; set; }
        public Dictionary<string, double>? EncounterChances { get; set; }
        public EncounterDto? Boss { get; set; }
        public List<DropDto?>? Loot { get; set; }
    }

    private sealed class EncounterDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public List<EncounterMonsterDto> Monsters { get; set; } = new();
    }

    private sealed class TileEncountersDto
    {
        public int X { get; set; }
        public int Y { get; set; }
        public double? Chance { get; set; }
        public List<EncounterDto>? Encounters { get; set; }
        public Dictionary<string, double>? EncounterChances { get; set; }
    }

    private sealed class RegionDto
    {
        public int AtlasX { get; set; }
        public int AtlasY { get; set; }
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public float EncounterProbabilityModifier { get; set; }
        public List<EncounterDto>? Encounters { get; set; }
        public Dictionary<string, double>? EncounterChances { get; set; }
        public string Color { get; set; } = "#FFFFFF";
        public List<string>? TamableCreatures { get; set; }
        public Dictionary<string, double>? TamableChances { get; set; }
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
        public List<CombatStrategyRule>? Strategy { get; set; }
    }

    private sealed class TerrainTileDto
    {
        public Dictionary<string, double>? EncounterChances { get; set; }
        public List<EncounterDto>? Encounters { get; set; }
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
        public List<string>? TamableCreatures { get; set; }
        public Dictionary<string, double>? TamableChances { get; set; }
        public bool IsPlace { get; set; }
        public string Color { get; set; } = "#FFFFFF";
        public List<SpriteDefinition>? Sprites { get; set; }
    }
}
