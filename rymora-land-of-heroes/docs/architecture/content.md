# Content - Rymora Land of Heroes

Created: 2026-05-23
Business rules: `docs/rules/rpg-bible.md` (sections Items, Weapons, Armor, Materials, Monsters, Encounters, Quality)
General architecture: `docs/architecture/overview.md`

---

## 1. Purpose

The **Content** domain covers the catalogs of items, weapons, armor, monsters, encounters and terrain, and the conversion of Godot assets into data Core can consume.

Content does not own:
- the gameplay loop
- UI rules
- scene control

---

## 2. Catalogs

Core defines interfaces to access content data. Godot adapters implement those interfaces by loading Godot assets.

```csharp
public interface IWeaponCatalog
{
    WeaponTemplate GetWeapon(string name);
    IReadOnlyList<WeaponTemplate> GetAllWeapons();
}

public interface IMaterialCatalog
{
    MaterialItem GetMaterial(string name);
    IReadOnlyList<MaterialItem> GetAllMaterials();
}
```

---

## 3. Templates

### 3.1 WeaponTemplate

Repeated from hero.md to keep it in one place:

```csharp
public sealed class WeaponTemplate
{
    public string Name;
    public int Level;
    public WeaponSize Size; // Light, Medium, Heavy
    public WeaponDamageCategory DamageCategory;
    public float AttackSpeed;
    public float BaseDamage;
    public float SizeMultiplier;
    public float HitModifier;
    public float Penetration;
    public float CounterPotential;
}
```

### 3.2 ArmorTemplate

```csharp
public sealed class ArmorTemplate
{
    public string Name;
    public int Level;
    public ArmorCategory Category; // Light, Medium, Heavy
    public float Protection;
    public float Evasion;
}
```

### 3.3 MonsterTemplate

```csharp
public sealed class MonsterArchetype
{
    public string Id;
    public string Name;
    public IReadOnlyDictionary<SkillType, float> SkillBonuses;
}

public sealed class Race
{
    public string Id;
    public string Name;
    public bool IsHeroRace;            // races are for monsters by default; this marks hero races
    // attribute penalties are at most Race.MaxAttributePenalty (5); the constructor rejects more
    public IReadOnlyDictionary<AttributeType, float> AttributeBonuses;
    public IReadOnlyDictionary<PropertyType, float> PropertyBonuses; // any sign, no limit; PropertyRules.Unsupported rejected
}

public sealed class MonsterTemplate
{
    public string Name;
    public Race? Race;                 // optional
    public MonsterArchetype Archetype; // required
    public IReadOnlyDictionary<AttributeType, float> AttributeBonuses; // race + monster's own
    public IReadOnlyDictionary<SkillType, float> SkillBonuses; // archetype + monster's own
    public IReadOnlyDictionary<PropertyType, float> PropertyBonuses; // race + monster's own
}
```

`races.json` and `creatures.json` store the optional `propertyBonuses` (`{ "Protection": 2 }`, property names as in `PropertyType`). The content editor edits it in a "Properties" tab of the Races tab and of the Creatures Stats page, listing the properties `StatBonusFields.bonus_properties()` returns (all but Life, SpiritPoints, ValiantPoints and Reaction). A creature's `MonsterTemplate.PropertyBonuses` becomes `Creature.InnateBonuses` in `MonsterFactory`; a hero takes the bonuses of the race chosen at character creation (`CreatureCatalog.CreateHero`), as for attributes; heroes have no creature record.

`races.json` and `creatures.json` also store the optional `innateEffects` and `damageReactions`. An innate effect is `{ "effectId": "<catalog id>" }` or an inline `{ "name", "minimumDuration"?, "parts": [...] }`. A damage reaction is `{ "kind": "DamageTaken", "damageType", "percent" }` (positive weakness, negative resistance) or `{ "kind": "ApplyEffect", "damageType", "effect": <effect source as above> }`. `CreatureTraitsLoader` builds them. Weapons and natural weapons take an optional `element` (an element type, never a physical one); `powers.json` damage powers require `damageType`, and the damage parts in `effects.json` require `damageType`. The editor has a "Traits" page on the monster form and a section on the race form (`creature_traits_fields.gd`).

`MonsterTemplate.Rank` is a `MonsterRankProfile` and `MonsterTemplate.ExtraWeapons` holds one main-hand-only `EquipmentPool` per extra weapon (exactly `Rank.ExtraWeaponCount`; the constructor rejects abilities on a Normal monster and a wrong count). `MonsterFactory` rolls each extra weapon like the main hand and puts it in `Equipment.ExtraMainHands`. `creatures.json` stores `rank` (`Normal` when absent, `Superior`, `Elite`), `rankAbilities` (`["Area", "Fast", "ExtraWeapons"]`) and `extraWeapons`, a list of `{ "weapons": [ids] }` (a main-hand weapon drawn from the list) or `{ "natural": { "kind": "Weapon", "size", "damageCategory", "element"? } }`. A rank takes no room in an encounter: every creature counts as one and the number of creatures is not limited. The editor has the Type and ability fields in `monster_rank_fields.gd` (General page) and the extra weapons in `extra_weapon_fields.gd` (Equipment page, one `monster_slot_panel.gd` each).

A creature may have a `sprite` in `creatures.json`: a `res://` path, or `{ "path", "scale" }` when scaled (`SpriteDefinition`, the same format as a place sprite). It is chosen in the General tab of the monster form with the shared `sprite_field.gd` (also used by the place editor). `MonsterTemplate.Sprite` holds it and is read from the catalog; `MonsterFactory` does not copy it into the `Creature`, so saves never carry it. A creature has no sprite of its own, so the save has none either (the old `SpriteId` of a saved creature is ignored when an old save loads). The UI looks the sprite up in the catalog by the monster template id: `MonsterPortrait` (a framed square, the image fitted inside it times the scale, cut at the frame) shows it on the enemy panel in combat, at the top of the monster sheet and on each Bestiary row. A monster without a sprite looks as before; the Bestiary leaves an empty frame on those rows only when some row has a sprite, so the names line up. `SpriteTextures` loads and caches the images for the map and these portraits.

In `creatures.json`, `archetype` stores the archetype GUID (`monster_archetypes.json`) and the optional `race` stores the race GUID (`races.json`).

The optional `naturalGear` maps a slot name (`MainHand`, `Offhand`, `Head`, `Neck`, `Chest`, `Wrist`, `Hand`, `FingerLeft`, `FingerRight`, `Waist`, `Feet`) to its natural source, replacing the items of that slot (`equipmentPools`). Each value has a `kind`: `Weapon` (`size`, `damageCategory`; main hand or offhand), `Armor` (`category`; chest), `Shield` (offhand; `size` Light, Medium or Heavy, chosen in the editor, a shield without it gives nothing) or `None` (a natural piece with no stats; any slot except main hand and chest, and the offhand's empty option). The main hand only takes `Weapon` and the chest only `Armor`.

A weapon in `weapons.json` may set `twoHanded: true` (absent means one-handed). A shield is an `equipment.json` record with `slot: Offhand`, `kind: Shield` and a `size` (Light, Medium or Heavy; only shields have one), and its crafting takes 1, 2 or 3 materials by size, with no weight or quantity of its own.

### 3.4 EncounterTemplate

```csharp
public sealed class EncounterTemplate
{
    public string Id;
    public string Name;
    public int Level;
    public IReadOnlyList<CreatureTemplate> Monsters;
}
```

There is no encounter catalog. Every encounter belongs to the region, place or terrain tile that carries it: `assets/data/world/regions.json`, `places.json` and `terrain_tiles.json` each hold an `encounters` list (`id`, `name`, `monsters`) and an optional `encounterChances` keyed by the encounter ids of that same record. A monster slot stores `creatureId` (a reference to `creatures.json`, never a copy) and an optional `strategy` override. The encounter id is a GUID, unique across all records. A place keeps its encounters in `levels` instead: each level has `encounters`, `encounterChances`, an optional `levelModifier` (0 or more), an optional `boss` encounter and an optional `loot` list (`item`, `chance`, `quantity`, like a creature's `drops`). A place written before levels existed (with `encounters` on the place itself) loads as a single level, and the editor writes `levels` when it saves. A single map tile can also carry its own list in `assets/data/world/tile_encounters.json` (`x`, `y`, `chance`, `encounters`, `encounterChances`), loaded as `TileEncounterDefinition` and given to `WorldTile` as `TileEncounters`/`TileEncounterShare`. The tile's game level comes from `assets/data/world/zones.json`.

### 3.5 Material

```csharp
public sealed class MaterialItem
{
    public string Name;
    public int Level;
    public float Weight;
}
```

Metals: Iron (1), Bronze (2), Copper (3), Silver (4), Gold (5), Mythril (6)
Woods: Oak (1)

### 3.6 Item (generic)

```csharp
public sealed class Item
{
    public string Name;
    public int Level;
    public float Weight;
    public int Quantity; // for stacking
}
```

---

## 4. Loading

`JsonGameContentLoader` (`src/Godot/Content`) reads the JSON files of `assets/data` into DTOs, validates them and builds one `GameContent` with the runtime catalogs (`RuntimeWeaponCatalog`, `RuntimeMaterialCatalog`, `CreatureCatalog` and the others) that `BootstrapCoreFactory` hands to the Core.

`MaterialRegistry` (Core/Crafting) joins the material catalog with what the workshops process each material into, such as the ingot of each ore. A processed material has an id of its own (`ingot:<ore id>`), and a crafted piece is `<equipment id>:<material id>`, so an "Iron Longsword" is `<Longsword>:ingot:<Iron>`. Equipping a piece, restoring a save and weighing gear all find its material through this registry.

---

## 5. Content files

In the Godot editor, open **Content → Balance** to search and edit the global settings in `assets/data/game_config.json`. The editor validates the proposed settings before saving. The game loads them on the next launch.

Content files:
- `assets/data/content/weapons.json`
- `assets/data/content/equipment.json`
- `assets/data/content/materials.json`
- `assets/data/content/creatures.json`
- `assets/data/content/monster_archetypes.json`
- `assets/data/content/races.json`
- `assets/data/content/effects.json`
- `assets/data/content/powers.json`
- `assets/data/world/regions.json`
- `assets/data/world/zones.json`
- `assets/data/world/terrain_tiles.json`
- `assets/data/world/tile_encounters.json`
- `assets/data/world/places.json`
- `assets/data/content/items.json`
- `assets/data/content/house_types.json` (house types: name, `totalPerPart`, `minimumMaterialLevel`, `parts`, `storageWeight`, `workstations`, `allowsPlants`, `raisesAnimals`, `keptAnimals`, `gardenPlots`, optional `sprite`; the house costs and worths are in `game_config.json` under `houses`: `testSeconds`, `workstationTotal`, `unitWorth`, `gardenGrowthSeconds`, `gardenYield`, `stableUnitsPerHour`, `stableStock`; `furnitureSlots` limits the furniture)

`regions.json` defines region tiles, encounter chance modifier and the region's own encounters. `zones.json` defines zone tiles, level and chance modifier. `terrain_tiles.json` defines tiles/biomes, terrain rules and gatherable materials.

The equipment, material, creature, encounter, archetype, race, effect, power, region, zone and place catalogs use a GUID in `id`. The name is display only and can be changed without changing that identifier. The editor generates GUIDs for new records; references between catalogs store the GUID, not the name. In encounters, `creatureId` points to the creature; equipment pools and material references also store GUIDs. Default powers have `isDefault`, which ties a behavior to the respective GUID.

Because references use GUIDs, renaming content (for example, translating names to English) keeps saves working: on load, `SaveRestorer` takes the current names of materials, worn equipment and crafted equipment in inventories from the catalogs by id.

The current files were migrated to GUIDs. Saves from before the migration may contain old references and must be restarted.

Removing a power or an effect in the editor removes what refers to it (`power_removal.gd`, `effect_removal.gd`, over the shared `reference_cleanup.gd`, which lists every catalog that can hold a reference). A new catalog or field that can name a power or an effect must be added there, or the game refuses to load the reference left behind.

### 5.1 Content validation

`JsonGameContentLoader` validates the cross references before building the runtime catalogs. The bootstrap must fail early with a clear error when the JSON is inconsistent.

Current validations:
- a weapon referenced by a creature exists in `weapons.json`.
- a creature referenced by an encounter of a region, place or terrain exists in `creatures.json`.
- the chances of a record only name encounters of that record, and encounter ids are unique.
- a material referenced by a terrain tile exists in `materials.json`.
- a herb's `potion` and `elixir` name consumable items of `items.json`, and only herbs carry them (`LoadBrewRecipes`, which turns each into a `CraftingRecipe.Brew` for the Apothecary workshop: `alchemy.potionHerbs` herbs for a potion, `alchemy.elixirHerbs` for an elixir). Every herb that is not rare also has a seed the loader derives (`GardenSeed`: item `seed:<herb id>`, brewed from `alchemy.seedHerbs` herbs, priced `alchemy.seedPriceMultiplier` times the herb); nothing is registered for it and it is left out of the GUID check. An item marked `elixir` needs an `effect`. A consumable also takes `restoresLife` and `restoresSpiritPoints` (direct restoration, `ItemRestoration`). In the editor, `consumable_fields.gd` edits a consumable's restoration, effect, duration and elixir flag; the Items tab uses it, and the herb form shows one `brew_fields.gd` per brew (picker, `consumable_fields.gd` and the effect's parts with `effect_content_fields.gd`). The herb form writes those changes into the `items.json` and `effects.json` records it read and saves them after the material (`material_fields.save_brews`).
- terrain, region and zone atlas coords don't repeat.
- an effect a power applies exists in `effects.json`.
- a power that deals damage has a resistance.
- effect ids are unique, every effect has a positive minimum duration. The editor also keeps names unique.

### 5.2 Effects catalog

`effects.json` is an array of effects. It ships empty: effects are created in the Effects tab of the content editor.

```json
{
  "id": "guid",
  "name": "Slow",
  "minimumDuration": 30,
  "parts": [ { "kind": "PropertyModifier", "property": "AttackSpeed", "value": -10 } ]
}
```

- `minimumDuration` is in seconds and must be positive. Files saved with the old `nature` field still load; the field is ignored and removed on the next save.
- A part has a `kind`: `PropertyModifier` (`property`, `value`), `AttributeModifier` (`attribute`, `value`, in points), `Restriction` (`cannotAttack`, `cannotCastSpells`, `cannotUseTechniques`, `cannotHealOverTime`, `cannotBeDirectHealed`: booleans, false when missing), `DamageOnAttack` (`damage`) or `DamageOverTime` or `HealOverTime` (`mode`, `amount`, `intervalSeconds`; `mode` is `PercentOfMaxLife` or `Fixed`).
- `Life`, `SpiritPoints`, `ValiantPoints` and `Reaction` are rejected as modified properties.
- Strategy rules refer to an effect by its id.

### 5.3 Power fields

Besides the fields that existed before, a power has:

| Field | Meaning |
|---|---|
| `category` | `Technique` or `Spell`. |
| `behavior` | `Heal`, `GoblinPunch` (damage), `ApplyEffects` (only applies effects), `Meditate` or `Passive` (never cast; see below). |
| `testSkill`, `testAttribute` | The skill and attribute of the caster's test. Required when the power deals damage or applies effects. |
| `resistance` | The skill the target resists the power with: ResistSpells, Reflex, Military, Vigor or Awareness. Required when the power deals damage. Without it the power tests against the difficulty of the enemies' level. |
| `target` | `Caster` when the power can only be aimed at its caster. Absent (`Free`) when the strategy chooses. Not allowed on a power that deals damage. |
| `effects` | List of `{ "effectId" }` the power applies. |

| `bonusType` | Optional: `Innate`, `Magic`, `Equipment`, `Food` or `Furniture`. The type of bonus of the effects the power applies, which decides how they add up with the other effects (see `combat.md` 9.2). Missing means not chosen yet. Not allowed on a `Passive` power, whose effect is always Innate. |
| `passiveCategory` | `BattleStance`. Required on a `Passive` power, not allowed on any other. A `Passive` power has exactly one entry in `effects` and needs no casting time, cost, test, target or values; the editor lists passive powers in their own tab. |

A power in the catalog that needs a test but lacks the test fields is rejected on load. A cast in progress always reads its power from the current catalog.
