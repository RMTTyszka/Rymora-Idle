# Architecture overview - Rymora Land of Heroes

Created: 2026-05-23
Stack: Godot 4.6 + C# (.NET), Jolt Physics (3D disabled)
Project: `rymora-land-of-heroes/`

Business rules: `docs/rules/rpg-bible.md`
Legacy behavior reference: Unity project in `../Rymora Idle/`

---

## 1. Purpose

This document defines the architecture of Rymora Land of Heroes, built from scratch in Godot with C#. The legacy Unity code serves only as a reference for rules and behavior -- no code will be reused.

For each business rule, see the bible. For technical details per domain, see the specific files in `docs/architecture/`.

## 1.1 Prototype guideline

The prototype should aim to be as close as possible to the final result, even if that makes development slower.

Prefer:
- structures that can evolve into the final version.
- real adapters instead of throwaway simulations.
- provisional UI that follows the player's final flow.
- rules implemented in Core, not in demo scripts.
- configurable data when values are still pending.

Avoid:
- hacks made only to "see it working".
- temporary paths that must be thrown away soon after.
- duplicating rules in Godot to speed up visuals.
- creating behavior different from the final product without explicitly marking it as provisional.

When speed conflicts with fidelity to the final product, choose fidelity, as long as the scope stays small and verifiable.

---

## 2. Stack

| Layer | Technology |
|--------|-----------|
| Engine | Godot 4.6 |
| Language | C# (.NET) |
| Physics | Godot Physics 2D (default) |
| Rendering | Forward Plus (Godot 4 default) |

The project is 2D top-down. Two screens: map (exploration) and combat. There will be no 3D physics, 3D cameras or 3D meshes.

Current C# projects:

- `Rymora-Land-of-Heroes.csproj`: Godot adapter, scripts and scenes.
- `src/Core/RymoraLandOfHeroes.Core.csproj`: pure rules, no Godot.
- `src/Tests/RymoraLandOfHeroes.Core.Tests.csproj`: xUnit tests for Core.

---

## 3. Dependency rule

The architecture follows a one-way rule:

```
Core (pure C#) -> knows nothing about Godot
Godot adapters -> may call Core
UI -> presents state, captures intent, owns no rules
```

- **Core**: game rules, state, formulas. Zero references to Godot.
- **Godot adapters**: translate input, scenes, assets and physics into calls to Core.
- **UI**: presents Core state and sends player intents. Owns no game logic.

If a change puts a game rule inside an adapter, presenter, spawner or UI panel, the boundary must be revisited.

---

## 4. Domains

The system is split into these domains:

| Domain | Responsibility | File |
|---------|-----------------|---------|
| **World** | Map, terrain, regions, navigation, map encounters | `docs/architecture/world.md` |
| **Party** | Party, action queue, inventory, travel, gathering | `docs/architecture/party.md` |
| **Combat** | Combat instance, turns, cooldowns, target, damage, effects | `docs/architecture/combat.md` |
| **Hero** | Attributes, skills, properties, equipment, progression | `docs/architecture/hero.md` |
| **Content** | Catalogs of items, weapons, armor, monsters, encounters, terrain | `docs/architecture/content.md` |
| **UI** | Screens, panels, input, context menu, HUD | `docs/architecture/ui.md` |
| **Data** | Save/load, configuration, persistent progression | `docs/architecture/data.md` |
| **Application** | Bootstrap, use cases, coordination between domains | `docs/architecture/application.md` |

No domain may import or depend on another domain at the Core code level. Communication between domains happens through Application or through events.

---

## 5. Architectural patterns

### 5.1 Pure Core vs Godot

- All code in `src/Core/` is pure C# (`.cs` files without Godot references).
- All code in `src/Godot/` is adapters, presenters and spawners that reference Godot.
- Core never references Godot. Godot adapters reference Core.
- Core doesn't use Godot types (`Vector2I`, `Node`, `Resource`, `Texture2D`). Use its own types such as `TilePosition` and `SpriteReference`; adapters convert them to Godot types.

### 5.2 Events

State changes in Core are propagated to Godot adapters through events. Adapters never call Core to "find out" whether something changed -- they react to events and query the current state.

### 5.3 Services and injection

Prefer static or per-scene singleton services for Godot adapters. Core uses pure instantiable classes. Godot + Core services are composed in the bootstrap.

### 5.4 Assets and conversion

Godot assets (scenes, textures, resources) are loaded by adapters and converted into Core data. Core never touches Resources, preloads or file paths.

---

## 6. Folder structure

```
rymora-land-of-heroes/
|-- docs/
|   |-- architecture/      # Technical documentation per domain
|   |   |-- overview.md (this file)
|   |   |-- world.md
|   |   |-- party.md
|   |   |-- combat.md
|   |   |-- hero.md
|   |   |-- content.md
|   |   |-- ui.md
|   |   |-- data.md
|   |   `-- application.md
|   `-- rules/
|       `-- rpg-bible.md
|-- src/
|   |-- Core/              # Pure C#, no Godot refs
|   |   |-- World/
|   |   |-- Party/
|   |   |-- Combat/
|   |   |-- Hero/
|   |   |-- Content/
|   |   `-- Application/
|   |-- Godot/             # Adapters, presenters, Godot-specific
|   |   |-- Adapters/
|   |   |-- UI/
|   |   |-- Spawners/
|   |   `-- Bootstrap/
|   `-- Tests/             # Tests (Godot or NUnit)
|-- assets/                # Art, audio, fonts
|-- scenes/                # Godot scenes (.tscn)
`-- project.godot
```

---

## 7. Bootstrap flow

1. Godot loads the main scene.
2. Bootstrap (Godot adapter) creates and configures the Core services.
3. Content loaders load the catalogs of items, weapons, armor, monsters, encounters and terrain.
4. The World adapter reads the tilemap and registers cities/regions.
5. The party registry is initialized with the scene's parties (or the save's).
6. The initial screen state is set to `Map`.
7. Presenters (camera, HUD, mini-map) sync with the Core state.

Details of the startup flow will be defined in `docs/architecture/application.md`.

---

## 8. Related docs

- `docs/rules/rpg-bible.md` - business rules (source of truth for design)
- `docs/architecture/world.md` - map, terrain, navigation
- `docs/architecture/party.md` - party, actions, inventory
- `docs/architecture/combat.md` - combat, turns, damage
- `docs/architecture/hero.md` - attributes, skills, progression
- `docs/architecture/content.md` - items, weapons, monsters
- `docs/architecture/ui.md` - screens, input, HUD
- `docs/architecture/data.md` - save, config
- `docs/architecture/application.md` - bootstrap, use cases
- `docs/architecture/tests.md` - test pattern and ObjectMother
- Legacy Unity project in `../Rymora Idle/` - behavior reference
