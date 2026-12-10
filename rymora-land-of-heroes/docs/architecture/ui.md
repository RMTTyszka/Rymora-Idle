# UI - Rymora Land of Heroes

Created: 2026-05-23
Business rules: `docs/rules/rpg-bible.md` (section Game Interface as a Product Rule)
General architecture: `docs/architecture/overview.md`

---

## 1. Purpose

The **UI** domain covers presenting the game state and capturing the player's intent. UI owns no game rules - it shows what Core reports and sends commands to Application.

The game's UI is in English. Labels for attributes, skills, properties and terrain come from the enum names (`EnumLabels.Words`, for example `AnimalTaming` as "Animal taming"), with explicit labels only where the enum name isn't readable English.

---

## 2. Screens

Two screens in v1:

| Screen | Visible when |
|------|---------------|
| **Map** | The selected Party isn't in combat (or there is no active combat) |
| **Combat** | The selected Party is in combat |

Switching is controlled by Application. UI only reacts to the state.

---

### 2.1 Title screen and character creation

Shown before the map/combat screens, in `scenes/title_screen.tscn`.

- `TitleScreenPresenter`: game title, `New Game` and `Continue`. `Continue` is disabled when no save exists. `New Game` asks for confirmation when a save exists, because it will be replaced.
- `CharacterCreationPresenter` (`scenes/character_creation.tscn`): one tab per hero showing its name and `Ready` or `Incomplete`. The page does not scroll: a hero panel with name field, race picker (with the race attribute bonuses) and weapon picker (size and damage category) sits above the attribute table (left) and the skill table (right, the only part that scrolls, vertically). The footer is pinned to the bottom with `Back`, the issues of the selected hero, the ready count and `Start`.
- `AllocationTable<T>` builds a table with race modifier (`—` when none), distributed points with `-`/`+` buttons and total per stat; attributes use one column and skills two. The total comes from `HeroFactory`, so the screen holds no rule.
- A `Points left` counter sits on the attribute and skill panels; `Start` is enabled only when `CharacterCreationRules.CanStart` is true; `Back` returns to the title screen.
- `ChoiceButton<T>` wraps an `OptionButton` with a disabled placeholder item for "nothing chosen yet".
- Issue texts are in `CharacterCreationLabels`; attribute and skill names come from `HeroStatusLabels`.
- Theme: `assets/ui/dashboard_theme.tres`, shared with the hero dashboard.

---

## 3. Panels

### 3.1 Map screen

- Map (Godot tilemap with camera).
- Hero panel: name, level, life bar, action queue, current action progress.
- Mini inventory: stacked items of the selected party's leader.
- Status button (toggles the detailed status panel).
- Combat button (switches to the combat screen).

Current implementation:
- `HudPresenter` shows a compact status of the selected party, current screen, position, current action, next Macro action, error, pending queue, inventory and the `Play`, `Pause`, `Stop` buttons.
- `MenuRail` sits on the left edge with compact menu buttons. At this stage, there is only `Macros`.
- Clicking `Macros` opens the full-screen `MacrosModal` and hides the compact HUD/status.
- Closing `MacrosModal` shows the compact HUD/status again.
- `MacrosModal` scrolls and holds recording, the Macro list, the active Program and the inner Macro and Program editors.
- The HUD lives in `UiLayer/Hud` in the `scenes/bootstrap.tscn` scene.
- `Bootstrap` syncs the HUD and modal on every `_Process` using the Core state.

### 3.2 Combat screen

- Bodies of heroes and monsters.
- Life bars for each participant.
- Attack progress bars (cooldown).
- Floating damage/heal/critical text.

Current provisional implementation:
- `CombatPresenter` draws an overlay with heroes, monsters and life bars.
- `CombatPresenter` shows a history with the latest combat events.
- Travel encounters switch automatically to the combat screen when Core starts combat.
- Combat events are logged to the Godot console.
- When combat ends, the overlay disappears and the party returns to the map.

### 3.3 Hero status

- Lists the heroes of every party and shows the selected hero's sheet.
- The `Strategy` button on the sheet opens that hero's combat strategy; `Back` returns to the status.
- The `Powers` tab lists the powers, conditions and values the hero has learned.
- The strategy editor offers only the hero's Powers. With no known power or condition, the editor gives way to a notice.
- The Condition picker lists the learned conditions usable with the selected target that have at least one learned value of their kind. The Value picker lists the learned values of that kind and is hidden for conditions without a value.
- Combat strategy belongs to each hero (`Creature.CombatStrategy`). Macros and Program belong to the party (`Party.Automation`).

### 3.4 Masters

- Among the local activities, the `Training` row lists the place's masters and the `Masters` button opens the masters screen.
- The screen shows the trainee (party owner), the party's coins and, for each master, the Powers it teaches with price, time and the `Train` button.
- The button reads `Learned`, `Not enough coins` or `Party busy` when the entry can't be trained.
- During training, the screen and the current activity show the entry being learned, the master and the remaining time. The stop activity button is hidden.

### 3.5 Context menu (Map)

Right-clicking the map shows the available actions:
- Move (always available on a walkable tile).
- Mine (if the terrain allows mining).
- CutWood (if the terrain allows woodcutting).

Current implementation:
- A `PopupMenu` in `scenes/bootstrap.tscn` shows the clicked tile's actions.
- `Move` appears on a walkable tile.
- `Mine` appears on a tile with `AllowsMining`.
- `Cut Wood` appears on a tile with `AllowsWoodcutting`.
- `Mine` and `Cut Wood` queue travel to the target tile before gathering when the party is on another tile.
- During `Record Macro`, clicks on the map and the context menu record actions in the Macro being edited instead of running them in the party's queue.

Macro flow:
- `Record Macro` starts a recording session for the selected party.
- Left-clicking the map records `MoveTo` while the party is recording; outside recording, it keeps sending immediate movement.
- Right-click opens the context menu; while recording, `Mine` and `Cut Wood` record Macro actions instead of queuing gathering.
- Saving requires a name and creates a party Macro with the recorded actions.
- The left `Macros` menu opens the full-screen Macros modal.
- The modal lists saved Macros, adds Macros to the active Program and shows inner editors to reorder/remove actions and adjust repetitions.
- The UI still has no game rules: it shows options and sends intents; Application/Core validate requirements and execution.

Late TODO:
- `Dungeon`/`EnterDungeon` isn't part of the current focus and must not appear as an immediate action or Macro action at this stage.

---

## 4. Input

| Action | Input |
|------|---------|
| Select Party 1 | F1 |
| Select Party 2 | F2 |
| Select Party 3 | F3 |
| Immediate move / record `MoveTo` | Left-click on the map |
| Open context menu | Right-click on the map |
| Switch to combat | Combat button |
| Toggle status | Status button |

All input is captured by Godot adapters and converted into intents for Application.

Current implementation:
- `Bootstrap._UnhandledInput` captures left-click.
- `Bootstrap._UnhandledInput` captures right-click and opens the context menu.
- `WorldTileMapAdapter.ToTilePosition(Vector2 worldPosition)` converts the mouse position to `TilePosition`.
- `GameApplication.EnqueueAction` receives a `Travel` `PartyActionRequest` with `Destination`.
- Outside `Record Macro`, left-click clears the party's current queue so movement responds immediately to the player.
- When the party is in `Record Macro`, left-click records `MoveTo` and the context menu records `Mine`/`CutWood`.
- An invalid destination logs the current position, destination, walkability and path length.
- `PartyPresenter` syncs the party's visual position after each `Update`.
- `PartyPresenter` interpolates between the current tile and the next waypoint using the action's progress, without changing Core's tile-based rule.

---

## 5. Structure

```csharp
// Player intents (sent to Application)
public sealed record SelectPartyIntent(string PartyId);
public sealed record ExecuteMapActionIntent(TilePosition Position, ActionType Action);
public sealed record ToggleCombatScreenIntent();
public sealed record ToggleStatusPanelIntent();

// State the UI consumes from Core
public sealed record UIState(
    Screen CurrentScreen, // Map, Combat
    PartyInfo SelectedParty,
    IReadOnlyList<ActionType> AvailableActions,
    CombatInfo CurrentCombat
);
```

UI never changes state directly. UI sends intents -> Application processes them -> Core updates the state -> UI reacts.
