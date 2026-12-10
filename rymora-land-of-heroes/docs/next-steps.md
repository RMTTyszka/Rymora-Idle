# Next Steps - Rymora Land of Heroes

Ideas for the future: [Idea bank](idea-bank.md). This next-steps document holds historical information that may be out of date.

Date: 2026-05-26
Last published commit: `45b377e feat: add macro automation panel`

---

## Current state

- Godot C# prototype project created and published on `origin/main`.
- Pure Core in `src/Core`, with no Godot references.
- Godot adapter in `src/Godot`, with Bootstrap, map, HUD, context menu and visual combat.
- Config and content load from JSON in `assets/data`.
- Regions load from `assets/data/world/regions.json`, with chance modifier and a single list of encounters.
- Zones load from `assets/data/world/zones.json`, with level and chance modifier.
- `TerrainLayer`, `RegionLayer` and `ZoneLayer` use editable TileSets and have a starting map painted in the scene; `DemoTileMapBuilder` is only a fallback when no tiles are painted.
- The visual atlas of the hex tiles was cleaned up: no text/labels inside the hexes and with filled cells to reduce visual spacing.
- Initial JSON content validation was implemented in the Godot loader and fails early for invalid references and duplicate atlas coords.
- Party already has an action queue with `Travel`, `Mine`, `CutWood`, `Hunt`, `Fish`, `GatherHerbs`, `Prospect`, `Explore`, `Train` and `Craft`.
- Actions can already end by count, item quantity or time.
- Macro automation is implemented: each Party has saved Macros, an active Program and Play/Pause/Stop controls.
- Full save/load is implemented in JSON: parties, heroes (each with their own inventory), queue, partial progress, automation, active combat, screen and selected party.
- The left `Macros` menu opens the full-screen modal to record a Macro, save it with a name, list the Party's Macros and build the active Program.
- During `Record Macro`, clicks on the map/context menu record `MoveTo`, `Mine` and `CutWood` instead of running actions immediately.
- xUnit tests in `src/Tests` with ObjectMother.
- Main scene: `scenes/title_screen.tscn` (title screen with New Game, Continue and character creation); the game scene is `scenes/hero_dashboard_game.tscn`.
- `project.godot` points to `res://scenes/title_screen.tscn`.
- The player creates the three heroes on a new game (name, race, weapon, 20 attribute points, 50 skill points); see `docs/rules/rpg-bible.md`, section New Game and Character Creation.

---

## Checks that passed

- `dotnet build RymoraLandOfHeroes.sln`
- `dotnet test RymoraLandOfHeroes.sln --no-restore`
- Godot headless smoke test: unavailable; the documented Godot executable is missing.
- `git diff --check`

Expected result of the Godot smoke test:

```text
Rymora Godot bootstrap ready. World from TileMapLayer. Save loaded: False. Mine queued: True.
Rymora Core loop OK. Iron=1. Elapsed=...
```

Documented Godot command, not run on this machine:

```powershell
& "C:\Users\rmttyszka\AppData\Local\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.6.2-stable_mono_win64\Godot_v4.6.2-stable_mono_win64_console.exe" --headless --path "." --quit-after 1
```

---

## Next priorities

### 1. Macro automation

Current state: implemented for `MoveTo`, `Mine` and `CutWood`, with Macros per Party, an active linear Program per Party and a runner with `Play`, `Pause`, `Stop` and `Error`.

Main files:

- `docs/architecture/party.md`
- `docs/architecture/ui.md`
- `src/Core/Automation/*.cs`
- `src/Core/Application/GameApplication.cs`
- `src/Godot/Bootstrap/Bootstrap.cs`
- `src/Godot/Presentation/HudPresenter.cs`
- `src/Godot/Presentation/MacrosPresenter.cs`
- `src/Godot/Presentation/MacroEditorPresenter.cs`
- `src/Godot/Presentation/ProgramEditorPresenter.cs`

Outside this slice / TODO:

- Advanced run conditions.
- Groups/sub-blocks in the Program.
- `Dungeon`/`EnterDungeon`.

Current save/load limitations:

- 1 fixed slot at `user://saves/save-1.json`.
- The previous save is kept in `*.bak`. A save that fails to load is renamed to `*.corrupt-<date>` and the game tries the backup; if none works, it starts a new game.
- Export: `export_presets.cfg` (Windows) includes `assets/data/*.json`. When creating presets for other platforms, keep that filter in "Include non-resource files".
- No cloud save, encryption or compression.
- The RNG's internal state is not serialized.
- Manual save through the UI doesn't exist yet.

### 2. Smooth visual movement

Goal: keep the Core's logical movement per tile, but make the party sprite interpolate between tiles in Godot.

Main files:

- `src/Godot/Presentation/PartyPresenter.cs`
- `src/Godot/Bootstrap/Bootstrap.cs`
- `src/Core/Party/PartyAction.cs`
- `src/Core/Application/GameApplication.cs`

Rules:

- Core keeps advancing tile by tile.
- Godot can interpolate visually using the current action's progress (`CurrentTime / TimeToExecute`).
- Encounters, gathering and rules trigger only when Core reaches the next logical tile.
- Don't put `Vector2I`, `Node` or `Texture2D` in Core.

### 3. Travel encounters

Goal: turn travel encounters into a real game flow, not just a `Start Combat` menu.

Main files:

- `assets/data/game_config.json`
- `assets/data/content/encounters.json`
- `src/Core/World/WorldState.cs`
- `src/Core/Application/GameApplication.cs`
- `src/Godot/Presentation/CombatPresenter.cs`

Notes:

- `WorldState.ShouldTriggerEncounter` already exists.
- `GameApplication.ExecuteTravel` already calls `StartCombat` when the encounter triggers.
- `EncounterProbability` stays configurable in JSON and now represents a low base chance per tile.
- Encounter evaluation stays per tile; region and zone modifiers remain active in the shipped configuration.
- The code supports a terrain modifier conditionally through `EncounterPolicy`, but the current shipped configuration uses `encounterPolicy.terrainModifierMode = "None"`.
- `GameApplication` accumulates travel time and adds a linear time bonus through `EncounterRampPerSecond`, capped by `EncounterRampMaxBonus`.
- The time accumulator is reset when an encounter starts.
- The time accumulator is also reset when entering a Safe place.
- Tiles without any encounter available (place, region or terrain default list) don't trigger encounters.
- When a travel encounter triggers, the creatures that take part are drawn: 94% one, 5% two, 1% all.
- `EncounterInterval` stays in the schema, but currently doesn't take part in the runtime encounter logic.

### 4. Data and content validation

Goal: fail early when the JSON has an error.

Current state: initial validation implemented in the Godot content loader.

Main files:

- `src/Godot/Content/JsonGameContentLoader.cs`
- `src/Godot/Content/GameContent.cs`
- `assets/data/**/*.json`

Implemented validations:

- A weapon referenced by a creature exists.
- A creature referenced by an encounter exists.
- An encounter referenced by a region exists.
- A material referenced by a terrain exists.
- Terrain, region and zone atlas coords don't repeat.

Useful future validations:

- Every region used on the map has encounters, if encounters are mandatory.

### 5. Late TODO: Dungeon/EnterDungeon

Goal: keep dungeons out of the current focus. `Dungeon`/`EnterDungeon` should only come back after map action programming, travel, gathering, encounters and HUD are closer to the final result.

Notes:

- Don't implement dungeons now.
- Don't expose `EnterDungeon` as an action in the current context menu.
- When it returns to scope, treat it as its own design before code.

---

## Important rules to continue

- The RPG bible remains the source of truth: `docs/rules/rpg-bible.md`.
- Business rules live in Core.
- Godot only adapts, presents and converts types.
- Core doesn't reference Godot.
- Pending values go into config/content, not hardcoded.
- Tests use xUnit + ObjectMother.
- Each test tests one thing.
- Prefer small, finished and verifiable changes.

---

## Suggested prompt for a new session

```text
Continue the Rymora Land of Heroes Godot C# prototype. First read docs/next-steps.md, docs/architecture/overview.md and docs/rules/rpg-bible.md. Keep Core pure with no Godot refs. Macro automation for MoveTo/Mine/CutWood is already implemented. Full JSON save/load is already implemented. The next focus should choose between expanding automation, improving visual movement, refining travel encounters or adding a manual save/load UI. Don't implement dungeons now; `Dungeon`/`EnterDungeon` is a late TODO.
```
