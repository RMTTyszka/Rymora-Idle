# Full Game Save/Load Design

Date: 2026-05-28
Status: approved in conversation; waiting for review of this file before the implementation plan.

## 1. Goal

Implement full save/load of the current playable state of Rymora Land of Heroes.

The player must be able to close the game and come back to the same logical Core state: parties, heroes, inventory, action queue, automation, active combat and current selection.

## 2. Scope

Save everything that defines the current playable runtime:

- save version;
- save date/time;
- play time; if the runtime has no counter yet, add `PlayTimeSeconds` to `GameApplication`;
- selected party;
- current screen (`Map` or `Combat`);
- all known parties;
- position of each party;
- alive/dead/in-combat state of each party;
- members/heroes of each party;
- current and maximum life of each creature;
- attributes, skills and properties;
- equipment per slot using content ids/data;
- party inventory;
- current queue action, including partial progress;
- pending queue actions;
- party automation: recording, macros, active program and runner;
- active combats, including heroes, monsters, state and current cooldowns.

Do not save technical state that is not a game rule:

- nodes, scenes, `Vector2I`, `Texture2D`, `Resource` or other Godot types;
- delegates/event subscribers;
- the sprite's interpolated position between tiles, because it is derived from the current action;
- visual history/combat log, unless it becomes a persistent rule later;
- internal RNG state, unless the project adds a serializable random source.

## 3. Principles

- Core stays pure, with no Godot reference.
- JSON serialization lives in the Godot adapter.
- The save uses simple, versioned DTOs.
- Load validates before applying state.
- Save/load errors must be clear and fail early.
- TDD is mandatory: every new behavior starts with a failing test.
- Documentation must be updated before and after the implementation.

## 4. Architecture

### 4.1 Core

Add a `Data` domain in `src/Core/Data`.

Components:

- `SaveData`: versioned root of the save.
- DTOs for party, hero, stats, inventory, queue, automation and combat.
- `SaveSnapshotBuilder`: creates `SaveData` from `GameApplication`.
- `SaveRestorer`: recreates/applies Core state from `SaveData`.
- `SaveValidation`: validates version, ids and required references before the restore.

Core does not read files. Core does not know JSON. Core only turns state into DTOs and DTOs into state.

### 4.2 Godot Adapter

Add a storage adapter in `src/Godot/Data`.

Components:

- `JsonSaveStore`: serializes/deserializes `SaveData` with `System.Text.Json`.
- Default path: `user://saves/save-1.json`.
- `Bootstrap`: tries to load an existing save at start; saves on quit and at an interval set by `GameConfig`.

A manual save/load UI is out of this slice.

## 5. Data Model

### 5.1 SaveData

Minimum fields:

- `SaveVersion` (`"1"` in v1);
- `SavedAtUtc`;
- `PlayTimeSeconds`;
- `SelectedPartyId`;
- `CurrentScreen`;
- `Parties`;
- `ActiveCombats`.

### 5.2 PartySaveData

Save:

- `PartyId`;
- `Position`;
- `IsInCombat`;
- `Members`;
- `Inventory`;
- `ActionQueue`;
- `Automation`.

`IsAlive` and `IsDefeated` are not saved as the source of truth. The restore derives both from the members' life.

### 5.3 CreatureSaveData

Save:

- `Name`;
- `Life`;
- `MaxLife`;
- `Sprite`;
- `Attributes`;
- `Skills`;
- `Properties`;
- `Equipment`.

Stats save points and divisor to restore the current value exactly.

Equipment saves a content reference when possible. If the current equipment does not yet have enough stable ids, save the full template fields so no state is lost.

### 5.4 ActionQueueSaveData

Save:

- the current action, if any;
- `CurrentTime`;
- `PassedTime`;
- `ExecutedCount`;
- `Started`;
- pending actions in order.

`PartyActionRequest` must save all its fields, including the computed path and `AutomationActionId`, so that load continues the action from the same point.

### 5.5 AutomationSaveData

Save:

- the active recording, including id and recorded actions;
- saved macros, names and actions in order;
- the active program, the program's repeat and steps in order;
- the full runner state: state, error, indexes, iterations, accumulated times, current action and execution id.

If internal runner fields have no public access, add a snapshot/restore API in Core. Do not use reflection.

### 5.6 CombatSaveData

Save:

- the `PartyId` that owns the combat;
- combat state;
- participating heroes by reference to the party members;
- full participating monsters;
- current and total cooldown per weapon;
- current life state of each combatant.

Events already fired and subscribers are not saved. After load, Godot presenters re-subscribe to events as part of the normal bootstrap.

## 6. Save Flow

1. `Bootstrap` asks `GameApplication` for a snapshot.
2. `GameApplication` calls `SaveSnapshotBuilder`.
3. The builder walks parties, queues, automation and active combats.
4. The builder returns a validated `SaveData`.
5. `JsonSaveStore` writes JSON to a temporary file.
6. The store replaces `save-1.json` atomically when possible.

## 7. Load Flow

1. `Bootstrap` looks for `user://saves/save-1.json`.
2. If it does not exist, it creates a new game through the current flow.
3. If it exists, `JsonSaveStore` reads the JSON.
4. `SaveValidation` validates version and structure.
5. `SaveRestorer` creates/restores `GameApplication`.
6. Presenters sync from the restored state as they do in the normal bootstrap.

An invalid load must not leave the game half restored. If it fails, bootstrap aborts with a clear error and does not overwrite the saved file.

## 8. Errors And Validation

Validate:

- supported version;
- unique party ids;
- `SelectedPartyId` exists;
- `ActiveCombat.PartyId` exists;
- paths and tile positions are valid in the current world;
- macros/steps reference existing macros;
- repeat policies have the required data;
- action requests have the required fields for their type;
- the inventory has no invalid quantity;
- a creature has complete stats for all current enums;
- equipment references existing content or carries a full saved template.

An error must name the affected field and id when possible.

## 9. Tests

TDD per behavior.

Expected Core tests:

- snapshot saves the party's position, inventory and members;
- restore recreates the party at the saved position;
- snapshot saves the current queue with partial progress;
- restore continues the current action with `CurrentTime`, `PassedTime` and `ExecutedCount`;
- snapshot/restore keeps macros and program;
- snapshot/restore keeps the runner in `Running`, `Paused`, `Error` and with an error;
- snapshot/restore keeps an active recording;
- snapshot/restore keeps active combat and cooldowns;
- validation rejects an unknown version;
- validation rejects a missing selected party;
- validation rejects an incomplete action request.

Expected Godot adapter tests when feasible without the engine runtime:

- `JsonSaveStore` writes and reads `SaveData` without losing fields;
- loading a missing file returns no save, not an error.

## 10. Post-Implementation Documentation

Update:

- `docs/architecture/data.md`: actual save format, fields and Godot flow;
- `docs/architecture/application.md`: bootstrap with optional load and save on quit/interval;
- `docs/architecture/party.md`: queue and automation become persisted;
- `docs/architecture/combat.md`: active combat becomes persisted;
- `docs/next-steps.md`: mark save/load as implemented and record remaining limitations.

## 11. Verification

Run:

```powershell
dotnet build RymoraLandOfHeroes.sln
dotnet test RymoraLandOfHeroes.sln --no-restore
git diff --check
```

A headless Godot smoke run must happen if the executable is available. If it is still missing on this machine, record the limitation.

## 12. Out Of Scope

Do not implement in this slice:

- visual/manual save editor;
- multiple slots;
- cloud save;
- migration across several old versions;
- encryption/compression;
- saving player settings;
- Dungeon/EnterDungeon;
- crafting/shops.
