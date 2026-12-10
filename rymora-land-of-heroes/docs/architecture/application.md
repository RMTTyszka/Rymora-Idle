# Application - Rymora Land of Heroes

Created: 2026-05-23
Business rules: `docs/rules/rpg-bible.md`
General architecture: `docs/architecture/overview.md`

---

## 1. Purpose

The **Application** domain coordinates bootstrap, use cases and communication between domains. It is the layer that orchestrates actions without owning business rules of its own.

Application does not own:
- durable game state (it delegates to the domains)
- Godot references
- UI

---

## 2. Bootstrap

The startup flow:

1. Godot loads the main scene, the title screen (`scenes/title_screen.tscn`). "Continue" opens the hero dashboard game scene and loads the save; "New Game" opens character creation and, once the player starts, hands the created heroes to the game scene (see section 2.1).
2. `Bootstrap` (Godot adapter), in the game scene, loads the config/content JSON.
3. Content loaders build the runtime catalogs (weapons, materials, creatures, encounters, terrain tiles).
4. The World adapter reads the tilemap using the terrain tile catalog and fills `WorldState`.
5. `Bootstrap` looks for `user://saves/save-1.json`.
6. If the save exists and is valid, `SaveRestorer` creates `GameApplication` with the restored state.
7. If the game scene was started from character creation, `BootstrapCoreFactory` creates a new game with one party per created hero, then the old save and its backup are removed and the new game is saved. Without a save and without created heroes, the hero dashboard game scene returns to the title screen. The legacy map scene still creates its single starting hero when it has no save.
8. Presenters sync with the initial or restored state.

Existing initial implementation:

- Main scene: `scenes/title_screen.tscn` (`TitleScreenPresenter`); the game scene is `scenes/hero_dashboard_game.tscn`, which instances `scenes/bootstrap.tscn`.
- Handoff between the scenes: `PendingNewGame` (`src/Godot/Bootstrap/PendingNewGame.cs`) holds the created hero drafts until `Bootstrap` takes them; `GameScenes` and `SaveLocations` hold the scene and save paths.
- Godot script: `src/Godot/Bootstrap/Bootstrap.cs`.
- Core bootstrap factory: `src/Godot/Bootstrap/BootstrapCoreFactory.cs`.
- JSON loader: `src/Godot/Content/JsonGameContentLoader.cs`.
- Runtime catalogs: `src/Godot/Content/GameContent.cs`.
- World adapter: `src/Godot/World/WorldTileMapAdapter.cs`.
- Demo tilemap builder: `src/Godot/World/DemoTileMapBuilder.cs`.
- Party presenter: `src/Godot/Presentation/PartyPresenter.cs`.
- Combat presenter: `src/Godot/Presentation/CombatPresenter.cs`.
- Godot C# project: `Rymora-Land-of-Heroes.csproj`, referencing `src/Core/RymoraLandOfHeroes.Core.csproj`.

### 2.1 New game

- `CharacterCreationRules` (Core) validates the hero drafts; `Bootstrap` never sees a draft that did not pass `CanStart`.
- `BootstrapCoreFactory.CreateHeroDashboardGame` builds one party per draft (`party-1`, `party-2`, `party-3`) at the Starting place through `CreatureCatalog.CreateHero(templateId, draft)` and applies `StartingKnowledge`.
- The old save is only replaced when the new game starts, so leaving character creation keeps it.

The current bootstrap loads the config/content JSON, creates a map in `TileMapLayer` if the scene is empty, converts that map into `WorldState` and tries to load `user://saves/save-1.json`. Without a save, it creates a new game, selects `party-1`, queues a smoke `Mine` action using a catalog material and prints to the console when Core adds the item to the party's inventory. With a valid save, it restores the state and doesn't queue the initial smoke action.

Autosave uses `GameConfig.Save.AutoSaveIntervalSeconds` and also saves when the window closes. An invalid save aborts the load with a clear error and doesn't overwrite the saved file.

The game runs in English: the bootstrap sets the en-US culture so numbers are formatted the same way on every machine.

---

## 3. Use cases

Use cases are methods in `GameApplication` that coordinate several domains.

### 3.1 SelectParty

```
1. Selects the party in the registry.
2. Updates UIState.SelectedParty.
3. If the party is in combat -> Combat presenter instantiates the bodies.
4. Camera presenter centers on the party.
```

### 3.2 EnqueueAction

```
1. Receives the intent (action type, target tile, parameters).
2. If Move: computes the path through World, queues waypoints.
3. If Mine/CutWood: queues the action on the Party.
4. Updates the UI (action queue).
```

### 3.3 StartCombat

```
1. World selects a random encounter from the tile's lists (place, otherwise region and terrain default). `EncounterCreatureDraw` then picks which of its creatures take part (94% one, 5% two, 1% all) when traveling, on ambushes while gathering and on combat started by hand; exploring a place brings every creature.
2. Creates a CombatInstance with the Party's heroes + monsters.
3. Sets Party.IsInCombat = true.
4. In the travel flow, `ExecuteTravel` already arrives here with the Party's encounter time accumulator reset.
5. If the Party is selected -> the UI switches to the combat screen.
```

### 3.4 RunCombatTurn

```
1. For each Party in combat, calls CombatInstance.RunTurn(deltaTime).
2. Publishes combat events (damage, critical, death).
3. If combat ended -> calls EndCombat.
```

### 3.5 EndCombat

```
1. On victory: clears the instance, the Party returns to the map.
2. On defeat: the Party dies and `HandlePartyDeath` clears the queue and the encounter state; the player moves the spirit.
3. Updates the UI.
```

### 3.6 HandlePartyDeath

```
1. Clears the Party's action queue.
2. Resets the encounter state.
3. Clears the active combat.
4. Does not move the Party: the player moves the spirit.
5. The ghost/church state is left for refinement in the Hero domain.
```

---

## 4. Game loop

Application is updated by Godot every frame:

```
GameApplication.Update(float deltaTime):
    for each Party:
        if Party.IsInCombat:
            RunCombatTurn(party, deltaTime)
        else if Party.IsDefeated:
            HandlePartyDeath(party)
        else:
            RunPartyActions(party, deltaTime)
```

In the current `RunPartyActions` flow, when the current action is `Travel`, `GameApplication` adds `deltaTime` to `party.EncounterState.TravelSecondsSinceReset` before checking whether the step can run. This accumulator feeds the encounter time ramp.

When `ExecuteTravel` completes a step:

- moves the Party to the next logical tile;
- if it enters an `IsSafe` place, resets `EncounterState` and ends that step's encounter evaluation;
- if the tile has no encounter available (place, region or terrain default list), there is no encounter on that tile;
- otherwise, computes the enriched base chance as `EncounterProbability + min(TravelSecondsSinceReset * EncounterRampPerSecond, EncounterRampMaxBonus)`;
- passes that enriched base chance to `World.ShouldTriggerEncounter`, which applies the active region/zone modifiers and can apply a terrain modifier according to `EncounterPolicy`;
- if the encounter triggers, resets `EncounterState` and calls `StartCombat`.

---

## 5. Structure

```csharp
public sealed class GameApplication
{
    public WorldState World { get; }
    public PartyRegistry Parties { get; }
    public UIState UI { get; }
    public GameConfig Config { get; }
    public float PlayTimeSeconds { get; }

    public GameApplication(WorldState world, IEnumerable<Party> parties, GameConfig config, Func<CreatureTemplate, Creature> monsterFactory, IRandomSource? randomSource = null, float playTimeSeconds = 0);
    public void SelectParty(string partyId);
    public bool EnqueueAction(string partyId, PartyActionRequest request);
    public void Update(float deltaTime);
    public void HandleInput(PlayerIntent intent);
    public SaveData CreateSaveData(DateTimeOffset savedAtUtc);
    public void RestoreActiveCombat(string partyId, CombatInstance combat);
}
```
