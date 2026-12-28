# Data - Rymora Land of Heroes

Created: 2026-05-23
Business rules: `docs/rules/rpg-bible.md`
General architecture: `docs/architecture/overview.md`

---

## 1. Purpose

The **Data** domain covers save/load, game configuration and persistent progression.

---

## 2. Save

### 2.1 Format

JSON serialization. 1 save file per player in v1.

Current implementation:

- Core defines versioned DTOs in `src/Core/Data/SaveData.cs`.
- Core creates a snapshot with `SaveSnapshotBuilder` and restores it with `SaveRestorer`.
- Godot persists the JSON through `src/Godot/Data/JsonSaveStore.cs`.
- Default path: `user://saves/save-1.json` for the legacy map scene and `user://saves/heroes-v1.json` for the hero dashboard game.
- `JsonSaveStore.Exists()` tells the title screen whether there is something to continue (the main save or its backup); `Delete()` removes both when a new game replaces the save.
- An invalid save aborts the load with a clear error and doesn't overwrite the existing file.
- Core doesn't read files and doesn't know about JSON.

### 2.2 Save contents

```csharp
public sealed record SaveData(
    string SaveVersion,
    DateTimeOffset SavedAtUtc,
    float PlayTimeSeconds,
    string? SelectedPartyId,
    string CurrentScreen,
    IReadOnlyList<PartySaveData> Parties,
    IReadOnlyList<CombatSaveData> ActiveCombats);
```

Current schema version: `SaveData.CurrentVersion = "2"`. The bump happened because `PartySaveData` gained a new persisted field for the encounter state while traveling.

```csharp
public sealed record PartySaveData(
    string PartyId,
    TilePositionSaveData Position,
    bool IsInCombat,
    IReadOnlyList<CreatureSaveData> Members,
    IReadOnlyList<ItemSaveData> InventoryItems,
    ActionQueueSaveData ActionQueue,
    AutomationSaveData Automation,
    float TravelSecondsSinceEncounterReset = 0);
```

`TilePosition` serializes Core logical coordinates. The save doesn't write Godot types such as `Vector2I`.

`TravelSecondsSinceEncounterReset` persists the accumulated travel time used by the encounter time ramp. The value is validated as finite and non-negative on load.

The save also carries the game-wide `Bestiary` (`BestiaryEntry`: monster id, name, progress); saves without it load with an empty bestiary, and `SaveValidation` refuses repeated ids, blank ids or names and negative progress.

The current save covers parties, members, current/max life, stats, equipment, inventory, current queue, partial progress, pending actions, Macros, Program, Runner and active combats. Internal RNG, multiple slots and cloud save are outside v1.

A save holds only what happened (current life, points, progress, items, effects), never what a rule works out or what the content gives (Ramiro, 2026-12-15): no maximum life, no stat divisors, no race traits or bonuses. A hero's attributes save only their own points (initial plus trained or distributed, `StatInstance.BasePoints`); the race bonus is read from the current race on every query, so a changed race bonus reaches existing heroes. A creature saves references (`RaceId`, `TemplateId`, `ArchetypeId`) that are resolved against the current content on load; a monster of a saved combat reads its race, own traits and own bonuses from its template, and a hero reads its race from `RaceId`. A cast in progress saves the power and its target only (`CombatPowerCastSaveData`); the power definition is read from the current catalog every time, so an edited power applies to a cast already being prepared. Equipment is restored through `EquipmentResolver`: a saved weapon, chest armor or slotted piece is identified by its id, level and material, and the template (name, size, damage category, slot, kind, stats) and the weight the material gives are read from the current content, so a renamed or rebalanced piece and a changed material weight apply to saved heroes and monsters. Items, carried or on the ground, go through `ItemResolver`: their name, kind, uses and weight are read from the current material or item catalog, and a crafted item (its id names the recipe and the material) reads what the same crafting gives today. Only an item or piece whose template left the content keeps what was saved. Old saves that still carry `MaxLife`, `MaxLifeBonus`, `VitalityLifeMultiplier` or `ValueDivisor` load fine: the fields are ignored.

Names come from the content on load: materials, worn equipment and crafted equipment in inventories are looked up by id, so renaming content (such as the English translation) updates the names in existing saves.

### 2.3 When to save

- Automatic: every N seconds (configurable).
- Manual: postponed.
- When closing the game.

---

## 3. Config

### 3.1 Game config (global, not saved per player)

```csharp
public sealed record GameConfig
{
    public float EncounterProbability; // base encounter chance
    public float EncounterInterval; // time between encounter checks
    public EncounterPolicy EncounterPolicy; // applies the terrain modifier without hardcoding it in World
    public float EncounterRampPerSecond; // linear bonus per second traveled since the last reset
    public float EncounterRampMaxBonus; // cap of the accumulated time bonus
    public float CorpseDecayTime; // time until the body disappears
    public ProgressionConfig Progression;
    public LifeConfig Life;
    public CollectionConfig Collection;
    public TravelConfig Travel;
    public CombatConfig Combat;
    public SaveConfig Save;
}

public sealed record ProgressionConfig
{
    public float InitialAttributePoints;
    public float InitialSkillPoints;
    public float AttributeValueDivisor;
    public float SkillValueDivisor;
}

public sealed record LifeConfig
{
    public float BaseLife;
    public float VitalityLifeMultiplier;
}

public sealed record EncounterPolicy
{
    public EncounterModifierMode TerrainModifierMode; // pending decision: default value
}

public enum EncounterModifierMode
{
    None,
    AddToProbability,
    SubtractFromProbability
}

public sealed record CollectionConfig
{
    public float DifficultyBase;
    public float DifficultyPerMaterialLevel;
    public float MiningActionTime;
    public float WoodcuttingActionTime;
}

public sealed record TravelConfig
{
    public float ActionTime;
}

public sealed record SaveConfig
{
    public float AutoSaveIntervalSeconds;
}

public sealed record CombatConfig
{
    public RollRange HitRollRange;
    public int DefenseBase;
    public float BaseCriticalMultiplier;
    public TargetingConfig Targeting;
}

public sealed record RollRange
{
    public int Min;
    public int Max;
}

public sealed record TargetingConfig
{
    public float LowLifeWeight;
    public float ThreatWeight;
}
```

```csharp
public sealed record CharacterCreationConfig(
    int HeroCount,                         // heroes the player creates
    int AttributePointsToDistribute,       // per hero
    int MaxAttributeValue,                 // highest value before the race, initial points included
    int SkillPointsToDistribute,           // per hero
    int MaxSkillValue,                     // highest value before the race, initial points included
    int NameMaxLength);
```

`characterCreation` in `game_config.json` holds these values (3, 20, 15, 50, 30, 50). The base points come from `progression.initialAttributePoints` and `progression.initialSkillPoints`; the points one stat can take from the player are its maximum value minus the initial points (10 per attribute, 25 per skill). `GameConfig.Validate` requires positive values, a maximum value above the initial points, distributable limits not above the budgets and budgets that the stats can take in full.

`itemLevelBonuses` in `game_config.json` holds the amount each item level above 1 gives per slot (`ItemLevelBonusConfig`: weapon Hit, two weapon AttackDamage amounts, chest Evasion, catalyst SpecialHit, hand SpecialHit, head PowerDefense, neck SpiritPoints, ring SpecialPower, waist Resiliense, wrist Critical, feet AttackSpeed and `weaponAttackSpeedPerLevel`, the last two in attack speed points). `attackSpeed` in `game_config.json` (`AttackSpeedConfig`) holds `percentPerPoint` (2 = 2% per point) and `pointsPerAgilityLevel`. `castingSpeed` (`CastingSpeedConfig`, read by `CombatConfig.CastingSpeed`) holds `percentPerPoint` (2) for the CastingSpeed points, separate from the attack speed value, and the Balance screen shows it beside `attackSpeed`. `powerDelay` (`PowerDelayConfig`, read by `CombatConfig.PowerDelay`) holds `baseSeconds`, `minimumSeconds`, `noReductionTotal` and `fullReductionTotal` of the wait before powers at the start of a combat; the Balance screen shows it in its Combat section. The Balance screen of the content editor shows them with `monsterMagicLevels` in its Equipment section (maximum item level, then level offset and chance % per roll row). `monsterMagicLevels` holds `maxItemLevel` (20, the highest item level a monster item gets) and the `chances` of the monster item level roll, each a `levelOffset` and a `chancePercent`; what they leave over rolls level 1.

Loaded from `assets/data/game_config.json` by the Godot adapter.

Numeric values pending in the bible go into `GameConfig` as provisional balancing, not as fixed rules in Core.

Relevant encounter fields in the current config:

- `EncounterProbability`: global base chance, now balanced to a low value per tile.
- `EncounterInterval`: stays in the schema, with no new behavior in this slice.
- `EncounterRampPerSecond`: how much the base chance rises per second of travel accumulated since the last reset.
- `EncounterRampMaxBonus`: maximum of the time bonus added to `EncounterProbability` before terrain/region/zone modifiers are applied.
- `EncounterPolicy`: controls whether `TerrainData.EncounterRateModifier` takes part in the calculation; the config shipped today uses `EncounterModifierMode.None` and leaves the terrain modifier off at runtime.

### 3.2 Runtime content

Initial content loaded from JSON:

- `assets/data/content/weapons.json`
- `assets/data/content/materials.json`
- `assets/data/content/creatures.json`
- `assets/data/world/regions.json`
- `assets/data/world/zones.json`
- `assets/data/world/terrain_tiles.json`

The Godot adapter builds the runtime catalogs (`IWeaponCatalog`, `IMaterialCatalog`) and injects factories into `GameApplication`. Core receives templates and config already parsed; it doesn't read files or reference Godot.

Before building the runtime catalogs, the adapter validates the cross references in the JSON content to fail early: weapons used by creatures, creatures used by encounters, encounters used by regions, materials used by terrain tiles and duplicate atlas coords in terrain/region/zone.

`regions.json` defines region tiles, encounter chance modifier and its encounters. `zones.json` defines zone tiles, level and chance modifier. `terrain_tiles.json` maps atlas coords to `TerrainData`, visual biome, provisional tile color and gatherable material per action.

The encounter chance while traveling must be balanceable through data:
- global chance in `assets/data/game_config.json` (`encounterProbability`).
- time ramp in `assets/data/game_config.json` (`encounterRampPerSecond` and `encounterRampMaxBonus`).
- terrain/biome modifier in `assets/data/world/terrain_tiles.json` (`encounterRateModifier`), applied only if `EncounterPolicy` enables it.
- region modifier in `assets/data/world/regions.json` (`encounterProbabilityModifier`).
- zone modifier in `assets/data/world/zones.json` (`encounterProbabilityModifier`).

In the state shipped today, the modifiers active at runtime are the region and zone ones. Support for the terrain modifier exists in the code, but is turned off by the current config with `EncounterModifierMode.None`.

### 3.3 Player settings (preferences)

- Language (future; the game is in English).
- Volume.
- Resolution (future).

---

## 4. Roll journal

Every roll the game makes is appended to a JSON Lines file under `user://balance/`, with its inputs and the levels it is linked to, for balance analysis outside the game. The format and fields are in `docs/balance/roll-journal.md`.

- Core: `src/Core/Journal/` (`IRollJournal`, `RollJournalEntry`, `JsonlRollJournal`). Rolls carry their analysis data in `RollResult.Detail` (`RollDetail`), which the history and the saves do not keep.
- `GameApplication.RollJournal` receives a line from the same recorder that feeds the history, so every roll reaches it; the game keeps no journal until one is set.
- `Bootstrap` creates one `JsonlRollJournal` per run. It writes from a background task, so the game never waits for the disk, and it is closed when the game scene leaves the tree. A New Game deletes the journals of earlier runs first.
