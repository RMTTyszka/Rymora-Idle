# World - Rymora Land of Heroes

Created: 2026-05-23
Business rules: `docs/rules/rpg-bible.md` (sections Terrain, Regions, Travel, Encounters)
General architecture: `docs/architecture/overview.md`

---

## 1. Purpose

The **World** domain covers everything related to the map, terrain, regions, navigation and map encounters. Its job is to provide an abstraction of the world to the rest of the system, without depending on Godot tilemaps.

World does not own:
- tilemap rendering
- the camera
- mouse input
- context menu UI

---

## 2. Map

The map is a 2D top-down hex grid. This is the final format chosen for the map. Heptagons don't tessellate the plane on their own and octagons need helper pieces; so the map uses hexagons.

Each cell combines three editable layers:

| Component | Description |
|-----------|-----------|
| TerrainLayer | Terrain type/visual biome and tile rules (Plain, Forest, Mountain, Volcano, Desert, Jungle, Swamp, Snow, Water, Ice, Hills, Road, Building, Place, Mine, Wall) |
| RegionLayer | Geographic region of the world (e.g. Grey Troll Mountain), defines the local chance and encounters by biome |
| ZoneLayer | Zone/sub-region inside the region (e.g. Edge, Slope, Peak), defines level and local chance modifier |


The map is loaded from three Godot `TileMapLayer`s configured with a hexagonal TileSet. The World adapter crosses the three layers per cell and converts them to Core data at startup.

Core coordinates use their own type, with no Godot dependency:

```csharp
public readonly record struct TilePosition(int X, int Y);
```

The Godot adapter converts the tilemap's `Vector2I` to `TilePosition` on input and does the reverse only for rendering.

### 2.1 Terrain

See `docs/rules/rpg-bible.md` for the full business rules.

Terrain is also used as the map's visual biomes. Each final terrain/biome type must have at least one configurable hex tile in the tile catalog. Visual variations can exist through different atlas coords, but must point to the same `TerrainType` when they have the same rules.

Core structure:

```csharp
public sealed record TerrainData(
    TerrainType Type,
    bool IsWalkable,
    float MoveSpeed,
    int Quality,
    int EncounterRateModifier,
    bool AllowsMining,
    bool AllowsWoodcutting,
    bool IsPlace
)
```

### 2.2 Regions

Regions group tiles and define:
- a single list of encounters, independent of terrain, with an optional chance for each one
- a local encounter chance modifier

Core structure:

```csharp
public sealed record RegionData(
    string Id,
    string Name,
    float EncounterProbabilityModifier,
    IReadOnlyList<EncounterTemplate> Encounters
)
{
    public IReadOnlyDictionary<string, double>? EncounterChances { get; init; }
}
```

Region config lives in a dedicated JSON so it's easy to balance without changing the map or code:

```json
{
  "id": "gray-troll-mountain",
  "name": "Grey Troll Mountain",
  "encounterProbabilityModifier": 0,
  "encounters": [
    { "id": "<guid>", "name": "Young Troll", "monsters": [{ "creatureId": "<guid>" }] }
  ]
}
```

### 2.3 Zones

Zones represent depth/sub-region inside the region. They define level and a local modifier, without defining a biome or an encounter list.

Core structure:

```csharp
public sealed record ZoneData(
    string Id,
    string Name,
    int Level,
    float EncounterProbabilityModifier
)
```

Zone config lives in a dedicated JSON:

```json
{
  "id": "deep",
  "name": "Deep",
  "level": 3,
  "encounterProbabilityModifier": 10
}
```

### 2.4 Current Godot adapter

Initial implementation:

- `src/Godot/World/WorldTileMapAdapter.cs` reads `TerrainLayer`, `RegionLayer` and `ZoneLayer` and creates `WorldState`.
- `WorldTileMapAdapter.ToTilePosition(Vector2 worldPosition)` converts the mouse position into a Core logical coordinate.
- `assets/data/world/terrain_tiles.json` maps `TerrainLayer` atlas coords to `TerrainData`, visual biome, provisional color and gatherable material.
- `assets/data/world/regions.json` maps `RegionLayer` atlas coords to region, local chance and its encounters.
- `assets/data/world/zones.json` maps `ZoneLayer` atlas coords to zone, level and local chance.
- `src/Godot/World/TerrainTileCodes.cs` holds only the provisional TileSet constants (`SourceId`, `TileSize`).
- Each terrain in `terrain_tiles.json` may list `sprites` (`res://` paths, edited in the terrain settings of the map editor with one blank row at the end). `src/Godot/World/MapSpriteLayer.cs` draws one of them on every tile of that terrain on the travel map: the pick depends only on the tile position, so a tile shows the same sprite on every run, and each sprite is scaled to fit inside the hex keeping its aspect ratio, then multiplied by its own scale. A sprite is a plain path (scale 1, the original format) or `{ "path", "scale" }` (`SpriteDefinition`, scale from 0.25 to 3.0, step 0.05 in the editor, where each sprite row has its own scale field; the editor writes the plain path while the scale is 1). The layer draws each sprite as a textured polygon cut at the hex outline, so a sprite never spills onto the neighbor tiles. The sprite art lives in `assets/art/terrain/` (`trees/`, `mountains/`), extracted from the author's brush files as dark ink on a transparent background.
- A place may have a `sprite` (a `res://` path in `places.json`, chosen in the place editor's General tab; `PlaceDefinition.Sprite`). The same layer draws it on the place's tile, scaled and cut like a terrain sprite (`sprite` is a path or `{ "path", "scale" }` too). While the selected party knows the place, that sprite replaces both the terrain sprite of the tile and the gold place marker; while the place is unknown the tile keeps the terrain sprite and no marker. A missing sprite file logs a warning and the tile keeps the terrain sprite and the marker.
- `assets/art/world/terrain_hex_atlas.png` holds the provisional visual atlas of the hex tiles, with no text or labels inside the hexes.
- The `color` of each terrain in `terrain_tiles.json` is the source of the tile colors: saving a terrain in the map editor repaints its tile in `terrain_hex_atlas.png` (and in `extra_terrain_hex_atlas.svg` for source 1) through `addons/rymora_content_editor/terrain_atlas.gd`. Do not recolor those tiles by hand.
- `assets/world/terrain_hex_tileset.tres` is the editable TileSet used by `TerrainLayer`.
- `assets/world/region_hex_tileset.tres` is the editable TileSet used by `RegionLayer`.
- `assets/world/zone_hex_tileset.tres` is the editable TileSet used by `ZoneLayer`.
- `scenes/bootstrap.tscn` links the three layers to the editable TileSets and has a starting map painted in the scene.

Flow to edit the map in Godot:
- Open `scenes/bootstrap.tscn`.
- Select `TerrainLayer` to paint biomes/terrain.
- Select `RegionLayer` to paint regions.
- Select `ZoneLayer` to paint zones/levels.
- Save the scene.
- When running the game, `WorldTileMapAdapter` crosses the three painted layers.

Visual rule for the atlases:
- Map hex tiles must not contain text, initials or labels drawn in the center.
- Each hexagon must fill the whole `96x96` TileSet cell, touching the expected tile edges so no transparent gap is left between neighboring tiles.
- Terrain, region and zone identification must come from `terrain_tiles.json`, `regions.json`, `zones.json` and the editing/debug tools, not from the tile art.
- Labels on the tile itself clutter the playable map and are forbidden even in provisional art.

The initial atlas coords mapping lives in JSON. The next step is to cover every biome/terrain in the enum, even with provisional art:

| Atlas coords | TerrainType |
|--------------|-------------|
| `(0, 0)` | Plain |
| `(1, 0)` | Forest |
| `(2, 0)` | Mountain |
| `(3, 0)` | Mine |
| `(4, 0)` | Building |
| `(5, 0)` | Wall |
| `(6, 0)` | Desert |
| `(7, 0)` | Jungle |
| `(8, 0)` | Swamp |
| `(9, 0)` | Snow |
| `(10, 0)` | Water |
| `(11, 0)` | Ice |
| `(12, 0)` | Hills |
| `(13, 0)` | Road |
| `(14, 0)` | Place |
| `(15, 0)` | Volcano |

This mapping stays provisional until there is a final tileset with metadata or a definitive map pipeline, but it isn't hardcoded in Core or in the world adapter.

---

## 3. Navigation

### 3.1 Pathfinding

Movement uses pathfinding on the hex grid:

- input: `origin (TilePosition)` and `destination (TilePosition)`
- output: `IReadOnlyList<TilePosition>` (waypoints to the destination, not including the origin)
- respects the terrain's `IsWalkable`
- blocks: `Wall` tiles

Implementation: A* over the hex grid. Optimizations (hex Manhattan distance, path cache) postponed.

### 3.2 Party movement

The Party follows the path tile by tile:

1. Core defines the path and the speed on the current tile.
2. The Godot adapter syncs the visual position and interpolates between tiles using the current action's progress.
3. On reaching each tile, Core checks for an encounter and pending actions.
4. If the terrain isn't walkable, the travel queue is cleared.

Presentation rules:
- Core keeps logical movement per tile.
- Godot interpolates visually between the current tile and the next waypoint.
- The action's progress (`CurrentTime / TimeToExecute`) moves the sprite gradually within the same logical step.
- Encounters and rules still trigger only when the party reaches the next logical tile.

### 3.3 Safe places

Only places can be marked as Safe (no encounters). Regions have no Safe flag. The Party never moves by itself when it dies: the player moves the spirit.

---

## 4. Map encounters

While traveling, on each tile covered:

1. Checks whether it is already in combat -> skips.
2. Checks whether it is dead -> skips.
3. Evaluation stays per tile; when a travel step completes, Application decides on that tile whether there is a safe reset or an encounter check.
4. If the current tile has an `IsSafe` place, there is no encounter and the accumulated travel time is reset.
5. The encounters that can happen on the tile come from the place's own list when it has one, otherwise from the region's list and the terrain's default list (see the pending rule in the bible about both existing). If there are none, there is no encounter on that tile.
6. Otherwise, computes the effective chance using `GameConfig.EncounterProbability` plus the accumulated travel time bonus, plus `region.EncounterProbabilityModifier` and `zone.EncounterProbabilityModifier`.
7. The code also supports applying `terrain.EncounterRateModifier` through `EncounterPolicy`, but the current shipped configuration uses `EncounterModifierMode.None` and leaves that modifier off at runtime.
8. If it passes, selects an encounter from those lists, honoring the chance configured for each one. On a tile without a place that has its own list (`WorldTile.TileEncounters`), `WorldState` first rolls `TileEncounterShare`% for that list; the rest follows the region and terrain rule.
9. Draws which creatures of the encounter take part (`EncounterCreatureDraw`: 94% one, 5% two, 1% all).
10. Starts combat through Application and resets the accumulated travel time.

### 4.1 Exploring a place with levels

A place holds `PlaceDefinition.Levels` (`PlaceLevel`: encounters and chances, `LevelModifier`, optional `Boss`, `Loot`). `PlaceDefinition.Encounters` is the first level's list, used by travel and gathering. Exploring meets only the place's encounters: `GameApplication.PlaceLevels.cs` reads the level of the run from `PartyActionState.Exploration` (`ExplorationProgress`: level index, victories, victories before the boss), picks the encounter with `WorldState.SelectExplorationEncounter`, or the level's boss once `ExplorationProgress.IsBossDue`, and starts the fight at the tile's Hazard (`ZoneData.Level`; a place has no level of its own) plus `LevelModifier`. A won fight of the run counts a victory; a won boss fight rolls the level's loot and moves to the next level (the last level stays). The countdown is drawn from `GameConfig.PlaceLevels` (`RollKind.BossCountdown`). The progress lives in the Explore action state, so stopping Explore (by hand or by the party's defeat) loses it; it is saved with the action (`ExplorationProgressSaveData`).

`GameConfig.EncounterProbability` is the global base encounter chance while traveling. `GameApplication` adds a linear time bonus based on the time traveled since the last reset, capped by `GameConfig.EncounterRampMaxBonus`, before calling `WorldState.ShouldTriggerEncounter`. `RegionData.EncounterProbabilityModifier` adjusts a specific region and `ZoneData.EncounterProbabilityModifier` adjusts the depth/sub-region. `TerrainData.EncounterRateModifier` exists in the model and can be applied according to `EncounterModifierMode`, but the config shipped today uses `None`, so the terrain modifier stays off at runtime.

---

## 5. Map actions

The map provides context for programming the selected party's action queue. The UI can show available actions based on the target tile, but the final execution decision belongs to Application/Core.

| Action | Terrain requirement |
|------|---------------------|
| Move | Any walkable tile |
| Mine | `AllowsMining == true` |
| CutWood | `AllowsWoodcutting == true` (Forest) |

The Godot adapter uses `TerrainData` and `terrain_tiles.json` metadata to present options and convert the click into a `TilePosition`. Programming must produce a `PartyActionRequest` for the party's queue, respecting the modes confirmed in the bible: once, repeat forever, repeat a set number of times or repeat for a set time.

Items passing between heroes is a manual action, not a programmable one.

Outside the current focus:
- `Dungeon`/`EnterDungeon` stays a late TODO.
- `Place` remains a special terrain/location on the map, but doesn't create a dungeon action while that design isn't picked up again.

---

## 6. Core data

### 6.1 WorldState

Central World state in Core:

```csharp
public sealed class WorldState
{
    // Map: access by coordinate
    public TerrainData GetTerrain(TilePosition position);
    public RegionData GetRegion(TilePosition position);
    public ZoneData GetZone(TilePosition position);

    // Navigation
    public IReadOnlyList<TilePosition> FindPath(TilePosition from, TilePosition to);
    public bool IsWalkable(TilePosition position);

    // Encounters
    public EncounterTemplate SelectRandomEncounter(TilePosition position);
    public bool ShouldTriggerEncounter(TilePosition position, float baseProbability, EncounterPolicy policy);
}
```

---

## 7. Critical flows

### 7.1 Program a map action

1. The Godot input adapter detects a click on the tilemap according to the approved programming flow.
2. Translates the pixel coordinate into a `TilePosition`.
3. Calls `WorldState.GetTerrain(position)`, `WorldState.GetRegion(position)` and `WorldState.GetZone(position)`.
4. Application/Core determine which actions are valid for the selected party, target tile and current state.
5. The UI presents action options, requirements, path and repeat mode without duplicating rules.
6. The player confirms the programming.
7. Application queues, replaces or changes the Party's queue according to the rule approved for this flow.
8. The Party starts the next action when the Core loop advances and the queue allows it.

### 7.2 Travel

1. The Party has a waypoint queue.
2. Core advances the Party to the next tile on the path.
3. On each tile: crosses terrain + region + zone.
4. If the tile has an `IsSafe` place, resets the encounter time accumulator and doesn't roll.
5. If there is no encounter available on that tile (place list, region list or terrain default), there is no encounter on that tile.
6. Otherwise, checks for an encounter using the combined per-tile chance, including the accumulated travel time bonus and the active region/zone modifiers.
7. The code also supports a terrain modifier through `EncounterPolicy`, but the shipped config leaves it off.
8. If one is found: the creatures that take part are drawn (94% one, 5% two, 1% all), Application starts combat and resets the time accumulator.
9. If it reaches the destination: next action in the queue.

### 7.3 Die and return

1. The Party dies in combat.
2. Core clears the action queue and the current action.
3. Nothing else happens automatically: the Party stays where it died and the player moves the spirit.
4. (The hero becomes a ghost - see the rules in the bible and hero.md)
