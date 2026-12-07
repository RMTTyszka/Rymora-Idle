# Design - Progressive Travel Encounters

Date: 2026-06-02
Status: draft

## 1. Goal

Adjust travel encounters for the prototype v1 with these rules:

- a low, configurable base chance;
- terrain, region and zone modifiers keep affecting the chance;
- the chance grows with the party's continuous travel time;
- the accumulation resets after an encounter;
- the accumulation resets on entering a safe spot or town.

The flow stays tile-based in Core. The encounter check still happens when the party moves to the next logical tile.

## 2. Out of scope

- changing combat;
- changing the combat UI;
- adding dungeons;
- adding an in-game balance screen/config;
- reopening `EncounterInterval` as a separate system in this change.

## 3. Proposed behavior

Each party keeps an accumulated travel risk state.

- while the party runs `Travel` outside a safe spot/town, the accumulated travel time grows;
- on entering a new valid travel tile, the game computes the effective encounter chance;
- the effective chance adds up:
  - the global base chance;
  - the terrain modifier, following the current policy;
  - the region modifier;
  - the zone modifier;
  - the accumulated time bonus;
- the time bonus grows linearly per second of travel;
- the time bonus has a configurable cap;
- if the effective chance is below zero, it is clamped to zero;
- if the effective chance goes past the maximum allowed, it is clamped to one hundred.

v1 formula:

```text
temporalBonus = min(travelSecondsSinceReset * encounterRampPerSecond, encounterRampMaxBonus)
effectiveChance = clamp(baseEncounterProbability + terrainModifierAppliedByPolicy + regionModifier + zoneModifier + temporalBonus, 0, 100)
```

## 4. Accumulation reset

The risk accumulator must reset in these cases:

1. when an encounter starts;
2. when the party enters a safe spot tile;
3. when the party enters a town tile.

The accumulator does not reset:

- when a travel action ends without an encounter;
- when the terrain changes;
- when the region changes;
- when the zone changes.

This keeps the idea of growing danger when traveling a long time outside safe areas.

## 5. Technical structure

### 5.1 Core

Add a per-party encounter risk state in Core.

Minimal proposal:

```csharp
public sealed class PartyEncounterState
{
    public float TravelSecondsSinceReset { get; private set; }

    public void AddTravelTime(float deltaTime);
    public void Reset();
}
```

`Party` owns this state as part of the persistent runtime.

### 5.2 Config

To keep the change small, this slice does not refactor the config structure into a new block.

`GameConfig` keeps the current fields and gets two more flat values:

```csharp
public sealed record GameConfig(
    float EncounterProbability,
    float EncounterInterval,
    EncounterPolicy EncounterPolicy,
    float EncounterRampPerSecond,
    float EncounterRampMaxBonus,
    ...);
```

Rules of this slice:

- `EncounterProbability` stays the global base chance;
- `EncounterRampPerSecond` sets how much the chance rises per second of accumulated travel;
- `EncounterRampMaxBonus` sets the cap of the time bonus;
- `EncounterInterval` stays in the current model, with no new role in this change.

### 5.3 Application

`GameApplication` keeps doing the check in `ExecuteTravel`.

Flow:

1. the party moves one tile;
2. if the current tile is a safe spot/town, reset the accumulation and do not start an encounter;
3. otherwise, compute the effective chance with the time bonus;
4. roll the encounter;
5. if an encounter started, reset the accumulation;
6. if it did not start, keep the accumulation for the next tiles;
7. on each update while `Travel` is running and the party is traveling out of combat, add time to the accumulator.

Important requirement: time accumulation must reflect real travel time, not the number of tiles. If `Travel.ActionTime` changes, the risk per second stays consistent.

### 5.4 World

`WorldState` stays responsible for combining the current tile's modifiers and checking whether the area can create an encounter.

Decision of this slice:

- `WorldState.ShouldTriggerEncounter(...)` keeps existing;
- the method now receives the base chance already increased by the accumulated time bonus;
- `WorldState` keeps applying the terrain modifier through `EncounterPolicy`, adding region and zone, blocking safe spot/town and making the final roll.

## 6. Persistence

The save must include the per-party encounter accumulation state.

Changes:

- `PartySaveData` gets a numeric field `TravelSecondsSinceEncounterReset`;
- `SaveData.CurrentVersion` must be incremented, because the persisted format changed.

Save:

- `TravelSecondsSinceEncounterReset` per party.

Restore:

- on loading a save, the party resumes the same accumulated risk it had before.

Validation:

- do not allow a negative value.

## 7. Initial balance

v1 balance guideline:

- the base chance must be low;
- existing modifiers stay relevant;
- the time ramp must raise the risk noticeably, but not immediately;
- the cap must prevent explosive escalation.

This slice does not set final numbers in the documentation. The values live in `assets/data/game_config.json` and can be adjusted later.

## 8. Tests

Add or adjust tests to cover:

1. the effective chance grows with accumulated travel time;
2. the time bonus respects the cap;
3. the terrain modifier is still applied following `EncounterPolicy`;
4. region and zone modifiers still add up;
5. a safe spot blocks encounters and resets the accumulation;
6. a town blocks encounters and resets the accumulation;
7. a started encounter resets the accumulation;
8. the accumulation state goes into save/load;
9. save validation fails for a negative accumulation.

## 9. Impact on existing docs

Update after implementation:

- `docs/next-steps.md`;
- `docs/architecture/data.md`;
- `docs/architecture/world.md`;
- `docs/architecture/application.md`.

Also record that the old priority on `EncounterInterval` was postponed while v1 uses a per-tile check with risk growing over time.

## 10. Decisions closed in this design

- the encounter check stays per tile;
- the base chance must be low;
- terrain, region and zone keep affecting the chance;
- accumulation grows with time, not per tile;
- the v1 curve is linear with a cap;
- reset happens after an encounter;
- reset happens on entering a safe spot/town.
