# Macro Full-Screen UI Design

Date: 2026-05-27
Status: approved in conversation; waiting for review of this file before the implementation plan.

## 1. Goal

Fix the Macros UI so it is not squeezed into the side HUD, does not cut off controls and can grow without breaking the screen.

## 2. Current Problem

The `Macros` tab is inside `UiLayer/Hud/Margin/Tabs`. The HUD has a fixed width and height. The control list grew, there is no overall scroll and part of the interface falls outside the visible area.

There are also separate windows for the Macro editor and the Program editor. This makes the experience fragmented and does not match the desired flow of opening one large Macros screen.

## 3. New Flow

On the left of the screen there is a narrow menu bar with icons. In v1 of this change, it has only the `Macros` item.

Flow:

1. The game opens showing the compact HUD/status.
2. The player clicks the `Macros` icon on the left edge.
3. The compact HUD/status is hidden.
4. A full-screen Macros modal opens.
5. The player edits Macros and the Program inside that modal.
6. The player closes the modal.
7. The compact HUD/status shows again.

## 4. Visual Structure

### 4.1 Left Bar

A bar fixed to the left edge of the screen.

Rules:

- shows only icons or compact buttons;
- at this stage it has only `Macros`;
- must not contain the editing UI;
- clicking `Macros` opens the full-screen modal.

### 4.2 Compact HUD/Status

The compact HUD/status stays separate from the Macros menu.

Rules:

- shows the party state, current action, next action, error and the `Play`, `Pause`, `Stop` buttons;
- is visible in the normal game;
- is hidden while the Macros modal is open;
- comes back when the modal closes.

### 4.3 Full-Screen Macros Modal

The modal covers almost the whole screen and sits above the map.

Rules:

- has a `Close` button;
- visually blocks the status screen while open;
- has a `ScrollContainer` so content is not cut off;
- contains the Macro list, recording controls, active Program and inner editors;
- does not depend on small separate windows to edit a Macro or the Program.

## 5. Modal Content

The Macros modal must contain:

- the `Record Macro`, `Save Recording` and `Cancel Recording` controls;
- the Macro name field;
- the party's saved Macro list;
- a panel/editor for the selected Macro with rename, action list, move/remove action, edit `MoveTo`, edit `Mine`/`CutWood` repetition;
- the active Program list;
- a Program panel/editor with add selected Macro, move/remove steps, edit step repetition and whole-Program repetition;
- all repetition controls: `Once`, `Forever`, `Count`, `Duration`.

## 6. Architecture

Godot stays a UI adapter.

Rules:

- Core does not reference Godot;
- the UI does not decide game validity rules;
- the UI calls `GameApplication` to record, edit and run;
- UI text validation may exist only to avoid parse crashes;
- modal state and HUD visibility live in the Godot adapter.

## 7. Documentation

Update `docs/architecture/ui.md` after implementing:

- document the left menu bar;
- document that `Macros` opens a full-screen modal;
- document that the HUD/status disappears while the modal is open;
- document that the Macro and Program editors live inside the modal;
- remove or adjust old notes about the `Macros` tab inside the HUD.

## 8. Tests And Verification

Check:

- .NET build without errors;
- Core tests keep passing;
- the Godot scene compiles;
- when possible, a headless Godot smoke run;
- if the documented Godot executable is still missing, record the limitation.

## 9. Out Of Scope

Do not implement now:

- menus other than `Macros`;
- save/load persistence;
- `TransferItem` in Macros;
- advanced conditions;
- groups/sub-blocks;
- Dungeon/EnterDungeon.
