# Party - Rymora Land of Heroes

Created: 2026-05-23
Business rules: `docs/rules/rpg-bible.md` (sections Heroes, Hero Actions, Gathering, Inventory, Travel)
General architecture: `docs/architecture/overview.md`

---

## 1. Purpose

The **Party** domain covers party state, the action queue, inventory, travel and gathering progress, and the out-of-combat cycle. Each Party is a Core entity that evolves independently.

Party does not own:
- sprite rendering on the map
- the camera
- input

---

## 2. Party

### 2.1 Structure

```csharp
public sealed class Party
{
    public string Id { get; }
    public IReadOnlyList<Hero> Members { get; }
    public Hero? Leader { get; } // null when the party is empty
    public PartyActionQueue ActionQueue { get; }
    public TilePosition Position { get; set; } // current tile in Core
    public bool IsAlive { get; }
    public bool IsInCombat { get; set; }
}
```

- The v1 initial state may use 1 hero per Party.
- The model must support `0..N` heroes per Party, because heroes can change party and a party can end up without a hero.
- `Leader` is a shortcut to the first member when there is one.
- Position is the coordinate of the tile where the party is.
- The party has no inventory: each hero carries their own (`Creature.Inventory`). Coins belong to the party.

### 2.2 Life cycle

- Active party: runs actions, travels, gathers, meets monsters.
- Party in combat: pauses map actions, runs combat.
- Dead party: clears the queue, dead heroes become ghosts.

---

## 3. Action queue

### 3.1 Action types

```csharp
public enum PartyActionType
{
    Travel,
    Mine,
    CutWood,
    Hunt,
    Explore,
    Train,
    Craft,
    Fish,
    GatherHerbs,
    Prospect
}
```

### 3.2 End modes

The bible confirms four ways to program party actions: run once, repeat forever, repeat a set number of times or repeat for a set time. The current structure covers count, item quantity and time; the final UI/Application flow still needs to define how to represent infinite repetition without ambiguous behavior.

```csharp
public enum PartyActionEndType
{
    ByCount,        // run N times
    ByItemQuantity, // run until having N of the item
    ByTime          // run for T seconds
}
```

### 3.3 Structures

**Request** (intent, immutable):

```csharp
public sealed class PartyActionRequest
{
    public PartyActionType ActionType { get; }
    public PartyActionEndType EndType { get; }
    public float TimeToExecute { get; } // time between executions
    public int? LimitCount { get; }
    public float? EndTime { get; }
    public string? ItemName { get; } // gathering, transfer, ByItemQuantity
    public int? ItemLevel { get; }
    public float? ItemWeight { get; }
    public int? Quantity { get; } // transfer
    public string? TargetPartyId { get; } // transfer
    public TilePosition? Destination { get; } // travel
    public IReadOnlyList<TilePosition>? Path { get; } // filled in by Application
}
```

**State** (runtime, mutable):

```csharp
public sealed class PartyActionState
{
    public PartyActionRequest Request { get; }
    public float CurrentTime { get; private set; } // progress up to TimeToExecute
    public float PassedTime { get; private set; }  // total elapsed
    public int ExecutedCount { get; private set; }
    public bool Started { get; private set; }
    public bool IsComplete { get; }
    public bool IsReadyToExecute { get; }
}
```

**Queue**:

```csharp
public sealed class PartyActionQueue
{
    public PartyActionState? Current { get; }
    public int PendingCount { get; }

    public void Enqueue(PartyActionRequest request);
    public PartyActionState? StartNextIfIdle();
    public void CompleteCurrentIfFinished();
    public void Clear();
}
```

### 3.4 Execution cycle

The cycle below describes execution after the action has been programmed. The UI can create immediate actions from the map or record Macros that later emit `PartyActionRequest` while the Program runs.

1. `StartNextIfIdle()` - if there is no current action, takes one from the queue.
2. `MarkStarted()` - starts counting.
3. `Application` checks whether the action can run (a living hero for travel/gathering; a transfer can run without a hero if the parties are on the same tile).
4. `AddProgress(deltaTime, performance)` - accumulates time.
5. `IsReadyToExecute` - when `CurrentTime >= TimeToExecute`.
6. `MarkExecuted()` - applies the effect, increments the count, resets CurrentTime.
7. `IsComplete` - checks whether `ExecutedCount >= LimitCount` (ByCount), `PassedTime >= EndTime` (ByTime), or the item quantity was reached (ByItemQuantity).
8. `CompleteCurrentIfFinished()` - if complete, moves on to the next one.

Current persistence:

- `ActionQueue.Current` and pending actions are saved.
- Partial progress (`CurrentTime`, `PassedTime`, `ExecutedCount`, `Started`) is saved.
- `PartyActionRequest` saves every field, including the computed path and `AutomationActionId`.

### 3.5 Party loop

The Party is updated by Application at regular intervals of game time:

```
if IsInCombat -> do nothing (combat handles it)
if dead -> do nothing (the player moves the spirit)
otherwise:
    if ActionQueue.Current == null -> take the next one
    if ActionQueue.Current.Started == false -> start it
    if ActionQueue.Current.IsReadyToExecute -> run travel/gathering/transfer
    if ActionQueue.Current.IsComplete -> clear it and take the next one
```

---

## 4. Macros and Program

Macros are saved per Party in `PartyAutomation`.

- A `Macro` has a name and an ordered list of `MacroAction`s: the same `PartyPlanStep` a plan has, and how it repeats.
- Every action a plan has can be recorded, Gossip included (one repeat per test) and Build (one repeat per test) and Deposit.
- `MacroAction.RepeatModes` depends on the step: actions that run in cycles (`RunsInCycles`) take every mode, Explore and Rest (`RunsForTime`) take a duration or forever, the others run once.
- Each Party has an active `Program`.
- The `Program` is a linear sequence of Macro uses.
- Each use references a saved Macro by `id` and defines its own repetition.
- Editing a Macro affects the next time that Macro starts while the Program runs.
- `ProgramRunner` controls the states `Play`, `Pause`, `Stop` and `Error`.
- `Pause` and `Stop` are cooperative: the current cycle finishes before the state changes. Explore and Rest have no cycle, so they end at once (`EndsForProgram`) and a resumed program runs only the time left.

### One way to run an action

`GameApplication.Actions.cs` is the only place that turns an action into work, for the player, a plan step and a macro action alike.

- Each action has one `StartOf...` method (`StartOfTravel`, `StartOfGathering`, `Sell`...) that checks it and returns an `ActionStart`: a request to queue, done at once, or refused with a reason. `StartOf(party, PartyPlanStep)` picks the method; plans and macros share the step, so there is no second translation.
- `StartStep` runs it for a plan or a macro; `StartManually` runs it for the player, who must have a free party.
- `FinishCurrentAction` ends an action; `GiveUpCurrentAction(party, reason)` skips one that can no longer be done. Both tell the plan and the program, which go on (`PartyPlan.SkippedSteps`, `ProgramRunner.SkipAction`).
- `StopPlanAndProgram` is only for a party that can't act at all, such as a defeated one.
- Gossip (`GameApplication.Gossip.cs`) is a cycle action like Craft: `StartOfGossip` queues a `PartyActionType.Gossip` request (`gossip.testSeconds`, the hero and the tavern id in `HeroId` and `ItemId`), `AdvanceGossip` takes one test per cycle (`HearGossip`) and records one macro repeat per test. Progress is kept per hero (`Creature.GossipProgress`, saved in `CreatureSaveData.GossipProgress`); the party reads the highest of its heroes, and `ShareWhatHeroesKnow` shares it, with the known places, when heroes join a party.
- A new action is added there once. A macro asks for one cycle at a time, so `Pause` and `Stop` act between cycles.

Current persistence:

- Automation saves the active recording, Macros, Program and Runner.
- Recording saves the id, the recorded actions and the next action counter.
- Program saves the global repetition, the steps and the next step counter.
- Macro actions save their step (`MacroActionSaveData.Step`). Saves with the former kinds of macro action are converted by `FormerMacroAction` (Core/Data).
- Runner saves the state, error, indexes, iterations, accumulated times, current action and execution id.

---

## 5. Inventory

### 5.1 Structure

Each hero owns an `Inventory`; the party only holds the coins.

```csharp
public sealed class Inventory
{
    public IReadOnlyList<Item> Items { get; }
    public float TotalWeight { get; }

    public void AddItem(Item item);
    public bool RemoveItem(string name, int level, int quantity);
}
```

### 5.2 Rules

- Items stack by `Name` + `Level`.
- `AddItem` adds the instance.
- `RemoveItem` removes by name, level and quantity.
- Each hero's inventory is saved with the hero as stacked items with name, level, weight and quantity.
- Weight limit: carrying capacity comes from Strength (`CarryingConfig`); see the Inventory section of the bible.
- Weight/slot limit: postponed.

### 5.3 Transfer between heroes

- `GameApplication.TransferItem` moves items from one hero to another, in the same party or another.
- Requires both parties to be on the same tile and neither to be in combat or traveling.
- It is a manual action only; there is no programmable transfer action.

### 5.4 Loot

- Combat loot is handed to the living heroes in order (`LootDistributor`) until the next unit would slow a hero down.
- What nobody can carry stays on the ground at that tile for 600 seconds of play time (`LootGround`) and can be collected by a party standing there.
- Gathered and crafted items go to the hero the player picked (`PartyActionRequest.HeroId`; requests, plan steps and Macro gathering actions saved before heroes were chosen name none and belong to the leader).

---

## 6. Gathering

### 6.1 Mining

1. A `Mine` action is queued with `TimeToExecute` and `LimitCount`.
2. `TryMine()`:
   - checks that the current terrain == Mountain.
   - selects the material based on the tile's quality.
   - rolls `Mining` against the difficulty defined in `CollectionConfig` for the material's level.
3. `Mine()`:
   - on success: adds the material to the gathering hero's inventory.
   - increments the executed count.

### 6.2 Woodcutting

Same flow as mining, replacing:
- skill: `Lumberjacking`
- `TimeToExecute`: shorter than mining
- material: `Forest.GetMaterial()` (Oak currently)

### 6.3 Hunting

Same flow as mining, replacing:
- skill: `Skinning`
- terrain: `AllowsHunting`
- material: the raw leather of the zone's level (Hazard), decided by the tile each cycle as in the ore tables

`GatheringAction` (Core/Party) gathers, for each kind of gathering, the action, the skill and the material kind.

### 6.4 Animal Taming

Rules: `docs/rules/rpg-bible.md`, section Animal Taming. Code: `GameApplication.Animals.cs`.

- `PartyActionType.Tame` and `TrainAnimal` are local actions started from the activity list, the map click menu, plans and macros (`PartyPlanAction.Tame/TrainAnimal`). A request finishes through `FinishCurrentAction`, which completes the plan step and notifies the program, as gathering does. They are not `GatheringAction`s: they produce an animal or a level, not a material. They share the test (`_gatheringAndCraftingTests`) and the ambush roll (`RollGatheringAmbush`) with gathering.
- The animal is `Creature.Companion` (`TamedAnimal`: the creature and the terrain it was tamed on) of the hero who tamed it; the party limit is `Party.IsAnimalOwned`, checked when a tamed creature arrives (`AttemptTaming`: one the hero can't keep runs away, `ActivityEventKind.AnimalRanAway`), never to refuse Tame. It is saved inside its owner (`CreatureSaveData.Companion`) and fights as a `Combatant` with `IsCompanion` (`HeroCombatantSaveData.IsCompanion`).
- `RollEncounter` returns no encounter for the travel context when `IsProtectedByAnimal`; `RemoveFallenAnimals` runs when a combat ends.
- Content: `tamable` on a creature record, `tamableCreatures` (creature ids) and `tamableChances` (percent by creature id, same rule and `EncounterWeights.SelectIndex` as encounter lists) on a terrain record and on a region record (`TamableAnimals`, `TerrainData.Tamables`, `RegionData.Tamables`), `animals` in `game_config.json`. `WorldState.HasTamableAnimals` and `SelectTamableCreature` pick the region's list or, `secondaryPoolChance`% of the time, the terrain's, as `SelectRandomEncounter` does.
- `Creature.Sex` (null for heroes and monsters) is drawn in `AttemptTaming` (`DrawSex`, chance `AnimalConfig.FemaleChancePercent`), saved in `CreatureSaveData.Sex` and drawn once for tamed creatures without one by `GiveSexToTamedCreatures` in the `GameApplication` constructor. Shown with `EnumLabels.SexOf`.
- Training is allowed only at the finished house when its type has a stable (`CanTrainAt`, `StableHouseAt`; Ramiro, 2027-01-01). Training works on an `AnimalFocus` (a skill or an attribute; its id travels in `ItemId` of a request and in `TargetId` of a step) and fills `TamedAnimal.TrainingProgress`; a full bar (`GetAnimalTrainingGoal`) adds a point to the stat, the test is the master-lesson base (`_skillTests`, `SkillTestResult.Progress`). A combat is lost only when every combatant on the heroes' side, animals included, has fallen.

### 6.5 Mounts

Rules: `docs/rules/rpg-bible.md`, section Mounts. Code: `GameApplication.Mounts.cs`.

- A creature record with `mountSpeedPercent` (and `tamable`) is a mount: `MonsterTemplate.Mount` (`MountTraits`). The application reads it live from the catalog (`GameApplication(monsterOf:)`, `MountTraitsOf`), never from the save.
- The mount is `Creature.Mount` of its hero, a plain `Creature` with its own `Inventory`, saved inside the owner (`CreatureSaveData.Mount`, refreshed from its template on load like an animal). `Creature.PrioritizesMountInventory` is the hero's "Mount backpack first" choice; `ItemHoldersOf(hero)` gives where what the hero receives goes (gathering, `ProductHolder` for crafting, which takes its materials from `MaterialSourcesOf(hero)` through `CraftingOrder.PlanTakes`, `LootDistributor.Give(heroes, holdersOf, …)` for loot). `Party.ItemCarriers` (each hero then their mount) is used for selling, transfers, discarding and the backpack emptying step; `Party.Mounts` lists them.
- Weight and pace: `CarriersOf(party, mounted)` lists who carries what (a rider on its mount with `CarryingConfig.RiderWeight`, otherwise each hero, the animals and the mounts as cargo); `PaceOf` (the slowest carrier, a ridden mount times `MountTraits.SpeedMultiplier`) feeds `GetActionSpeed`, and `IsImmobile` stops travel and exploring. Only a travel request with `Mounted` rides (`Rides`). `Party.MountedMode`, `PartyPlan.Mounted`, `PartyPlanStep.Mounted` and `PartyActionRequest.Mounted` mirror Cautious mode.
- `KillMounts` runs in `HandlePartyDeath`. `ReleaseMount`, `CheckMountMove`/`GiveMount` follow the animal ones; UI: `HeroDashboardPresenter.Animals.cs` (Mount rows), `HeroInventoryPresenter` (mount backpacks, the choice), `PartyBoard/TamedTag.cs`. Editor: `monster_tamable_field.gd` (No / Animal that fights / Mount + speed), the region editor's Tamable creatures. Tests: `MountTests`.

### 6.6 House

Rules: `docs/rules/rpg-bible.md`, section House. Code: `Core/Housing` and `GameApplication.House.cs`.

- Content: `HouseType` (`assets/data/content/house_types.json`, loaded by `JsonGameContentLoader.LoadHouseTypes`, passed to `GameApplication(houseTypes:)`) and `HouseConfig` (`houses.testSeconds`, `houses.unitWorth` in `game_config.json`). Rules are read live from both; the save keeps only progress, deposits and what the house holds.
- State: `WorldState.House` (`PlayerHouse`: position, built type id, `HouseSite` in progress, `Storage` inventory, kept animals and mounts). `HouseSite` has one `HousePartSite` per part with its progress and its FIFO deposits. `WorldState.IsSafe` is true on a built house tile.
- Build is `PartyActionType.Build` (a cycle action, `PartyPlanAction.Build`, step `TargetId` = part, `HeroId` = builder): `StartBuilding` checks, `AdvanceBuilding` takes one `RollKind.Construction` test per cycle, records one macro repeat per test and ends the action when the part is full or has no unit left. `StartHouse` starts the first house or an upgrade.
- Deposit is an instant action (`PartyPlanAction.Deposit`, `DoNow` so macros record it): `TargetId` is `StorageDestination` or a part name, the amount options are the Sell ones (`UnitsToSell`). Keep and take animals and mounts are instant player actions.
- Building Charter (Ramiro 2027-01-01): `WorldState.HousePermits` (type ids, saved in `SaveData.HousePermits`), `PlaceDefinition.SellsHousePermits` (`sellsHousePermits` in places.json, "Royal Chancery" in the place editor), `HouseType.PermitPrice` (`permitPrice`, copper, null = not for sale). `PartyPlanAction.BuyPermit` (`TargetId` = type id) is an instant action like Deposit (`BuyPermit` in `GameApplication.House.cs`, `TryBuyPermit` by hand); `WhyCannotStartHouse` refuses a type without its charter. Identifiers say "permit", the game says "Building Charter".
- Save: `SaveData.House`; `SaveValidation.ValidateHouse`; `SaveRestorer.RestoreHouse` (kept creatures refresh from their template).
- UI: `HeroHousePresenter` (`scenes/hero_house.tscn`: Construction, Storage and Animals tabs), `DepositDialog`, `HeroDashboardPresenter.House.cs` (activity row, map menu), `HouseLabels`, map marker in `HeroTravelMapPresenter`/`MapSpriteLayer.ShowHouse`. Editor: "Houses" tab (`house_fields.gd` in `RecordEditor`) and the "Housing" section of the Balance tab.
- Furniture and workstations (`GameApplication.HouseFurniture.cs`, `GameApplication.HouseWorkstations.cs`): a furniture is an `ItemTemplate` with `Furniture` (`FurnitureBonus`: effect id and seconds; `furnitureEffect`/`furnitureSeconds` in items.json); it is placed with a Deposit step whose `TargetId` is `FurnitureDestination` into `PlayerHouse.Furniture` (an `Inventory`, limited by `HouseType.FurnitureSlots`). `PrepareRest` calls `RenewFurnitureBonuses` when a Rest starts: it removes the creature's `BonusType.Furniture` lasting effects (`LastingEffect.Bonus`, saved in `LastingEffectSaveData.Bonus`) and, at the house, gives those of the placed furniture. Workstations are `PlayerHouse.Workstations` (saved in `HouseSaveData.Workstations`), installed through a `HouseSite` whose `Workstation` is set (parts Carpentry and Blacksmithing, total `houses.workstationTotal`; `SiteRequirements()` gives the requirements of whichever site is in progress); `WorldState.GetWorkshops` adds them to the place's, so crafting needs no other change. `StartWorkstation` starts the site; Build and Deposit run as for a type.
- Garden (`GameApplication.HouseGarden.cs`, `Core/Housing/GardenPlot.cs`, `GardenSeed.cs`): `HouseType.GardenPlots` (only with `AllowsPlants`). Seeds are derived, not registered: `GardenSeed.TemplateOf(herb)` (id `seed:<herb id>`, `ItemUses.Seed`) for every herb that is not rare, added to the `ItemCatalog` by the loader with a `CraftingRecipe.Brew` (Apothecary, `alchemy.seedHerbs`) in `LoadSeedRecipes`; `ItemPricing` prices a seed as `alchemy.seedPriceMultiplier` times the herb; `GetSeedHerb` reads the herb from the id and `WorldState.FindHerb`. Planting is a Deposit step with `TargetId` `GardenDestination` (`PlantSeeds`: one `GardenPlot(herbId, seedLevel, plantedAt)` per free plot in `PlayerHouse.Garden`, saved in `HouseSaveData.Garden`). Ripeness and yield are read live from `houses.gardenGrowthSeconds`/`gardenYield` and `PlayTimeSeconds`; a plot only stores how many herbs were harvested and is removed when all were. `WorldState.GetEncounters`/`GetEncounterProbability` return none at the house.
- Harvest at the house (`GameApplication.HouseHarvest.cs`): `AdvanceGathering` is the normal one; `HarvestedHouseAt(position, action)` says when a gathering action takes its materials from the house instead of the tile (herb gathering at a garden, `PartyActionType.TendStable` at a stable) and `GetGatheringMaterialsAt`, `SelectGatheredMaterialAt`, `TakeFromHouse` replace the tile's. A passed test takes the unit from the house; nothing ready ends the action (`GiveUpCurrentAction`). The menus ask `OffersGathering`.
- Stable (`GameApplication.HouseStable.cs`): `MonsterTemplate.StableMaterials` (creature record `stableMaterials`, material ids resolved by the loader); `PlayerHouse.StableClocks` (creature id to the play time it makes materials from, saved in `HouseSaveData.StableClocks`, set by `KeepAnimal` (mounts make nothing), cleared by `TakeAnimal`, reset when the house becomes a stable). Units ready = `(now - clock) / (3600 / houses.stableUnitsPerHour)`, at most `houses.stableStock`; `CollectFromStable` moves the clock on one unit. `GatheringAction.Stable` (`TendStable`, skill Animal Taming, `collection.stableActionTime`) gives the materials; a material without a catalog level takes the creature's level.
- Tests: `HouseTests`, `HouseFittingsTests`.

---

## 7. Travel

### 7.1 Waypoints

- A Party can have several queued destinations.
- `WayPoints: Queue<TilePosition>`.
- On reaching a waypoint, it is removed from the queue.

### 7.2 Movement

1. Core defines the path through World (pathfinding).
2. The Party advances tile by tile each tick.
3. Speed depends on the current terrain: `1 * (moveSpeed / 100)`.
4. On reaching each tile:
   - checks for an encounter (if the place isn't Safe).
   - if there is an encounter, Application starts combat.
5. If the terrain isn't walkable, clears the queue.

---

## 8. Death and return

1. The Party dies in combat.
2. Core clears `ActionQueue` (Current + pending).
3. The Party stays where it died; the player moves the spirit.
4. Dead heroes become ghosts (details in `hero.md`).

## Rest outside a Safe place

`GameApplication.Rest.cs`. `CanRestAt(party, position)` is true at a Safe place or when `FindRestShelter` finds a shelter; `StartRestingActivity` and the plan step check it. `RestShelters.Plan(party, items)` (Core/Party/RestShelters.cs) reads the items of the catalog with a `RestShelter` (`ItemTemplate.Shelter`: `ShelterCoverage` Hero or Party, reductions at level 1 and 20, `ReductionAt(level)` straight line, clamped to 1..20) and returns a `RestShelterPlan` (cover = item id and the lowest level used, reduction, the units per carrier); one candidate per shelter item, the highest levels first, the best reduction wins (fewest units on a tie). The Rest branch of `RunPartyActions` calls `PrepareRest`: at a Safe place nothing; elsewhere, the first tick uses the plan up (`Consume`) and keeps its `RestShelterCover` in `PartyActionState.Shelter` (saved as `PartyActionStateSaveData.Shelter`, so a loaded Rest uses nothing more and reads the reduction from the current item). `AdvanceRest` steps the Rest to each `EncounterInterval` boundary of its `PassedTime`; `TryStartRestEncounter` then adds the interval to `EncounterSecondsSinceReset` (the Explore ramp, now shared and saved as `ExplorationSecondsSinceReset`), computes `GetEncounterBaseChance`, multiplies by `RestShelters.ChanceMultiplier` and rolls: on a place (`World.FindPlace(...).GetLevel(0)`) through `TryStartPlaceEncounter` (`EncounterContext.Exploration`, `SelectExplorationEncounter`, level modifier, no boss), elsewhere through `TryStartEncounter` with `EncounterContext.Travel`. `IsResting` replaces the old "Rest at a Safe place" test for skipping passive recovery. The activity list and the map menu show Rest outside Safe places with the shelter it would use (`HeroDashboardPresenter.Rest.cs`). Content: `items.json` fields `craftingMaterialKind`/`craftingMaterialQuantity` (any item; `CraftingRecipe.Item`, `LoadItemRecipes`) and `shelterCoverage`/`shelterReductionAtLevel1`/`shelterReductionAtTopLevel`; editor `item_crafting_fields.gd`, `item_shelter_fields.gd`. Tests: `ShelterRestTests`, `ShelterCraftingTests`.
