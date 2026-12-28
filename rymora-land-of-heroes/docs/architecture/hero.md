# Hero - Rymora Land of Heroes

Created: 2026-05-23
Business rules: `docs/rules/rpg-bible.md` (sections Heroes, Attributes, Skills, Properties, Equipment, Weapons, Armor, Progression)
General architecture: `docs/architecture/overview.md`

---

## 1. Purpose

The **Hero** domain covers creatures (heroes and monsters), attributes, skills, properties, equipment and progression by use.

---

## 2. Creature

Heroes, monsters and tamed animals are all `Creature`: every rule lives here or in `Combatant` and reads no kind. The application iterates `Party.Fighters` (heroes and animals) for creature rules (passive recovery, Rest, lasting effects, weight) and `Party.Members` only for what belongs to heroes (items, coins, actions, revival). The few kind differences are listed in the bible, section Creatures.

```csharp
public sealed class Creature
{
    public string Name { get; }
    public int Level { get; } // calculated from attributes + skills
    public float Life { get; set; }
    public float MaxLife { get; }
    public Attributes Attributes { get; }
    public Skills Skills { get; }
    public Properties Properties { get; }
    public Equipment Equipment { get; }
}
```

### 2.1 Level

```
Level = max(1, floor((average of the SkillCount highest skill points + average of the AttributeCount highest attribute points) / Divisor))
```

`Creature.Level` is this formula (`CreatureLevelConfig.LevelOf`, `creatureLevel` in `game_config.json`: 10, 3 and 10), worked out from `StatInstance.Points` (race included, equipment and effects not) at every read and never saved. Every creature takes the config at construction (`levelConfig`, default `CreatureLevelConfig.Default`): `MonsterFactory`, `CreatureCatalog.CreateHero` and `SaveRestorer` pass `GameConfig.CreatureLevel`. The level a monster is made at only picks its points and item levels. Saves no longer write `CreatureSaveData.Level`; the field of older saves is ignored on load.

### 2.2 MaxLife

```
MaxLife = lifeConfig.BaseLife + Vitality.GetValue(0) * lifeConfig.VitalityLifeMultiplier
```

`Creature.MaxLife` is this value (plus the Vitality of active effects) multiplied by `Rank.LifeMultiplier`, the rank multiplier of a Superior (2) or Elite (3) monster; heroes and Normal monsters multiply by 1.

`BaseLife` and `VitalityLifeMultiplier` must come from balance configuration. Values such as `100` and `10` are provisional, not final rule constants.

The formula runs at every query: `Creature` keeps its `LifeConfig` (the one of its template, `Creature.TemplateId`) and its Vitality points, never a computed maximum, so changing the rule or the template reaches every saved creature on the next load (Ramiro, 2026-12-15). Only the current life is saved, and it reads as at most the maximum.

---

## 3. Attributes

```csharp
public sealed class Attributes
{
    public AttributeInstance Strength { get; }
    public AttributeInstance Agility { get; }
    public AttributeInstance Vitality { get; }
    public AttributeInstance Wisdom { get; }
    public AttributeInstance Intuition { get; }
    public AttributeInstance Charisma { get; }
}
```

### 3.1 AttributeInstance

```csharp
public sealed class AttributeInstance
{
    public float Points { get; } // raw points
    public float GetValue(int challengeLevel); // effective value

    public void AddBonus(Bonus bonus);
    public void RemoveBonus(Bonus bonus);
    public bool TryGain(float challengeLevel); // progression by use
}
```

- Initial points come from `ProgressionConfig.InitialAttributePoints` (provisional value: 5).
- The divisor comes from `ProgressionConfig.AttributeValueDivisor` (provisional value: 5).
- Bonuses by type: Innate, Magic, Equipment, Food, Furniture.

### 3.2 Attribute roles

| Attribute | Role |
|----------|-------|
| Strength | Damage of Cutting and Thrown weapons |
| Agility | Hit of Piercing/Ranged/Thrown weapons, evasion |
| Vitality | MaxLife, hit of None and Smashing weapons |
| Wisdom | Catalyst damage |
| Intuition | Catalyst hit |
| Charisma | Mercantilism, future bard |

---

## 4. Skills

### 4.1 SkillInstance

```csharp
public sealed class SkillInstance
{
    public float Points { get; }
    public float GetValue(int challengeLevel);

    public void AddBonus(Bonus bonus);
    public void RemoveBonus(Bonus bonus);
    public bool TryGain(float challengeLevel);
}
```

- Initial points come from `ProgressionConfig.InitialSkillPoints` (provisional value: 5).
- The divisor comes from `ProgressionConfig.SkillValueDivisor` (provisional value: 5).
- Progression by use.

### 4.2 Skill list (34)

Alchemy, Anatomy, AnimalTaming, Archery, Armslore, Awareness, Blacksmithing, Carpentery, Fencing, Gathering, Healing, Heavyweaponship, Leatherworking, Lore, Lumberjacking, Magery, Mercantilism, Military, Mining, Parry, Reflex, ResistSpells, Skinning, Stealth, Swordmanship, SpiritSpeaking, Tactics, Tailoring, Vigor, Wrestling, Fishing, Prospecting, Tinkering.

Vigor is a resistance skill: techniques can be resisted with it (see `combat.md`, power test). Saves from before it existed load with Vigor at the initial points.

### 4.3 Categories

To be defined (postponed): combat, gathering, crafting, magic, survival, social, knowledge.

---

## 5. Properties

### 5.1 PropertyInstance

```csharp
public sealed class PropertyInstance
{
    public float Points { get; }
    public float GetValue(); // Points / 1 (divisor 1)
}
```

- Starts with 0 points.
- In v1, properties only go up through bonuses/equipment until the final decision on natural improvement.

### 5.2 Property list

Critical, Resiliense, Hit, SpecialHit, Evasion, PowerDefense, SpiritPoints, Life, ValiantPoints, Protection, Fortitude, AttackDamage, SpecialPower, AttackSpeed, CastingSpeed, CriticalDamage, ArmorPenetration, Reaction, Counter, Threat, LifeRegen, SpiritPointsRegen.

Functions of ValiantPoints, Reaction, Life: postponed.

### 5.2.1 Item level bonuses

`ItemLevelBonusRules` (`src/Core/Hero/`) is the single place that maps a slot to the bonuses an item gives for its level above 1: `BonusesOf(slot, item)` returns `PropertyBonus` and `SkillLevelBonus` entries. The amount per level comes from `ItemLevelBonusConfig` (`itemLevelBonuses` in `game_config.json`). Main hand and off hand values are the item's own stats for the actions made with it, not character bonuses, and stay out of the Property total. The other slots are character bonuses: `Creature.EquipmentBonus(property)` sums them as innate bonuses and `Combatant.GetProperty` adds them to the stored value and the effects (Hand gives SpecialHit); `Creature.MaxSpiritPoints` adds the `SpiritPoints` bonus (the Neck). The item stats are read at the action: `Creature.WeaponBonus(weapon, property)` gives a weapon's Hit, AttackDamage (the per-level amount times the weapon size's `DamageMultiplier`) and AttackSpeed (AttackSpeed in points, the last read by `Combatant.AttackSpeedBonusOf` for that weapon's cooldown; `Creature.AttackSpeed` gives the points-to-percent config), added only to the attacks made with that weapon (main hand or off hand); `Creature.OffhandBonus(property)` gives a catalyst's SpecialHit, added to the caster's total in the power test (`CombatInstance.Powers.cs`) on top of the character's SpecialHit; `Creature.OffhandSkillLevels(skill)` gives a shield's Parry levels, which feed Fortitude. A shield's Parry is `ShieldStats.ParryPerLevel` (fixed by `ShieldSize`, `src/Core/Content/ShieldStats.cs`) times its level, given from level 1 (`SlottedEquipmentInstance.ParryLevels`), and `Creature.ShieldHitPenalty` is the Hit its `ShieldStats.HitPenalty` takes from every attack of the bearer (a `shieldHitPenalty` term of the hit roll). A `SlottedEquipmentTemplate` of kind Shield carries its `ShieldSize`. `Equipment.Shield`, `WearBlockOf` and `CanWear` keep a shield and a `TwoHanded` weapon apart (`GameApplication.GetEquipBlock` tells the Inventory tab why Equip is off, and `EquipmentPool` refuses a natural or item shield with a two-handed main hand weapon). `EquipmentMaterialRule` gives a shield 1, 2 or 3 materials by size. `ArmorInstance.Protection` (category protection x level) replaces the fixed table value in combat, while `WeaponInstance.Penetration` stays the fixed value of the weapon's size (penetration and Fortitude are to be decided later). The hero status screen shows each equipped item's level and bonuses: main hand, off hand, hands and armor.

### 5.2.2 Innate bonuses of the race and the kind

`Creature.InnateBonuses` holds the property points given by the creature's race (read from `Creature.Race`, not copied) and, for a monster, by its own template (`MonsterTemplate.OwnPropertyBonuses`). They never scale with level; only the own part is saved (`CreatureSaveData.InnateBonuses`, absent when empty). `Combatant.GetProperty` adds `Creature.InnateBonus(property)` to the stored points, the equipment bonus and the effect modifiers, so every combat calculation sees it, `AttackSpeed` and `CastingSpeed` included. The hero status Properties tab shows the stored points plus this bonus.

### 5.2.3 Traits of the race and the kind

`Creature.Race` is a reference to the race of the content registry (Ramiro, 2026-12-15: a creature refers to its race and reads from it, it never copies it). `Creature.Traits` (`CreatureTraits`: innate effects and damage reactions) and `Creature.InnateBonuses` are derived from that race plus the creature's own (`OwnTraits`, `OwnInnateBonuses`, a monster's own template data) and are never saved. The save holds `CreatureSaveData.RaceId` and only the own data (`Traits`, `InnateBonuses`, absent when empty); `SaveRestorer.Restore(..., races)` resolves the id against the current content, so editing a race reaches every saved hero and monster. A race removed from the content leaves its creatures without race. See `combat.md` 9.1.1 for how combat uses them.

### 5.3 Confirmed roles

| Property | Role |
|-------------|-------|
| Critical | Critical chance |
| Resiliense | Reduces the chance of taking a critical hit |
| Hit | Chance to hit |
| Evasion | Chance to avoid attacks |
| Protection | Reduces damage |
| Fortitude | Reduces damage (physical toughness) |
| AttackDamage | Increases damage |
| AttackSpeed | Speeds up the cooldown |
| CriticalDamage | Percentage added to the critical multiplier (20 is +0.2) |
| ArmorPenetration | Reduces the target's effective protection |
| Counter | Counterattack chance |
| Threat | Aggro (being targeted) |
| LifeRegen | Speeds up the life recovery cycle, passive and Rest |
| SpiritPointsRegen | Speeds up the Spirit Points recovery cycle, passive and Rest |

Recovery over time (`Creature.AdvanceRecovery`, one method for both paces, `RecoveryConfig.Passive` and `RecoveryConfig.Rest`, as `RecoveryPace`; entry points `AdvancePassiveRecovery` and `AdvanceRestRecovery`): the elapsed time added to each cycle is `deltaTime x (1 + RegenSpeedConfig.BonusOf(points))`, so the progress stays in unspeeded seconds and a change of speed keeps it. `RegenSpeedConfig` (`recovery.lifeRegen` and `recovery.spiritPointsRegen` in `game_config.json`, `percentPerPoint` 2 each) turns points into a fraction with a floor of -99%. The points come from `Creature.PropertyWithoutEffects` out of combat and from `Combatant.GetProperty` (effects included) in combat. `GameApplication.AdvancePassiveRecovery` runs for the party's fighters (`Party.Fighters`: heroes and their animals) and, while the party fights, for the monsters (`Combatant.AdvancePassiveRecovery`); while the party rests at a Safe place, the Rest branch of `RunPartyActions` calls `AdvanceRestRecovery` for each fighter in place of the passive one (the Rest action only keeps its own time for its end). Each creature keeps one progress per pool (`LifeRecoverySeconds`, `SpiritRecoverySeconds`, saved as `PassiveLifeRecoverySeconds`/`PassiveSpiritRecoverySeconds`), shared by both paces. Saves written before these properties existed restore them with 0 points (`SaveRestorer.RestoreProperties`). No equipment slot gives them.

---

## 6. Equipment

```csharp
public sealed class Equipment
{
    public WeaponTemplate MainHand { get; set; }
    public WeaponTemplate Offhand { get; set; }
    public ArmorTemplate Chest { get; set; }
    // Head, Neck, Wrist, Hand, FingerLeft, FingerRight, Waist, Feet, Extra: postponed
}
```

`Equipment.Get(slot)` and `Unequip(slot)` read and take off a piece by slot; `Equipment.HeroSlots` lists the slots a hero wears gear in. `EquipmentCatalog` (`src/Core/Hero/`) turns a backpack stack into the piece it holds (`CreateInstance`: the stack id is `pieceId:materialKey`, the id crafting stores it under, and the level is the piece's level) and a worn piece into its stack (`CreateItem`). Both read the current templates and materials, so nothing is copied. `GameApplication.EquipItem`, `UnequipItem`, `GetEquipSlots` and `CanChangeEquipment` (`GameApplication.Equipment.cs`) use it. A slotted piece (`SlottedEquipmentInstance`) now carries its `Material` name like weapons and armor, so taking it off gives back the same stack.

### 6.1 Weapons

```csharp
public enum WeaponSize { Light, Medium, Heavy }
public enum WeaponDamageCategory { Smashing, Piercing, Cutting, Catalyst, None, Ranged, Thrown }

public sealed class WeaponTemplate
{
    public string Name;
    public int Level;
    public WeaponSize Size;
    public WeaponDamageCategory DamageCategory;
    public float AttackSpeed;
    public float BaseDamage;
    public float SizeMultiplier;
    public float HitModifier;
    public float Penetration;
    public float CounterPotential;
}
```

Weapon -> skill + attribute mapping:

| Category | Hit skill | Hit attribute | Damage attribute |
|-----------|---------------|-----------------|---------------|
| Cutting | Swordmanship | Strength | Strength |
| Piercing | Fencing | Agility | Agility |
| Ranged | Archery | Agility | Agility |
| Thrown | Archery | Agility | Strength |
| Catalyst | Magery | Intuition | Wisdom |
| None | Wrestling | Vitality | Vitality |
| Smashing | Heavyweaponship | Vitality | Strength |

### 6.2 Armor

```csharp
public enum ArmorCategory { Light, Medium, Heavy }

public sealed class ArmorTemplate
{
    public string Name;
    public int Level;
    public ArmorCategory Category;
    public float Protection;
    public float Evasion;
}
```

| Category | Protection | Evasion |
|-----------|----------|--------|
| Light | Lowest | Highest |
| Medium | Intermediate | Intermediate |
| Heavy | Highest | Lowest |

---

### 6.3 Hero creation

The player builds each starting hero from a `HeroDraft` (`src/Core/CharacterCreation/`): name, race, main-hand weapon and two `PointAllocation<T>` (attributes and skills). The allocation holds the distributed points only; it refuses a point above the per-stat limit or the budget. `CharacterCreationRules.CreateDraft` sets that limit to the maximum attribute or skill value of `characterCreation` minus the initial points, so the cap counts the initial points and leaves out the race.

- `CharacterCreationRules.Validate(draft, party)` returns `HeroDraftIssue` values: name missing, too long or taken (trimmed, case-insensitive), race missing or not a hero race, weapon missing or not for the main hand, attribute or skill points left unspent, an attribute at 0.
- `CharacterCreationRules.CanStart(party)` is true when the party has `HeroCount` drafts and none has an issue.
- `HeroFactory.CreateAttributes(race, allocation)` gives initial plus distributed points as the stat's base points and attaches the race bonus as a live source (`StatInstance.FollowBonus`, via `RaceAttributes.Follow`), so `Points` is base plus the current race bonus; this block has no floor, so character creation can see a 0. The race points are not limited by the cap. Every `Creature` follows, in its constructor (`FollowRaceAndKind`), its race's attribute points and its kind's attribute and skill points (`Creature.OwnStatBonuses`: a monster's archetype skill points plus its record's attribute and skill points, `MonsterTemplate.OwnAttributeBonuses` and `SkillBonuses`), and sets `StatInstance.Minimum` of every attribute to `AttributeLimits.MinimumPoints` (1). `MonsterFactory` rolls only the monster's own points. The save keeps the base points and the kind bonuses (`CreatureSaveData.OwnAttributeBonuses`, `OwnSkillBonuses`, refreshed from the current template by `SaveRestorer.RefreshFromTemplate`), and marks `PointsExcludeBonuses`; a monster or animal saved without it had its race and kind inside its points, and `SaveRestorer.TakeOutCopiedBonuses` takes them out once. `HeroFactory.CreateSkills(allocation)` gives initial plus distributed points.
- `EquipmentPool.WithMainHand(weapon)` swaps the template's main hand for the chosen weapon, keeping the standard material, the other slots and dropping any natural main hand.
- `EquipmentPool` takes `naturalGear`: a `NaturalGear` per slot (`NaturalWeapon` for the main hand or offhand, `NaturalArmor` for the chest, `NaturalShield` (with its optional `ShieldSize`) for the offhand, `NaturalPiece` for any slot except main hand and chest). `NaturalEquipment` (internal) holds which slots each kind fills and the instance it becomes: weapon, armor, a `Shield`-kind `SlottedEquipmentInstance` or a stat-less `SlottedEquipmentInstance`, with no material and no weight. `CreateEquipment(random, level)` instances every slot at exactly `level` (hero gear); `CreateMonsterEquipment(random, monsterLevel, MonsterMagicLevelConfig)` rolls the level of each slot, items and natural gear alike, with `MonsterMagicLevelConfig.Roll` (chances in hundredths of a percent, level 1 for what the table leaves over, never below 1, never above `MaxItemLevel`, 20). `MonsterFactory` uses the second one with `monsterMagicLevels` of `game_config.json`. The pool refuses a kind in a slot it cannot fill and a slot with both natural gear and items.
- `CreatureCatalog.CreateHero(draft)` (Godot adapter) builds the hero from the character creation draft alone: race, attributes, skills and the chosen main-hand weapon, with the game-wide life formula (`GameConfig.Life`) and no other gear. There is no "Hero" record in `creatures.json` (Ramiro, 2026-12-28) and a new hero has no `TemplateId`. Heroes start with no powers; `StartingKnowledge` is applied by the bootstrap.

---

## 7. Progression by use

Attributes and skills can gain points when used against a relevant challenge.

```
gainChance = f(currentPoints, difficulty)
```

- Higher chance when points are low (easier to learn).
- Lower chance when points are high (harder to improve).
- `TryGain(challengeLevel)` is called after each roll against a challenge.

Exact formula: postponed.

---

## 8. Death and ghost

1. The hero dies -> `Creature.Life = 0`.
2. A dead party stays where it died; the player moves the spirit.
3. The hero becomes a ghost:
   - can't act on the map.
   - can't gather.
   - can't enter combat.
   - must go to a place with a church to revive.
4. The dead party's body stays at the place of death for a limited time so items can be recovered. Planned, not implemented yet (`CorpseDecayTime` is reserved in `GameConfig`); today the hero keeps the items they carry and they travel with the spirit.
   - items not recovered in time: definition postponed.
5. When revived at the church, the hero comes back with exactly 1 life and 1 Spirit Point (`Creature.Resurrect`, the single path to revive) and goes back to normal.
