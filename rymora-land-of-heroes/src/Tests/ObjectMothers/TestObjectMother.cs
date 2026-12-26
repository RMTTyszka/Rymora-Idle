using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.Core.Tests.ObjectMothers;

internal static class TestObjectMother
{
    /// <summary>
    /// Skills no combat or gathering check of the tests reads. A test creature of level N has 10 x N - 5 points in each of
    /// them and 5 in everything else, which the default creature level rule reads as level N, so its level changes no roll.
    /// </summary>
    private static readonly SkillType[] LevelSkills =
    [
        SkillType.Alchemy, SkillType.Blacksmithing, SkillType.Carpentery, SkillType.Leatherworking, SkillType.Tailoring,
        SkillType.Tinkering, SkillType.Lore, SkillType.Mercantilism, SkillType.SpiritSpeaking, SkillType.Stealth
    ];

    public static Creature CreateCreature(string name, LifeConfig? lifeConfig = null, int level = 1, string? archetypeId = null,
        IReadOnlyDictionary<PropertyType, float>? innateBonuses = null, CreatureTraits? traits = null, Race? race = null,
        MonsterRankProfile? rank = null, string? templateId = null, bool agilitySpeedsWeapons = true)
    {
        var progression = new ProgressionConfig(5, 5, 5, 5);
        var attributes = StatBlock<AttributeType>.Create(progression.InitialAttributePoints, progression.AttributeValueDivisor);
        var skills = StatBlock<SkillType>.Create(progression.InitialSkillPoints, progression.SkillValueDivisor);
        foreach (var skill in LevelSkills)
        {
            skills[skill].AddPoints(10 * (level - 1));
        }
        var properties = StatBlock<PropertyType>.Create(0, 1);
        var equipment = new Equipment
        {
            MainHand = CreateWeapon("Training Sword", attackSpeed: 1)
        };

        return new Creature(name, attributes, skills, properties, equipment, lifeConfig ?? new LifeConfig(100, 10), archetypeId: archetypeId,
            itemBonuses: agilitySpeedsWeapons ? null : WithoutAgilitySpeed,
            innateBonuses: innateBonuses, traits: traits, race: race, rank: rank, templateId: templateId);
    }

    /// <summary>
    /// The item rules of a creature whose Agility speeds no weapon up, so cooldown checks count only what they set. Agility
    /// itself can no longer be taken to 0: no creature's attribute reads below 1.
    /// </summary>
    private static readonly ItemLevelBonusRules WithoutAgilitySpeed =
        new(ItemLevelBonusConfig.Default, AttackSpeedConfig.Default with { PointsPerAgilityLevel = 0 });

    /// <summary>Takes the trained Agility away, down to the minimum every creature keeps.</summary>
    public static Creature WithoutAgility(this Creature creature)
    {
        creature.Attributes[AttributeType.Agility].AddPoints(-creature.Attributes[AttributeType.Agility].BasePoints);
        return creature;
    }

    /// <summary>Teaches every power of the catalog, every condition and every life value.</summary>
    public static void TeachAllCombatKnowledge(Creature creature, PowerCatalog? powers = null)
    {
        creature.Knowledge.LearnAll(new CombatKnowledgeData(
            (powers ?? PowerCatalog.Default).All.Select(power => power.Id).ToArray(),
            Enum.GetValues<CombatRuleCondition>(),
            Enumerable.Range(0, 101).Select(CombatRuleValue.Life).ToArray()));
    }

    /// <summary>A light cutting weapon with its own numbers, so combat checks do not depend on the size table.</summary>
    public static WeaponInstance CreateWeapon(string name, float attackSpeed, float baseDamage = 1)
    {
        return new WeaponInstance(name, Level: 1, Size: WeaponSize.Light, DamageCategory: WeaponDamageCategory.Cutting)
        {
            Stats = new WeaponStats(attackSpeed, baseDamage, DamageMultiplier: 1, HitModifier: 0, Penetration: 0, CounterPotential: 0)
        };
    }

    /// <summary>Gives a damaging or effect power the test and resistance the game's Goblin Punch uses.</summary>
    public static PowerDefinition WithTest(this PowerDefinition power, SkillType skill = SkillType.Wrestling,
        AttributeType attribute = AttributeType.Strength, SkillType resistance = SkillType.Military) =>
        power with
        {
            TestSkill = skill, TestAttribute = attribute, Resistance = resistance,
            DamageType = power.Behavior.DealsDamage() ? power.DamageType ?? DamageType.Smashing : power.DamageType
        };

    /// <summary>Makes the creature win every power test against creatures that have not trained.</summary>
    public static void MakePowersUnresistible(Creature creature) => creature.Properties[PropertyType.SpecialHit].AddPoints(1000);

    public static WeaponInstance WithAttackSpeed(this WeaponInstance weapon, float attackSpeed) =>
        weapon with { Stats = weapon.Stats with { AttackSpeed = attackSpeed } };

    public static Creature CreateMonster(CreatureTemplate template)
    {
        return CreateCreature(template.CreatureName, new LifeConfig(1, 0));
    }

    public static Creature CreateMonster(CreatureTemplate template, int level) => CreateMonster(template);

    /// <summary>A creature of <paramref name="level"/> that keeps the id of its template, as the content catalog makes them.</summary>
    public static Creature CreateLeveledMonster(CreatureTemplate template, int level) =>
        CreateCreature(template.CreatureName, new LifeConfig(10, 0), level, templateId: template.CreatureId);

    /// <summary>Skill tests without difficulty: every collection and every other test passes.</summary>
    public static SkillTestConfig EffortlessSkillTests { get; } = SkillTestConfig.Default with
    {
        BaseDifficulty = 0,
        DifficultyPerLevel = 0,
        GatheringAndCrafting = SkillTestConfig.Default.GatheringAndCrafting with { BaseDifficulty = 0, DifficultyPerLevel = 0 }
    };

    public static GameConfig CreateGameConfig(
        float encounterProbability = 0,
        float encounterRampPerSecond = 0,
        float encounterRampMaxBonus = 0)
    {
        return new GameConfig(
            EncounterProbability: encounterProbability,
            EncounterInterval: 1,
            EncounterPolicy: new EncounterPolicy(EncounterModifierMode.None),
            EncounterRampPerSecond: encounterRampPerSecond,
            EncounterRampMaxBonus: encounterRampMaxBonus,
            CorpseDecayTime: 60,
            Progression: new ProgressionConfig(5, 5, 5, 5),
            Life: new LifeConfig(100, 10),
            Collection: new CollectionConfig(
                MiningActionTime: 1,
                WoodcuttingActionTime: 1,
                HuntingActionTime: 1,
                FishingActionTime: 1,
                HerbGatheringActionTime: 1,
                ProspectingActionTime: 1,
                ProgressionReferenceTime: 1),
            Travel: new TravelConfig(ActionTime: 1),
            Combat: new CombatConfig(
                HitRollRange: new RollRange(1, 1),
                DefenseBase: 0,
                BaseCriticalMultiplier: 1.5f,
                Targeting: new TargetingConfig(LowLifeWeight: 100, ThreatWeight: 1))
            {
                PowerDelay = NoPowerDelay
            },
            Save: new SaveConfig(AutoSaveIntervalSeconds: 30))
        {
            SkillTests = EffortlessSkillTests
        };
    }

    /// <summary>The power delay of the shared test config: none, so a test that casts a power does not wait for it. Tests of the delay use <see cref="PowerDelayConfig.Default"/>.</summary>
    public static PowerDelayConfig NoPowerDelay { get; } = new(BaseSeconds: 0, MinimumSeconds: 0, NoReductionTotal: 50, FullReductionTotal: 250);

    public static WorldState CreateWorld(
        IRandomSource random,
        IReadOnlyCollection<TilePosition>? wallPositions = null,
        IReadOnlyCollection<TilePosition>? minePositions = null,
        IReadOnlyCollection<TilePosition>? forestPositions = null,
        float regionEncounterModifier = 0,
        float zoneEncounterModifier = 0,
        float forestMoveSpeed = 100,
        IReadOnlyList<EncounterTemplate>? encounters = null,
        IReadOnlyCollection<TilePosition>? huntingPositions = null,
        IReadOnlyDictionary<PartyActionType, HazardMaterials>? hazardMaterials = null,
        IReadOnlyCollection<TilePosition>? fishingPositions = null,
        IReadOnlyCollection<TilePosition>? prospectingPositions = null)
    {
        var prospectingSet = prospectingPositions?.ToHashSet() ?? new HashSet<TilePosition>();
        var huntingSet = huntingPositions?.ToHashSet() ?? new HashSet<TilePosition>();
        var fishingSet = fishingPositions?.ToHashSet() ?? new HashSet<TilePosition>();
        var wallSet = wallPositions?.ToHashSet() ?? new HashSet<TilePosition>();
        var mineSet = minePositions?.ToHashSet() ?? new HashSet<TilePosition>();
        var forestSet = forestPositions?.ToHashSet() ?? new HashSet<TilePosition>();
        encounters ??= new[]
        {
            new EncounterTemplate(
                "plain-encounter",
                "Plain Encounter",
                new[] { new CreatureTemplate("Goblin") })
        };
        var wild = new RegionData(
            "wild",
            "Wild",
            EncounterProbabilityModifier: regionEncounterModifier,
            Encounters: encounters);
        var safe = new RegionData(
            "haven",
            "Haven",
            EncounterProbabilityModifier: 0,
            Encounters: []);
        var zone = new ZoneData("edge", "Edge", Level: 1, EncounterProbabilityModifier: zoneEncounterModifier);
        var tiles = new List<WorldTile>();

        for (var x = 0; x <= 3; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                var position = new TilePosition(x, y);
                var isWall = wallSet.Contains(position);
                var isMine = mineSet.Contains(position);
                var isForest = forestSet.Contains(position);
                var isSafe = position == new TilePosition(3, 0);
                var terrain = isWall
                    ? CreateTerrain(TerrainType.Wall, isWalkable: false, encounterModifier: 0, isPlace: false)
                    : CreateTerrain(
                        isSafe ? TerrainType.Building : isMine ? TerrainType.Mine : isForest ? TerrainType.Forest : TerrainType.Plain,
                        isWalkable: true,
                        encounterModifier: 15,
                        isPlace: isSafe,
                        allowsMining: isMine,
                        allowsWoodcutting: isForest,
                        allowsHunting: huntingSet.Contains(position),
                        allowsFishing: fishingSet.Contains(position),
                        allowsProspecting: prospectingSet.Contains(position));

                tiles.Add(new WorldTile(position, isForest ? terrain with { MoveSpeed = forestMoveSpeed } : terrain, isSafe ? safe : wild, zone)
                {
                    TerrainEncounters = encounters,
                    Place = isSafe ? CreateTown(position) : null
                });
            }
        }

        return new WorldState(tiles, random, hazardMaterials: hazardMaterials);
    }

    private static PlaceDefinition CreateTown(TilePosition position) => new(
        "town", "Town", position, IsSafe: true,
        Merchants: [new MerchantDefinition("merchant", "Merchant", BuysOre: true, BuysWood: true)],
        Churches: [new ChurchDefinition("church", "Church")]);

    private static TerrainData CreateTerrain(
        TerrainType type,
        bool isWalkable,
        int encounterModifier,
        bool isPlace,
        bool allowsMining = false,
        bool allowsWoodcutting = false,
        bool allowsHunting = false,
        bool allowsFishing = false,
        bool allowsProspecting = false)
    {
        return new TerrainData(
            type,
            isWalkable,
            MoveSpeed: 100,
            Quality: 1,
            EncounterRateModifier: encounterModifier,
            AllowsMining: allowsMining,
            AllowsWoodcutting: allowsWoodcutting,
            IsPlace: isPlace,
            AllowsHunting: allowsHunting,
            AllowsFishing: allowsFishing,
            AllowsProspecting: allowsProspecting);
    }
}
