# Tests - Rymora Land of Heroes

Created: 2026-05-23
General architecture: `docs/architecture/overview.md`

---

## 1. Stack

Core tests use xUnit.

Commands:

```powershell
dotnet test RymoraLandOfHeroes.sln
dotnet build RymoraLandOfHeroes.sln
```

Rider should open `RymoraLandOfHeroes.sln` and discover the tests automatically.

---

## 2. Organization

Structure:

```text
src/Tests/
|-- Application/
|-- Balance/
|-- CharacterCreation/
|-- Combat/
|-- Hero/
|-- Party/
|-- World/
`-- ObjectMothers/
```

Each domain has its tests in its own folder. ObjectMothers are centralized in `src/Tests/ObjectMothers/`.

---

## 3. Scope Rule

Each test must check a single thing.

Allowed:
- one behavior per `[Fact]`.
- one main method/operation in the Act.
- one main result in the Assert.

Avoid:
- testing several rules in the same `[Fact]`.
- mixing complex setup inside the test.
- asserts on secondary state that belongs to another behavior.

If a rule needs to validate two effects, create two tests with the same ObjectMother or two separate scenarios.

---

## 4. ObjectMother

ObjectMother creates the test scenario.

The test calls the method under test. ObjectMother must not hide the main Act.

ObjectMother returns a scenario record containing only:
- `Input*`: inputs of the method under test.
- `Assert*`: object or key used to query the result.
- `Expected*`: value expected in the assert.

Example:

```csharp
var scenario = InventoryObjectMother.AddItemWithSameNameAndLevel();

scenario.InputInventory.AddItem(scenario.InputItem);

Assert.Equal(
    scenario.ExpectedQuantity,
    scenario.InputInventory.GetQuantity(scenario.AssertItemName, scenario.AssertItemLevel));
```

In this example:
- ObjectMother prepares the inventory with its initial state.
- `AddItem` stays visible in the test.
- The test checks only stacking by name and level.

---

## 5. Naming

Tests use descriptive snake_case names:

```csharp
[Fact]
public void AddItem_groups_items_by_name_and_level()
```

ObjectMothers use the `ObjectMother` suffix:

```csharp
InventoryObjectMother
PartyObjectMother
WorldObjectMother
```

Scenarios use the `Scenario` suffix:

```csharp
AddItemGroupingScenario
TravelUpdateScenario
```

---

## 6. Pure Core

Core tests must not depend on Godot.

Forbidden in `src/Tests` for Core tests:
- `Vector2I`
- `Node`
- `Resource`
- `Texture2D`
- any Godot namespace

Godot adapters will get their own tests later, separate from the Core tests.

---

## 7. Balance

`src/Tests/Balance/` measures game numbers by running the real Core combat. These tests only measure: they don't pin any
balance value or fail because of one.

- `WeaponDpsReportTests` generates `docs/balance/dps-by-weapon-size.md`: damage per second of each weapon size against each
  armor category, from level 1 to 20. The page is regenerated on every `dotnet test`; if the weapon or armor stats or
  `game_config.json` change, the table changes with them and shows up in the diff.

## 8. Content editor checks

`tools/*.gd` are GDScript checks for the content editor, run headless with Godot (`--headless --script tools/<check>.gd`).
A check that saves anything calls `Sandbox.enter()` (`tools/check_sandbox.gd`) first and `Sandbox.leave()` before it quits. The sandbox copies `assets/data` to `user://check_data/` and points `ContentFiles.data_root` to the copy, so the editor reads and writes the copy and never the real catalogs. A check also finds its records by structure, not by the name of a record, so renaming content does not break it. `balance_editor_check` needs the mono build of Godot, because the editor validates the configuration with the C# project.
