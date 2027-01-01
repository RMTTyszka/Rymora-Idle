# Idea bank — Rymora Land of Heroes

This file gathers ideas to look at in the future. An idea recorded here is neither an approved rule nor a task authorized for implementation. Game decisions remain the creator's; confirmed rules and pending decisions must be recorded in the [Rules bible](rules/rpg-bible.md).

The ideas below are not in priority order. When one of them enters planning or is implemented, update its status and record the relevant decisions in the rules documentation.

## World and exploration

### Return to movement across the map

- **Status:** future intent.
- **Idea:** return to moving characters across the map. In v1, the current focus is selecting the hero, the place and the actions through the interface.
- **Source:** conversation about the v1 focus.

### Vary monster levels within a location

- **Status:** possibility for the future.
- **Idea:** allow some randomness in the level of monsters found at the same location.
- **Pending decisions:** how the variation works and what its limits are.
- **Source:** conversation about monster levels and hero progression.

### Raise the level with exploration time

- **Status:** possibility for the future.
- **Idea:** consider raising the monsters' level according to exploration time at the location.
- **Pending decisions:** how time affects the level and what the limits are.
- **Source:** conversation about monster levels and hero progression.

### Dungeons

- **Status:** postponed.
- **Idea:** pick up the concept of dungeons and the action of entering a dungeon at a later stage.
- **Pending decisions:** how it works and when to implement it.
- **Source:** [Next steps](next-steps.md), section "Late TODO: Dungeon/EnterDungeon".

### Gods influencing the game

- **Status:** possibility for the future.
- **Idea:** today a church's god is only descriptive. In the future, the gods may influence the game more.
- **Pending decisions:** what each god changes and how.
- **Source:** conversation about replacing the city with merchants and churches.

## Strategies

### Discover strategies for specific encounters

After each combat, a skill still to be defined could unlock a custom strategy for that encounter. The more times the player faces the same encounter, the greater the chance of unlocking it. The chance formula is still to be defined.

### Learn conditions and values from masters

- **Status:** implemented. See the [Rules bible](rules/rpg-bible.md), section "Combat Strategy and Powers".
- **Conditions:** must be learned at different places in the world, from **Kansatsudō** masters.
- **Values:** must be learned from **Handandō** masters. The life percentage is one example of a value used today; others may include armor type and weapon type.
- **Location:** masters can be found at any location; it must be possible to configure which masters are available at each location.
- **Learning:** the player chooses one of the Powers offered by the master, pays for it and keeps training for the time needed to learn it, in an interaction similar to a shop.
- **Per-power settings:** each of the master's Powers has its own cost and learning time.
- **Source:** the creator's guidance on strategy conditions.

## Monsters

### Reveal the monster sheet through analysis

After each combat, a skill test could reveal more information about the monsters faced. The more times the player slays that type of monster, the greater the chance of advancing the analysis. The reveal follows this order.

1. Attributes
2. Skills
3. Powers
4. Weaknesses

The skill and the test formula are still to be defined.

## Powers

### Expand the power catalog options

- **Status:** possibility for the future.
- **Idea:** add options to the power catalog without requiring a script for each power, as new needs are defined.
- **Pending decisions:** which additional effects and options will be needed.
- **Source:** conversation about the power editor.

### Interrupt spells

- **Status:** possibility for the future.
- **Idea:** spells can be interrupted; techniques cannot.
- **Pending decisions:** what interrupts a spell and what happens to it.
- **Source:** conversation about splitting powers into techniques and spells.

### SpiritPoints as the power resource

- **Status:** possibility for the future.
- **Idea:** SpiritPoints work like mana: using a power consumes them.
- **Pending decisions:** how much each power costs, how SpiritPoints recover and what happens when they run out.
- **Source:** conversation about power buffs and debuffs (2026-12-08).

### ValiantPoints for instant powers

- **Status:** possibility for the future.
- **Idea:** ValiantPoints let the player make a hero use a power instantly.
- **Pending decisions:** how they are earned, how many a power needs and how the player triggers it.
- **Source:** conversation about power buffs and debuffs (2026-12-08).

### Reaction in the counterattack logic

- **Status:** possibility for the future.
- **Idea:** Reaction probably belongs to the counterattack logic. Today a counterattack is a percent chance (Counter + the main-hand weapon's counter potential) rolled when an attack misses.
- **Pending decisions:** what Reaction changes in the counterattack.
- **Source:** conversation about power buffs and debuffs (2026-12-08).

## Professions

### Herbs in Alchemy and Tailoring

- **Status:** possibility for the future.
- **Idea:** Alchemy uses herbs. Tailoring also uses herbs: it takes cloth and dyes it with herbs.
- **Pending decisions:** recipes, which herbs give which dyes/effects, and what dyeing changes.
- **Source:** conversation about the herbs from the materials spreadsheet.

### Throwing potions

- **Status:** possibility for the future (Ramiro, 2026-12-25: not to be implemented yet).
- **Idea:** "Potions" that are thrown at others. They always carry harmful effects; the potions a creature drinks are used only on itself.
- **Pending decisions:** how they are made, aimed and resisted, and their effects.
- **Source:** conversation about using items in combat (2026-12-25).

## Animals

### Breeding at the stable

- **Status:** possibility for the future (Ramiro, 2027-01-01: he wants a complex breeding system, not a simple one).
- **Idea:** animals kept at a house with a stable can breed and have offspring. Today raising animals only gives materials.
- **Pending decisions:** everything: who can breed, what the offspring inherit, how long it takes, how it relates to the animal limits of the house.
- **Source:** conversation about the stable (2027-01-01).
