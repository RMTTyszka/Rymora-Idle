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
- The map lives in `scenes/bootstrap.tscn`, instanced by `scenes/hero_dashboard_game.tscn`; the hero dashboard is the only game screen.
- The dashboard (`scenes/hero_dashboard.tscn`) is a fixed shell: the party menu (`Roster`) on the left and the `Stage` beside it. The stage holds the `Home` (travel map on the left; hero card with the Cautious mode checkbox, plan panel, current activity and local activities in a scrolling column on the right) and every screen the menu opens (Status, History, Combat, Party, Inventory, Bestiary, Macros and the screens they open, plus Masters and workshops). Screens are full-rect children of the stage, hidden until opened.
- `HeroDashboardPresenter.Screens.cs` owns the navigation: `RegisterMenuScreen` ties a menu button to a screen (the button stays pressed while its screen is open), `OpenScreen` swaps the home for a screen, `LeaveOpenScreens` hides the open screen (and runs `FinishMapPlan`) before another takes its place, and `ShowHome` is what the party buttons, Macros (after a recording starts) and Masters/workshop `Closed` call. The menu screens (Status, History, Combat, Party, Inventory, Bestiary, Macros) have no Back button: a party button always returns to the home. A screen never decides where it appears.
- `HeroTravelMapPresenter` is embedded in the home: it has no Back button and no open/close, writes the names of the known places under their tiles, redraws when the party's known places change, and only syncs while it is visible in the tree.
- `MacrosModal` scrolls and holds recording, the Macro list, the active Program and the inner Macro and Program editors; the dashboard reparents it and opens it from its `Macros` button.
- `Bootstrap` loads or creates the game, advances Core on every `_Process` and syncs the dashboard.

### 3.2 Combat screen

- Bodies of heroes and monsters.
- Life bars for each participant.
- Attack progress bars (cooldown).
- Floating damage/heal/critical text.

Current implementation:
- `HeroCombatPresenter` shows the combat inside the hero dashboard.
- Combat events are logged to the Godot console.

### 3.3 Hero status

- Lists the heroes of every party and shows the selected hero's sheet.
- The `Strategy` button on the sheet opens that hero's combat strategy; `Back` returns to the status.
- The `Powers` tab lists the powers, conditions and values the hero has learned.
- The `Inventory` tab shows the hero's load and backpack (`HeroBackpackList`, the same list the Inventory screen uses for each hero, here with an `Equip` button on equipment rows). The Equipment panel beside the tabs lists every slot in `Equipment.HeroSlots` with its piece and a `Take off` button. Equipping and taking off call `GameApplication.EquipItem` / `UnequipItem`; the screen only offers the slots `GetEquipSlots` returns and disables the buttons while the party is in combat (`CanChangeEquipment`).
- The strategy editor offers only the hero's Powers. With no known power or condition, the editor gives way to a notice.
- The Condition picker lists the learned conditions usable with the selected target that have at least one learned value of their kind. The Value picker lists the learned values of that kind and is hidden for conditions without a value.
- Combat strategy belongs to each hero (`Creature.CombatStrategy`). Macros and Program belong to the party (`Party.Automation`).

Monster sheet and Bestiary:
- `MonsterSheetPresenter` (`scenes/monster_sheet.tscn`) shows a `MonsterSheet` (Core, `Discovery/`): the name, the study progress with the next threshold, and one section per tier; a section that is not revealed says "Unknown · revealed at N studied". `GameApplication.GetMonsterSheet(combatant)` builds it with `MonsterSheetBuilder`, which is where the tier thresholds are applied; the UI never decides what is revealed.
- A monster with a `sprite` in its catalog record shows it (`MonsterPortrait`) on its combat panel, in the sheet header and on its Bestiary row.
- `HeroCombatPresenter` opens the sheet when an enemy's panel is clicked and refreshes it when the bestiary revision changes (a kill can reveal more).
- `HeroBestiaryPresenter` (`scenes/hero_bestiary.tscn`, opened by the `Bestiary` button of the roster) lists every monster killed, sorted by name, with its progress and the tiers learned. Its `Open` button shows the same presenter with `GameApplication.GetMonsterSheet(id, template)` (`MonsterSheetBuilder.BuildKind`): `MonsterSheet.IsKind`: the attribute and skill parts hold the template's bonuses (`MonsterTemplate.AttributeBonuses`, `SkillBonuses`), shown signed, and `MonsterDetails.Instance` is null, since points, life and equipment depend on level. The template comes from `CreatureCatalog.Find`; closing the sheet returns to the list.

### 3.4 Masters

- Among the local activities, the `Training` row lists the place's masters and the `Masters` button opens the masters screen.
- The screen shows a `Trainee` button (it opens the picker modal with the party's heroes, starting on the leader) and the trainee's average progress, the party's coins and, for each master, the Powers it teaches with price, time and the `Train` button.
- The button reads `Learned`, `Not enough coins` or `Party busy` when the entry can't be trained.
- During training, the screen and the current activity show the entry being learned, the master and the remaining time. The stop activity button is hidden.

### 3.5 Macros

Macro flow:
- `Record Macro` starts a recording session for the selected party.
- Saving requires a name and creates a party Macro with the recorded actions.
- The left `Macros` menu opens the full-screen Macros modal.
- The modal lists saved Macros, adds Macros to the active Program and shows inner editors to reorder/remove actions and adjust repetitions.
- `StepLabels` describes a step the same way in plans and macros. `SaleAmountFields` (inside `SaleDialog` and the Macro editor) and `BackpackConditionFields` (inside `EmptyBackpackDialog` and `EmptyBackpackStepPanel`) are the one form of each step.
- The UI still has no game rules: it shows options and sends intents; Application/Core validate requirements and execution.

Late TODO:
- `Dungeon`/`EnterDungeon` isn't part of the current focus and must not appear as an immediate action or Macro action at this stage.

---

### 3.6 Picker modal

- Selector fields don't live on screens. A screen shows a button with the current choice; pressing it opens `PickerModal` (`src/Godot/Presentation/PickerModal.cs`), an `AcceptDialog` listing `PickerChoice` rows (`Cancel` closes it, clicking a row picks it and closes it).
- Used by the Masters trainee, the strategy hero, the history hero filter (with an `All heroes` row), the combat party selector, and the hero who gathers (dashboard gathering rows) or crafts (workshop `Craft` buttons). `OpenUnlessSingle` skips the question when there is only one choice.
- The workshop screen no longer shows a crafter; it lists what any hero of the party carries, and the modal for `Craft` lists only the heroes who can craft the order, with their chances. A material whose recipes take a setting (jewelry: an ingot of the gems' level or higher, `CraftingSetting`/`JewelryRule`) shows a `Set in` selector with the qualifying ingots the party carries (`GameApplication.GetCraftingSettings`), lowest level first; without one its rows say `No ingot`.

### 3.7 Gossip

- The `Tavern` row of the local activities (and the tavern in the map menu, through `OpenMapScreen`) opens `HeroGossipPresenter` (`scenes/hero_gossip.tscn`), which works like the masters screen: a `Listener` button (picker modal with the living heroes), the count of gossips and of complete ones, a `Listen` button (`Add gossip` while drafting a plan), a panel with the test under way, and one row per gossip with its title (`???` until complete, then its text), progress and bar.
- Everything it shows comes from `GameApplication.GetGossips` (`GossipStatus`: the gossip and the party's progress); it starts the action with `StartGossip` or adds a plan step, as every other action does.

### 3.8 House

- The `House` row of the local activities (and the house tile in the map menu, through `OpenMapScreen`) opens `HeroHousePresenter` (`scenes/hero_house.tscn`): header, the builder hero button (picker modal), a status line, the current build bar, and six tabs: Construction (one card per part with progress, deposited units and Build/Deposit buttons, for a type or a workstation site; the types to start or upgrade to), Workstations (a card per workshop with Install), Furniture (Place furniture and the placed pieces with their bonus and Take), Garden (Plant seeds through the deposit dialog and a card per planted plot: herb, level, ripe herbs or time to ripen; harvesting is Gather herbs on the map at the house), Storage (stored stacks, Store and Take) and Animals (kept animals and mounts, with what each makes at the stable and how much is ready, Keep and Take).
- It rebuilds a tab only when the state it shows changes (`StateKey`). Buttons that can't work stay visible and explain why when clicked. While a plan is being drafted, Build and Deposit add plan steps; the instant actions (store, take, keep) are not available then and say so.
- Everything comes from `GameApplication.House.cs`; the screen holds no rule.

---

## 4. Input

Input comes from the hero dashboard's buttons and lists and from clicks on the travel map. Godot adapters convert it into intents for Application.

Travel map click: `HeroTravelMapPresenter` raises `TileClicked` (tile and screen position) and answers `AccessTo(tile)` (`Here`, `Blocked`, `NoRoute`, `Reachable` with the trip time). `HeroDashboardPresenter.MapActions.cs` builds the rows from World queries for that tile and shows them in `MapActionMenu`, a popup opened beside the click. Picking a row calls `PlanMapSteps` (`BeginPlan`, a Travel step when the tile is not the planned position, the activity step) and `ExecutePlan`; a party standing on the tile starts the activity directly. Masters and workshops open their screen after the trip is planned, and `FinishMapPlan` runs the plan when the screen closes with a step picked, or drops it. Amounts and the gathering hero reuse the plan amount dialog and `PickerModal`.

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
