# Map Macros Design

Date: 2026-05-26
Status: approved for specification; waiting for the creator to review this file before the implementation plan.

## 1. Goal

Build the final flow for programming map actions for a party, using reusable Macros and one active Program per party.

The player must be able to:

- record a Macro without moving the party;
- save the Macro with a name in the party's list;
- edit Macros later;
- build the active Program by dragging saved Macros into a linear sequence;
- configure repetition for each use of a Macro inside the Program;
- control execution with Play, Pause and Stop;
- see the status, current action, next action and errors in the party panel.

## 2. Scope v1

Included:

- Macros specific to the selected party.
- One active Program per party.
- Macros and Program kept in memory during the session.
- Record Macro through the normal map menu/click.
- Macro actions: `MoveTo`, `Mine`, `CutWood`.
- v1 repetitions: once, forever, X times, by time.
- Linear Program, with no groups or sub-blocks.
- Drag-and-drop to order Macros in the Program.
- Macro editing on a larger screen.
- A requirement failure stops the Program and shows a visible error.

Out of v1, but documented as TODO:

- Persist Macros and Program in save/load.
- `TransferItem` inside Macros.
- Advanced conditions, such as running until holding X items.
- Groups/sub-blocks inside the Program.
- `Dungeon`/`EnterDungeon`, which stays a late TODO.

## 3. Concepts

### 3.1 Macro

A Macro is a saved block of the party. It has a name and an ordered list of actions.

The Macro does not define its own repetition. Repetition exists in two places:

- on the productive action inside the Macro;
- on the use of the Macro inside the Program.

### 3.2 Program

The Program is the party's "parent of all". It defines the linear sequence of Macros the party runs.

Each party has only one active Program in v1.

The Program has its own repetition setting:

- once;
- forever;
- X times;
- by time.

### 3.3 Program Step

A Program Step is one use of a Macro inside the Program.

It references the saved Macro by id, not by snapshot. This lets an edit to the Macro update its uses in the Program. If a Macro is edited while it is running, the change applies only the next time that Macro starts.

Each Program Step has its own repetition:

- once;
- forever;
- X times;
- by time.

## 4. Domain Model

The model must live in Core, with no references to Godot.

Planned types:

```csharp
public sealed class PartyMacro
{
    public string Id { get; }
    public string Name { get; }
    public IReadOnlyList<MacroAction> Actions { get; }
}

public sealed class PartyProgram
{
    public IReadOnlyList<ProgramStep> Steps { get; }
    public RepeatPolicy Repeat { get; }
}

public sealed class ProgramStep
{
    public string MacroId { get; }
    public RepeatPolicy Repeat { get; }
}

public abstract class MacroAction
{
    public string Id { get; }
}
```

The exact structure may change during implementation, but the boundaries must stay:

- Core holds Macros, Program and execution state.
- Godot presents and converts input.
- The UI does not decide validity or execution rules.

## 5. Macro Actions

### 5.1 MoveTo

`MoveTo` takes an absolute `TilePosition`.

Rules:

- always runs once;
- has no repetition or condition of its own;
- shows as a separate action in the editor;
- can be edited, reordered or removed;
- if the destination is already the current tile, it finishes almost instantly;
- uses the existing pathfinding and travel flow.

### 5.2 Mine

`Mine` mines the current tile when the action runs.

Rules:

- has its own repetition;
- uses the existing terrain, skill and gathering rules;
- a requirement failure stops the Program in v1.

### 5.3 CutWood

`CutWood` cuts wood on the current tile when the action runs.

Rules:

- has its own repetition;
- uses the existing terrain, skill and gathering rules;
- a requirement failure stops the Program in v1.

## 6. Record Macro

The player starts recording with the `Record Macro` button in the `Macros` area.

Flow:

1. The player selects a party.
2. The player opens the `Macros` side tab.
3. The player clicks `Record Macro`.
4. The game enters record mode for that party.
5. The party does not move while record mode is active.
6. The player clicks the map and picks actions from the normal menu.
7. Instead of running them, the system adds the actions to the Macro being recorded.
8. For `Mine` and `CutWood`, the system always adds `MoveTo X,Y` before the productive action.
9. The player saves with a name or cancels.
10. `Save Macro` requires a name and saves the Macro in the party's list.
11. `Cancel` discards the recording.

Recording example:

1. The player is recording.
2. Clicks a mountain and picks `Mine`.
3. The Macro gets `MoveTo (10, 4)`.
4. The Macro gets `Mine`.
5. Clicks a forest and picks `CutWood`.
6. The Macro gets `MoveTo (13, 6)`.
7. The Macro gets `CutWood`.

The system always records the `MoveTo`, even if the destination equals the current position, to avoid fragile implicit behavior.

## 7. Interface

### 7.1 Main Party Panel

The main panel must stay compact and always show:

- party status;
- current action;
- next action;
- `Play`, `Pause`, `Stop` controls.

### 7.2 Side Tabs

The side panel has tabs:

- `Status`;
- `Macros`.

The `Macros` tab holds the party's Macro list and the active Program.

### 7.3 Macros Tab

The `Macros` tab shows:

- the party's saved Macros;
- the `Record Macro` button;
- the party's active Program;
- the linear sequence of Program Steps;
- the repetition set on each Program Step.

The player can:

- drag a saved Macro into the Program;
- reorder Program Steps with drag-and-drop;
- remove Program Steps;
- open a large editor for complex settings.

### 7.4 Macro Editor

The large Macro editor lets the player:

- rename the Macro;
- see the action list;
- reorder actions;
- remove a whole action;
- edit the `MoveTo` destination;
- edit the repetition of `Mine` and `CutWood`.

`MoveTo` shows as a separate action, but has no repetition.

### 7.5 Program Editor

The large Program editor lets the player:

- see the whole sequence;
- drag Macros into the Program;
- reorder Program Steps;
- remove Program Steps;
- configure the repetition of each Program Step;
- configure the repetition of the whole Program.

The Program references the saved Macros. It does not copy the Macro's action list.

## 8. Execution

The `ProgramRunner` controls the party's active Program.

States:

- `Idle`: nothing running.
- `Running`: running the Program.
- `PauseRequested`: pause requested; finishes the current action before pausing.
- `Paused`: keeps the position in the Program for `Resume`.
- `StopRequested`: stop requested; finishes the current action before stopping.
- `Error`: execution stopped by a requirement failure, with a visible message.

Controls:

- `Play`: starts from the beginning when `Idle` or `Error`.
- `Play` while `Paused`: works as `Resume`.
- `Pause`: requests a cooperative pause; does not cut an action in the middle.
- `Stop`: requests a cooperative stop; finishes the current action, ends the Program and moves the pointer back to the beginning.

Normal execution:

1. The Program starts at the first Program Step.
2. The Program Step resolves the Macro by id.
3. The runner captures the Macro version at the moment it starts.
4. The Macro's actions run in order.
5. The productive action's repetition is applied inside the Macro.
6. The Program Step's repetition is applied to the use of the Macro.
7. When the Program Step finishes, it moves to the next one.
8. When the last Program Step finishes, the whole Program's repetition applies.
9. If no repetition is left, it goes back to `Idle`.

Editing rule during execution:

- The Program Step references the saved Macro.
- The running Macro uses the version captured when it started.
- Edits made during execution apply the next time that Macro starts.

## 9. Failures

In v1, any requirement failure stops the Program's execution.

Examples:

- invalid path;
- missing destination;
- terrain that cannot be mined for `Mine`;
- terrain without wood for `CutWood`;
- referenced Macro does not exist;
- empty Program when pressing `Play`.

Result:

- the runner enters `Error`;
- the party stays idle;
- the error is visible in the UI;
- the current queue does not continue automatically.

This behavior is intentional, to help debug code and configuration errors during the prototype.

## 10. Data Flow

1. The UI captures the player's intent.
2. Godot converts map coordinates to `TilePosition`.
3. Application receives automation commands.
4. Core changes Macros, Program or Runner.
5. The runner executes using the existing travel and gathering systems.
6. The HUD reads the current state and shows status, current action, next action and error.

Expected Application commands:

- start/cancel/save Record Macro;
- add a map action to the Macro being recorded;
- rename Macro;
- remove/reorder/edit a Macro action;
- add/remove/reorder Program Step;
- configure Program Step repetition;
- configure Program repetition;
- Play/Pause/Stop.

## 11. Core Tests

Main tests:

- recording `Mine` adds `MoveTo` before `Mine`;
- recording `CutWood` adds `MoveTo` before `CutWood`;
- `MoveTo` does not accept repetition;
- Macros belong to a specific party;
- the Program has only one linear sequence;
- a Program Step references a Macro by id, not by a permanent snapshot;
- a Macro edit applies the next time the Macro starts, not in the middle of the current run;
- the Program runs Program Steps in order;
- a Program Step respects once, forever, X times and by time repetition;
- the whole Program respects once, forever, X times and by time repetition;
- the end of the Program is `Idle` by default;
- `Pause` waits for the current action to finish and keeps the position for `Resume`;
- `Stop` waits for the current action to finish and moves the pointer back to the beginning;
- a requirement failure puts the Runner in `Error` and exposes a message.

## 12. Recorded TODOs

- Persist Macros, Program and relevant state in save/load.
- Add `TransferItem` to Record Macro and the editor.
- Add advanced stop conditions, such as until holding X items.
- Consider groups/sub-blocks inside the Program when a linear sequence is not enough.
- Reopen the `Dungeon`/`EnterDungeon` design only after map automation, travel, gathering, encounters and HUD are closer to the final result.
