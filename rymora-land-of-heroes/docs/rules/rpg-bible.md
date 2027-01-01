# RPG Rules Bible

## Purpose

This document organizes the business rules of the Rymora Idle RPG.

It records only information confirmed in the old prototype or decisions pending from the creator. No new rule should be considered approved because it is missing, implied or similar to another RPG.

This document does not describe the project's internal organization, tools, screens or technology. Those subjects belong in another document.

A natural, harmonious system (Ramiro, 2026-12-24, for the whole development): rules are general, not one rule per case. Something that works like an existing kind of thing follows that kind's rules automatically: Rest is healing over time, so whatever stops healing over time stops Rest; an effect does what it does in and out of combat; damage that takes life to zero kills, wherever it comes from. When an existing rule already answers a case, that rule applies and no new question or special case is made. A question to Ramiro is only for missing content or values, or for a case no existing rule covers.

## Creatures

Heroes, monsters and tamed animals are all creatures, and every creature rule applies to each of them through the same code (Ramiro, 2026-12-24, harmony rule): life and death, passive recovery and Rest, effects in and out of combat, properties and their bonuses, equipment and weight, powers and strategy. A tamed animal is a member of the party for every such rule: it rests with the party, carries effects beyond combat (an effect that kills it outside combat kills it for good, as in combat) and slows the party with its weight. A saved animal reads its kind (rank, race, traits, bonuses, life rule) from the current monster record, like a monster of a saved combat.

Level (Ramiro, 2026-12-25): every creature's level is the average of the points of its 10 highest skills plus the average of the points of its 3 highest attributes, divided by 10, rounded down, never below 1 (`creatureLevel` in game_config.json, Balance screen: both counts and the divisor). It is worked out at every read and never saved, so it rises as the creature trains. The points are the creature's own, race included; equipment and effects do not count (Ramiro, 2026-12-25: a temporary bonus never changes the level). The level asked for when a monster or animal is made (an encounter's place level, half the place level for taming) still gives its points (5 per level) and the level of its items; from then on its level is the calculated one, so a monster whose race or kind adds points can read a level above the one it was made at.

Passive powers (Ramiro, 2026-12-25): a passive power comes active when a creature is born with it or learns it, unless the creature already keeps an active power of that category; the player can turn the passive powers of a hero and of a tamed animal on and off (the animal's are on its owner's Powers tab). One active per category and switching only outside combat still apply. No monster of the content has two passive powers of a category: the content loader refuses it.

Attributes (Ramiro, 2026-12-25): no creature's attribute reads below 1 point, whatever its race, its bonuses or the effects on it take away (effects: Ramiro, 2026-12-28), in and out of combat. Every creature reads its race's attribute points and its kind's attribute and skill points (a monster's archetype and record) at every query and keeps only its own points, the ones it rolled, trained or was given (Ramiro, 2026-12-15 rule, now for monsters and animals too). Editing a race, an archetype or a monster record reaches saved animals and monsters in combat, and the points an animal gained in training or combat stay its own. Saves written before kept the race and kind inside the points of monsters and animals; they are taken out once on load.

The only differences between them are decisions of Ramiro:

- Only heroes revive at a church; a fallen animal is gone for good. Only heroes and their mounts hold items; only the party holds coins.
- A mount never fights (see Mounts).
- Training by use, combat defeat with the animal standing and the animal of a fallen hero: see Animal Taming.

## Status of the Information

Each rule should be read with one of these statuses:

- Confirmed: exists in the old prototype and must keep existing in the new RPG.
- Pending decision: needs a decision from the creator before becoming a final rule.
- Prototype inconsistency: exists in the old prototype, but needs correction, renaming or validation.

## Core Fantasy

Confirmed:

- The game's main fantasy is medieval fantasy.
- The player represents the adventurers themselves.
- The heroes are independent adventurers.
- The world's tone is classic medieval.
- The game has heroes.
- The game has monsters.
- The game has combat encounters.
- The game has travel across the map.
- The game has mining.
- The game has woodcutting.
- The game has inventory, equipment and materials.
- The game has terrain and regions.

## General Game Structure

Confirmed:

- The player controls groups called parties.
- The player selects one party at a time.
- When a party is selected, the player can control it and program its actions.
- The player can switch the selected party and go on controlling another party.
- Every party with at least one hero has a main hero.
- The game will have only three heroes until the end.
- A hero can join another hero's party.
- A party can have zero, one or more heroes.
- If a party has no hero, it stays idle.
- A party without a hero has no inventory (items belong to the heroes) and can only have its action programming adjusted.
- A hero can only leave a party when at the same location as the other party they will join. An empty party has no location (Ramiro, 2026-12-10): any hero can join it, and the party goes to where that hero is.
- Parties are managed on a Parties screen that shows every party side by side. The player drags a hero card onto another party to move the hero (Ramiro, 2026-12-10).
- Any hero can be picked up, whatever the parties are doing. The move is only validated when the hero is dropped: the parties must be at the same location (unless the target is empty), and neither can be in combat, traveling or training. A refused drop leaves the hero where they were and shows the reason (location first, then the busy party).
- A party can be left empty by dragging out its only hero; an empty party is a valid drop target.
- Each party's leader is shown on its hero card; any other living hero has a "Make leader" button, available under the same busy rules.
- When a hero joins another hero's party, they take their equipment and the items they carry.
- Items pass from one hero to another by hand, in the same party or another, when both parties are at the same location and neither is in combat or traveling.
- Map actions are programmed per party.
- Combat actions are programmed per hero.
- Each hero carries their own inventory; coins belong to the party. Items passing between heroes is a manual action only (it can't be programmed).
- The party can travel.
- The party can run queued actions.
- Party actions can be programmed to run once, repeat forever, repeat a set number of times or repeat for a set time.
- An action that can't be done, or can't go on, never blocks the next ones: the plan or the program passes over it and goes on (Ramiro, 2026-12-28; see Hero Actions).
- The idle part of the game consists of programming actions and letting the game run them.
- The party can enter combat while traveling.
- The party can gather resources from the terrain.
- A dead party loses its current actions. Nothing moves it automatically: the player moves the spirit.

## Heroes

Confirmed:

- A hero has a name.
- A hero has a level.
- A hero has current life and maximum life.
- A hero has attributes.
- A hero has skills.
- A hero has combat properties.
- A hero has their own inventory (see Inventory).
- A hero has equipment.
- A hero can be alive or dead.
- A hero can make basic attacks.
- A hero can use a main weapon.
- A hero can use an off-hand weapon when a weapon is equipped in the off hand.
- The player creates the three heroes at the start of a new game (see New Game and Character Creation). Each hero starts in its own party at the Starting place, with no powers.
- Heroes have a race.
- Heroes don't have a vocation, profession or archetype.
- Heroes don't have an origin, personality or alignment as a character rule.
- A hero's level doesn't go up directly.
- A hero's level is calculated from the points in attributes and skills, with the creature level formula (see Creatures).
- When a hero dies, they become a ghost.
- A ghost hero must go to a church to be resurrected at the cross.
- A creature that is resurrected comes back with exactly 1 life and 1 Spirit Point, whatever it had when it fell and whichever way it was resurrected (Ramiro, 2026-12-27; before, a hero came back with full life and kept the Spirit Points it had). `Creature.Resurrect` is the single path; today only the church uses it.
- When a hero dies, nothing happens automatically: the player chooses where the spirit goes.
- When a hero dies, the body will stay at the place of death for a limited time so the items can be recovered (Ramiro: a rule still to be implemented). Today there is no body: the dead hero keeps the items they carry and they travel with the spirit.

Confirmed:

- Death system: a dead party stays where it died and the player moves the spirit to a place with a church. The hero becomes a ghost and revives at the church. The body staying for a limited time, so the items can be recovered, is planned and not implemented yet (`corpseDecayTime` in game_config.json is reserved for it).

Pending decision:

- Define how long the body stays available for recovering items.
- Define what happens to items not recovered in time.

## New Game and Character Creation

Confirmed (Ramiro, 2026-12-10):

- The game starts on a title screen with "New Game" and "Continue".
- There is a single save. "Continue" loads it and is only available when a save exists.
- "New Game" with an existing save asks for confirmation first, because the saved game will be replaced.
- Starting a new game replaces the old save only when the player confirms the creation; going back from the creation screen keeps the old save.
- On a new game the player creates all three heroes at once. Each hero starts in its own party at the Starting place.
- For each hero the player chooses a name, a race (hero races only) and a starting main-hand weapon (any weapon of the catalog, made of iron like today's starting weapon).
- Every attribute starts at 5 and the player distributes 20 points among the attributes. An attribute's value is at most 15 before the race, counting the initial 5, so at most 10 distributed points can go into one attribute (Ramiro, 2026-12-10).
- The race bonus or penalty is applied on top and is not limited by the cap (a +2 Strength race with Strength at 15 gives 17). A race penalty is never more than 5 on one attribute.
- A hero's attribute is 5 + race bonus or penalty + distributed points. A hero cannot start while any attribute is 0, so the player must put points there (Ramiro, 2026-12-10). Once made, no attribute reads below 1, like every creature's (Ramiro, 2026-12-25).
- Every skill starts at 5 and the player distributes 50 points among the skills. A skill's value is at most 30, counting the initial 5, so at most 25 distributed points can go into one skill. All skills can receive points.
- All attribute points and all skill points must be spent for every hero before the game can start.
- A name is required, at most 50 characters and different from the other two heroes' names.
- Heroes start with no powers. The starting knowledge in game_config.json is applied as before.
- There is no appearance or portrait choice for now.
- The values (hero count, points to distribute, maximum attribute and skill values, name length) live in `characterCreation` in game_config.json.

Implementation choice (not a rule): names are trimmed and compared ignoring case.

## Attributes

Confirmed:

- Strength.
- Agility.
- Vitality.
- Wisdom.
- Intuition.
- Charisma.

Confirmed:

- Vitality increases maximum life.
- Strength takes part in cutting weapons and thrown weapon damage.
- Agility takes part in piercing weapons, ranged weapons and evasion.
- Wisdom takes part in catalyst damage.
- Intuition takes part in catalyst hit.
- Charisma exists as an attribute.
- Charisma is used with Mercantilism (shops, prices, negotiation).
- Charisma may be used for bard skills in the future (SpiritSpeaking and similar).

Confirmed:

- Final English names: Strength, Agility, Vitality, Wisdom, Intuition, Charisma.

Pending decision:

- Define the exact social interaction rules (Charisma + Mercantilism).
- Define bard skills and their relation to Charisma.
- Define minimum and maximum attribute limits beyond character creation.

## Skills

Confirmed:

- Alchemy.
- Anatomy.
- AnimalTaming.
- Archery.
- Armslore.
- Awareness.
- Blacksmithing.
- Carpentery.
- Fencing.
- Gathering.
- Healing.
- Heavyweaponship.
- Leatherworking.
- Lore.
- Lumberjacking.
- Magery.
- Mercantilism.
- Military.
- Mining.
- Parry.
- Reflex.
- ResistSpells.
- Skinning.
- Stealth.
- Swordmanship.
- SpiritSpeaking.
- Tactics.
- Tailoring.
- Vigor.
- Wrestling.
- Fishing.
- Prospecting.
- Tinkering.
- Persuasion.

Confirmed:

- Mining is used to mine.
- Lumberjacking is used to cut wood.
- Blacksmithing is used to craft equipment at the forge.
- Carpentery covers all wood crafting at the sawmill; there is no Bowcrafting (Ramiro, 2026-12-08).
- Swordmanship is used by cutting weapons.
- Fencing is used by piercing weapons.
- Archery is used by ranged and thrown weapons.
- Magery is used by catalysts.
- Wrestling is used by weapons without a damage category.
- Heavyweaponship is used by smashing weapons.
- Fishing is used to fish.
- Prospecting is used to prospect for gems.
- Tinkering is used to make rings, necklaces and bracelets at the jeweler.
- Tactics contributes to evasion.
- Parry contributes to fortitude.
- Armslore contributes to weapon damage.
- Persuasion uses Charisma for Gossip tests.
- SpiritSpeaking determines how many Spirit Points Meditate restores.

Confirmed:

- The skill identifiers keep the prototype spelling (Carpentery, Swordmanship, Heavyweaponship, Armslore) and the screens show the corrected labels: Carpentry, Swordsmanship, Heavy weapons, Arms lore.

Confirmed:

- The skill identifiers are Alchemy, Anatomy, AnimalTaming, Archery, Armslore, Awareness, Blacksmithing, Carpentery, Fencing, Gathering, Healing, Heavyweaponship, Leatherworking, Lore, Lumberjacking, Magery, Mercantilism, Military, Mining, Parry, Reflex, ResistSpells, Skinning, Stealth, Swordmanship, SpiritSpeaking, Tactics, Tailoring, Vigor, Wrestling, Fishing, Prospecting, Tinkering and Persuasion.

Confirmed:

- All 34 listed skills are in the first version of the game. Jewelcrafting was removed (Ramiro, 2026-12-24): jewelry is made with Tinkering, and older saves drop its points on load.
- Progression by use (confirmed earlier).

Pending decision:

- Define which skills are combat, gathering, crafting, magic, survival, social or knowledge skills.
- Define the skill limits beyond character creation.

## Properties

Confirmed:

Renamed (Ramiro, 2026-12-14): PowerAttack is now SpecialHit (increases the chance to land powers) and PowerDamage is now SpecialPower (increases the effect of powers after they succeed). Old saves still load with the old names.

- Critical.
- Resiliense.
- Hit.
- SpecialHit: increases the chance to land powers.
- Evasion.
- PowerDefense.
- SpiritPoints.
- Life.
- ValiantPoints.
- Protection.
- Fortitude.
- AttackDamage.
- SpecialPower: increases the effect of powers after they succeed.
- AttackSpeed.
- CastingSpeed.
- CriticalDamage.
- ArmorPenetration.
- Reaction.
- Counter.
- Threat.
- LifeRegen.
- SpiritPointsRegen.

Confirmed:

- Critical increases the chance of a critical hit.
- Resiliense reduces the chance of taking a critical hit.
- Hit increases the chance to hit.
- Evasion increases the chance to avoid attacks.
- Protection reduces damage taken.
- Fortitude reduces damage taken through physical toughness.
- AttackDamage increases attack damage.
- AttackSpeed speeds up attacks.
- CriticalDamage increases critical damage.
- ArmorPenetration reduces the target's effective protection.
- Counter increases the chance of a counterattack.
- Threat affects the chance of being chosen as a target.
- LifeRegen and SpiritPointsRegen (Ramiro, 2026-12-15; the names are provisional, he plans to change them): they speed up the recovery over time of life and of Spirit Points, passive and by Rest. Each is measured in points and each point speeds up its cycle by 2% (`recovery.lifeRegen.percentPerPoint` and `recovery.spiritPointsRegen.percentPerPoint` in `game_config.json`, separate values, editable in the Balance screen). The cycle time is divided by `1 + points x 2 / 100`; the bonus cannot go below -99%. They speed up Rest at a Safe place the same way (Ramiro, 2026-12-25: Rest is recovery over time like the passive one): with 0 points Rest keeps its pace. Each hero counts their own recovery, passive or by Rest, and switching between them keeps the progress of the cycle. A heal power or a heal over time effect is not affected. Effects, races and monsters can give them in points (they are not in the excluded list). No equipment slot gives them yet: it is not decided.

Confirmed:

- The identifier keeps the prototype spelling (Resiliense) and the screens show "Resilience".
- CastingSpeed (Ramiro, 2026-12-15): it is measured in points and each point speeds up casting by 2% (`castingSpeed.percentPerPoint` in `game_config.json`, one value, separate from attack speed and editable in the Balance screen). The cast time is divided by `1 + points x 2 / 100`; effects modify it in points (Anxiety: -12 points, -24%). Meditate ignores it.

Pending decision:

- Define the final meaning of SpecialHit.
- Define the final meaning of PowerDefense.
- Define the final meaning of ValiantPoints.
- Define the final meaning of Reaction.
- Define whether Life as a property increases maximum life, current life, regeneration or something else.

## Bonuses

Confirmed:

- There are bonuses of the following types:
  - Innate.
  - Magic.
  - Equipment.
  - Food.
  - Furniture.

Confirmed:

- Innate bonuses add up.
- Magic bonuses count only the highest bonus of that type.
- Equipment bonuses count only the highest bonus of that type.
- Food bonuses count only the highest bonus of that type.
- Furniture bonuses count only the highest bonus of that type. Furniture gives its bonus to heroes who rest in the house (see House).
- Bonuses have a value.
- Bonuses can have a start and an end.

Pending decision:

- Define whether this stacking rule will be kept exactly.
- Define whether negative bonuses follow the same rule.
- Define whether temporary bonuses expire in real time, game time, at the end of combat or by another criterion.

## Race and creature property bonuses

Confirmed (Ramiro, 2026-12-15):

- A race and a monster (creature record) can each carry bonuses and penalties to Properties, edited in the Races and Creatures tabs of the content editor. They are in points, the unit of each property (AttackSpeed and CastingSpeed in points, as for effects).
- The bonuses are fixed: they do not grow with the level of the monster or the hero.
- A penalty can be any size; there is no cap like the attribute penalty of 5 (Ramiro answered "pode" to negative values and did not ask for a limit).
- A monster's bonus is its race's bonus plus its own. A hero of a race has the bonus of that race, from creation on, whatever the race was for (hero race or not).
- These bonuses are innate bonuses: they add up with each other, with the Property's own points and with the equipment bonus (see Bonuses). Active effects add to the total on top, and each effect has its own bonus type (see "Bonuses of effects" under Effects and Conditions).
- They count in every calculation that reads the property: hit, evasion, protection, critical, attack and casting speed, powers and the rest.
- Life, SpiritPoints, ValiantPoints and Reaction cannot be given, the same properties effects cannot modify. (Ramiro answered "sim" to excluding these four; if SpiritPoints should be allowed, tell it.)
- The hero status screen shows the property points plus this bonus.

## Progression by Use

Confirmed:

- Attributes, skills and properties have points.
- Those points produce an effective value.
- Attributes and skills start with initial points: 5 in each attribute and 5 in each skill. At character creation the player distributes extra points on top of them (see New Game and Character Creation).
- Properties start with an initial value of zero.
- There is a chance of increase when a roll is made against a relevant challenge.
- The chance of increase depends on the current points and the difficulty.

Confirmed:

- Attributes use a higher difficulty than skills in the prototype.
- Skills use a lower difficulty than attributes in the prototype.
- The effective value is based on points divided by a modifier.

Confirmed:

- Progression by use will be kept.
- Attributes increase through use.
- Skills increase through use.

Pending decision:

- Define whether properties can improve naturally or only through bonuses/equipment.
- Define the final difficulty and progression values.
- Define whether there will be a progression limit.

## Skill Tests

Confirmed (2026-12-07):

- Every skill test uses the same roll: 1 to 100 + skill points + points of the skill's attribute.
- It passes when the total is greater than the difficulty: 50 + 10 x (the target's level - 1) (material, zone or other target of the test). A first level target has difficulty 50.
- Every 5 points equal 1 level, so a hero of the same level as the target always has a 60% chance (except in gathering and crafting tests, below).
- Lore tests of a lesson with a master use the difficulty of a first level target (50).
- Gathering and crafting tests (Ramiro, 2026-12-10, changing the rules above for them): 1 to 100 + 4 x (skill points + attribute points) against 120 + 40 x (the material's level - 1) (`skillTests.gatheringAndCrafting` in game_config.json). Crafting includes smelting, tanning and sawing. A hero whose skill and attribute are at the material's level (10 points per level) has a 20% chance, and every extra point adds 4%: level 1 material, 10 points 20%, 12 points 28%, 15 points 40%, 20 points 60%, 25 points 80%, 30 points 100%. Progression is unchanged: only a passed test rolls it, with the same chance and level gate, and nothing compensates the lower chance.
- Every other test (combat, powers, Stealth, the Lore test of a lesson with a master) keeps the formula above: 1 to 100 + points against 50 + 10 x (level - 1).
- Tests use the points directly, initiative included (Ramiro, 2026-12-26). Damage, powers, life and carrying still use the level (points / 5).
- Only a successful test tries to raise the skill and attribute used. A failure doesn't roll progression.
- Attribute of each skill (in `skillTests.attributes` in game_config.json): Mining, Lumberjacking, Blacksmithing and Carpentery use Strength; Stealth, Skinning, Leatherworking and Tinkering use Agility; Lore, Gathering and Prospecting use Wisdom; Fishing uses Intuition; Animal Taming uses Charisma.
- Gathering with a longer cycle has a higher chance to improve: the progression chance of the gathering test is multiplied by cycle duration / `collection.progressionReferenceTime` (3 s). This way every kind of gathering improves equally per second.
- Hit and evasion in combat also add the points (not the level) of skill and attribute. The attacker rolls 1 to 100; the defender does not roll: its total is always 50 + its points (`combat.defenseBase` in game_config.json). Only the winning side (whoever hits or whoever evades) tries to raise what it used.
- The same rule holds for every resisted test: the one who acts rolls the die, the one who resists has a fixed total of 50 + points.

## Life

Confirmed:

- Every hero has current life.
- Every hero has maximum life.
- Maximum life uses a fixed base.
- Vitality increases maximum life.
- In the prototype, each effective point of Vitality adds maximum life.
- A character is alive when their current life is greater than zero.
- When taking damage that would bring life below zero, life stays at zero.
- By default, a living creature of the party (a hero or a tamed animal) regains 10 life every 10 seconds while the party rests at a Safe place, and 1 life every 10 seconds outside Rest, including during combat. Both rates are configurable under `recovery`.
- Life recovery stops at maximum life. Rest and passive recovery cannot revive a fallen creature.
- Passive recovery does not stop in combat (Ramiro, 2026-12-15), so monsters recover life and Spirit Points passively during the fight too, with the same `recovery.passiveLife` and `recovery.passiveSpirit` cycle as heroes. The LifeRegen property speeds up the life cycle (see Properties). An effect that blocks regeneration stops the passive life recovery of the monsters as well.

Pending decision:

- Define the final base life value.
- Define how much Vitality increases maximum life.
- Define whether Life also changes maximum life.

## Inventory

Confirmed:

- An inventory has items.
- Items can be grouped by name and level.
- Items have a name.
- Items have a level.
- Items have a weight.
- Items can be added.
- Items can be removed by quantity.
- Each hero carries their own things: the inventory belongs to the hero, not the party.
- When a hero changes party, they take their equipment and the items they carry.
- Heroes at the same location can pass items to each other, in the same party or another, when neither party is in combat or traveling.
- The Inventory view shows all three heroes' inventories. Drag a stack onto another hero's inventory to transfer it. An invalid drop leaves the items with the sender.
- A regular drag picks up the whole stack. Shift-click opens the quantity selector. Ctrl-click picks up one unit. Right-click picks up half the stack, rounded up.
- Coins still belong to the party.
- Identical items stack by name and level.
- Loot (combat drops) goes to the living heroes in order, each taking units until the next one would slow them down. What nobody can carry stays on the ground at that place for 600 seconds of play time and can be collected by a party standing there.
- Gathered items and crafted items go to the inventory of the hero the player picked to gather or craft (Ramiro, 2026-12-20).
- A hero can discard items from their inventory, except locked ones.
- Emptying a backpack exists only as a step of a macro (Ramiro, 2026-12-23) or of a plan (Ramiro, 2026-12-28); the player has no action that does it. The step carries conditions (stack level above/below, stack weight above/below, minutes in the backpack more/less than, units above); a stack must meet all the marked ones, and each time the step runs it throws away, from every hero of the group, the matching stacks except locked ones. The player adds the step while recording a macro, from the Macros screen (`Review recording`): marking the conditions and pressing Add step records the step without throwing anything away. In a plan, `Add empty backpack` asks for the same conditions. Macros already saved with the step keep working.

Weight limit (confirmed):

- Carrying capacity comes from Strength, with a simple formula: capacity = base + Strength x value per point (values in `game_config.json`, under `carrying`).
- Worn equipment counts toward the carried weight.
- At 80% or more of capacity the creature is slowed.
- Above 100% of capacity the creature can't move.
- Being slowed affects everything: travel, exploration, gathering, crafting, training and combat.
- The weight rule is a creature rule (2026-12-25, harmony rule): in combat it slows every fighter, monsters included, and a party moves at the pace of its most burdened member, its animal and its mounts included (a mount carries its rider on a mounted trip; see Mounts).
- Gathering and crafting stop when the next item would take the hero above 100%.
- The weight of each weapon and piece of equipment comes from its catalog entry; a crafted item weighs what the equipment's entry says.

Implemented and kept (Ramiro, 2026-12-08: the code is right):

- If a hero in the party is slowed, the whole party moves and acts at that hero's pace; if a hero can't move, the party can't travel or explore.
- Slowed makes everything take twice as long (`slowSpeedMultiplier` 0.5).
- When selling, each hero sells the items they carry. A sale names the hero who sells and how much (Ramiro, 2026-12-28), the same way done by hand, in a plan or in a macro:
  - Sell all: every unit the hero carries.
  - Sell units: X units, or what there is when the hero carries less.
  - Sell until keeping: whatever goes above X units, which stay in the backpack.
- Macros recorded before the hero was chosen keep selling the item from every hero of the party until a hero is picked in the macro editor.
- The game was reset: saves from before per-hero inventory are discarded.

Pending decision:

- Define a slot limit.

## Economy

Coins (confirmed):

- Four coins: copper, silver, gold and platinum. 100 copper = 1 silver, 100 silver = 1 gold and 100 gold = 1 platinum (`currency` in game_config.json: `copperPerSilver`, `silverPerGold`, `goldPerPlatinum`). Platinum is the highest coin; Ramiro asked for it on 2027-01-01 ("se baseia em outros rpgs e me proponha", Claude proposed, Ramiro: "ok").
- Money is never shown or typed as a bare number of copper (Ramiro, 2027-01-01: "sempre que passar de 100 unidades de uma moeda precisa contar 1 da outra, inclusive nas telas"). Every 100 of a coin count as 1 of the next one on every screen, message, log and history line, and in every price field of the content editor and the Balance screen. The amount is still kept internally as one whole number of copper. In the game the single formatter is `CurrencyConfig.Format`; in the editor the single field is `coin_field.gd` (`CoinField`: platinum, gold, silver and copper boxes, carrying over when it is left), used by item base prices, master prices, the Building Charter price and the selling base prices of the Balance screen.
- Coins are stored in copper and shown as "3 platinum 20 gold 5 silver 1 copper", leaving out the coins that are zero.

Sell price (confirmed):

- The price grows exponentially with level: kind base x factor^(level - 1) (`selling` in game_config.json).
- The factor is 1.5 per level (Ramiro, 2027-01-01, because high-level prices were absurd; before it was 100^(1/4), about 3.16, which made level 5 Gold ore worth 1 gold). Level 1 prices did not change; level 5 Gold ore is now worth 5 times its level 1 price (5 silver for ore at 1 silver). The factor stays editable in the Balance screen (`selling.levelGrowth`).
- Level 1 wood is worth 1 silver.
- Rare materials are worth 5x.
- Equipment is worth the material value x recipe quantity x multiplier. Jewelry adds its ingot, valued at the piece's level, to the value of its gems (Ramiro, 2026-12-24).
- A merchant can be marked to buy equipment.

Implemented and kept (Ramiro, 2026-12-08: the code is right):

- Equipment multiplier 1.5.
- Wood uses the same per-level factor as ore.
- Master prices in the editor are in copper.

- Level 1 prices, all on the same per-level curve (2026-12-07): ore 1 silver (100 copper); log and raw leather 375 copper; plank and timber 188 copper; tanned leather 750 copper; ingot 10 silver. A gathered material is worth 25 copper per second of gathering and a processed one is worth twice what it consumed, a rare one included: the ingot of a rare ore is priced from the rare ore (Ramiro authorized adjusting prices for balance).
- Each merchant mark covers the gathered material and the processed one: ore and ingot; wood (log, plank and timber); leather (raw and tanned).

## Equipment

Confirmed:

- There are equippable items.
- Every equippable item takes a slot.
- Confirmed slots:
  - None.
  - MainHand.
  - Offhand.
  - Head.
  - Neck.
  - Chest.
  - Wrist.
  - Hand.
  - FingerLeft.
  - FingerRight.
  - Waist.
  - Feet.
  - Extra.

Confirmed:

- MainHand holds the main weapon.
- Offhand can hold secondary equipment.
- Chest holds armor.
- Equipping an item replaces the previous item in that slot.
- Equipment is changed from the hero's Inventory tab on the Status screen (Ramiro, 2026-12-19). Equip wears one unit of a backpack stack; when two slots fit (a weapon in the main hand or the off hand, a ring on the left or the right finger) the player picks the slot. The piece that was worn there goes back to the hero's backpack, and Take off sends a worn piece to the backpack. The Status screen lists every slot a hero wears: Main hand, Off hand, Head, Neck, Armor (Chest), Wrist, Hands, Left finger, Right finger, Waist and Feet. Extra is not shown yet. Equipment can be changed only outside combat (Ramiro, 2026-12-19; anywhere else, traveling included). Which slot takes which piece is decided by the equipment rules above (`Equipment.CanEquip`); the screen adds no restriction of its own.

Pending decision:

- Define whether the Wrist, Hand, FingerLeft, FingerRight, Waist, Feet, Neck, Head and Extra slots will have items in the first version.
- Rules for a weapon or a catalyst in the Offhand (Ramiro, 2026-12-19: not now; an offhand weapon or catalyst gets no rule beyond what exists).
- Define whether there are attribute, level or skill requirements to equip.

## Shields

Confirmed (Ramiro, 2026-12-19):

- A shield is Offhand equipment (kind Shield) with a size: Light, Medium or Heavy. Its only stat for now is Parry, plus the Hit its size takes from the bearer.
- Parry levels = the size's Parry times the item level (`ShieldStats`, fixed by the size like weapon and armor stats, never editable): Light 1, Medium 3, Heavy 5 per item level. A level 1 shield already gives its Parry. A Parry level reduces each hit by 1 before armor (Fortitude), see Combat.
- Hit: a Light shield takes nothing, a Medium shield takes 5 points of Hit and a Heavy shield 10, from every attack its bearer makes (a term of the hit roll, shown as `shieldHitPenalty` in the roll journal).
- Balance basis (level 1, goblin-like hit of about 30, Fortitude about 3): the Parry gives roughly 4% (Light), 13% (Medium) and 21% (Heavy) less damage taken with medium armor, against 0%, 8% and 16% less damage dealt from the Hit penalty. Weapon damage grows with level and so does the shield, so the shares hold at higher levels.
- Crafting: like weapons, a shield takes 1, 2 or 3 units of material by size (Light, Medium, Heavy) and weighs half of the material used. Current shields are wooden (Timber): Buckler (Light), Medium Shield (Medium) and Body Shield (Heavy). The crafted name carries the wood, such as "Oak Buckler".
- A two-handed weapon blocks the shield: a weapon has a Two-handed flag set in the editor (no weapon is two-handed yet), and a hero cannot wear a shield with a two-handed main hand weapon nor wield one with a shield on (the Inventory tab disables Equip with the reason). A monster cannot have a shield and a two-handed main hand weapon, which the content refuses.
- A shield does not affect the counterattack.
- A weapon or a catalyst in the Offhand has no rule yet.

## Weapons

Confirmed:

- Weapons have a size.
- Confirmed sizes:
  - Light.
  - Medium.
  - Heavy.

Confirmed:

- Weapons have a damage category.
- Confirmed categories:
  - Smashing.
  - Piercing.
  - Cutting.
  - Catalyst.
  - None.
- Ranged and Thrown are not categories (Ramiro, 2026-12-15). Ranged is a weapon trait, next to Exotic.

Confirmed:

- Light weapons have the highest counterattack potential in the prototype.
- Medium weapons attack slower than Light and faster than Heavy.
- Heavy weapons have the highest armor penetration and damage multiplier.
- All weapons by size use a base damage range in the prototype.

Confirmed (Ramiro, 2026-12-07):

- A weapon's combat numbers are fixed in code, defined by size, and are not editable in the content editor.
- Values by size (`WeaponStats`):

| Size | Time between attacks (s) | Base damage | Damage multiplier | Hit | Penetration | Counterattack |
|---|---|---|---|---|---|---|
| Light | 5 | 13 | 1 | 0 | 0 | 15 |
| Medium | 10 | 13 | 2 | 0 | 1 | 10 |
| Heavy | 13 | 13 | 3 | 10 | 8 | 5 |

- Damage is fixed (no minimum/maximum range) and there is no attribute multiplier, as it already was in Godot.
- The balance of these values will be tested in a separate task.

Confirmed:

- Cutting uses Swordmanship to hit, Strength to hit and Strength for damage.
- Piercing uses Fencing to hit, Agility to hit and Agility for damage.
- Catalyst uses Magery to hit, Intuition to hit and Wisdom for damage.
- None uses Wrestling to hit, Vitality to hit and Vitality for damage.
- Smashing uses Heavyweaponship to hit, Vitality to hit and Strength for damage.

Confirmed:

- Final English names: Smashing, Piercing, Cutting, Catalyst, None.

Confirmed (Ramiro, 2026-12-15, see Damage types):

- A weapon deals damage of one type. Its physical type is its category when that is Smashing, Piercing or Cutting. A weapon can also have an optional element, set in the weapon record in the editor (and in a natural weapon), which replaces its physical type.
- A Catalyst weapon is used to cast spells, so the damage is the power's, and the weapon has no type of its own. A None weapon (unarmed) deals Smashing damage (Ramiro, 2026-12-15) and can carry an element like any weapon.

Pending decision:

- Define whether Catalyst represents staves, wands, magic foci or another item.
- Define whether None means unarmed, improvised or natural creature weapons.

## Armor

Confirmed:

- Armor has a category.
- Confirmed categories:
  - Light.
  - Medium.
  - Heavy.

Confirmed:

- Light armor has the lowest protection and the highest evasion.
- Medium armor has intermediate protection and evasion.
- Heavy armor has the highest protection and the lowest evasion.

Confirmed (Ramiro, 2026-12-07):

- Protection and evasion are fixed in code by category (`ArmorStats`), not editable in the editor: Light 3/10, Medium 5/5, Heavy 14/0.

Pending decision:

- Define whether armor affects travel speed.
- Define whether armor affects magic, stealth, gathering or other actions.

## Item level bonuses

Confirmed (Ramiro, 2026-12-14):

- Let n = item level - 1. A level 1 item gives nothing. This applies to every equipped item, on heroes and monsters, crafted or not, and to monster natural gear.
- Main hand and off hand values are not character bonuses: they are the item's own stats for the actions made with that item (a weapon for its attacks, a catalyst for powers, a shield for its defense). A character bonus comes from the other slots, which give Properties.
- Every action adds both, actively (Ramiro, 2026-12-14): a weapon attack adds the weapon's own value for its level to the hit and the damage, and also the character's Hit and AttackDamage Properties, which can come from many sources (powers, other items, and so on, following the bonus rules). A power test adds the catalyst's own value and the character's SpecialHit the same way.
- Each Property comes from exactly one slot type and is never repeated across slots. The one exception is the two ring slots, which give the same Property and add up.
- The bonuses of the other slots count as Innate bonuses for the Property total: they add up with each other and with other innate bonuses, and the "only the highest" rule does not apply to them. The item stats of the main hand and off hand are not part of the Property total.
- The amount per level is set under `itemLevelBonuses` in `game_config.json`; the values may be adjusted later.
- Per slot:
  - Weapon, in the MainHand or the Offhand: Hit +n and AttackDamage +2n, plus an additional +10n (both from the Unity project, kept as two configurable values); this per-level AttackDamage is multiplied by the weapon size's damage multiplier, Light x1, Medium x2, Heavy x3 (Ramiro, 2026-12-15), so it is 12n, 24n or 36n with the default values (Hit and AttackSpeed are not multiplied). These are not global Properties: each weapon's bonus applies only to the attacks made with that weapon, so an off-hand weapon gives the same bonus to its own attacks and the main hand weapon's bonus never helps them. The weapon's penetration is the fixed one of its size, whatever the item level. The weapon also gives AttackSpeed +n points, again only to the cooldown of that weapon (see Attack speed below). The weapon gives no Critical and no SpecialPower.
  - Chest armor: Protection is the category's protection times the item level; Evasion is the category's evasion plus n (flat).
  - Offhand, by item: a Shield (equipment kind Shield or natural shield) gives Parry levels from its size and its level (see Shields below; a Parry level is 1 damage reduction, Fortitude reads Parry as a level, points / 5). This is the shield's own stat for its defense, not a character Property. A Catalyst gives SpecialHit +n, the catalyst's own stat: it is added to the caster's total in the power test (the catalyst is what powers are cast with), on top of the character's SpecialHit, and is not part of the SpecialHit Property. A natural offhand set to None gives nothing; kind Other gives nothing.
  - Hands (gloves): SpecialHit +n, a character bonus that counts in the SpecialHit Property total.
  - Head: PowerDefense +n.
  - Neck: SpiritPoints +n, meaning the maximum Spirit Points rise by n. Equipping does not raise the current Spirit Points.
  - FingerLeft and FingerRight: SpecialPower +n each; the two rings add up.
  - Waist: Resiliense +n.
  - Wrist: Critical +n.
  - Feet: AttackSpeed +n points (Ramiro, 2026-12-14), a character bonus that speeds up every weapon.
  - Extra: nothing.
- SpecialPower applies only after a power succeeds and never helps land the test. It enters everything the power produces: the rolled amount (damage, heal and Spirit Point recovery, plain heals that make no test included), the points that scale effects (damage on attack, damage over time, heal over time) and the test margin that sets the effect duration.

Pending decision:

- Weapon penetration and Fortitude: Ramiro will decide later how they relate to the item level; for now penetration does not scale with level.
- Offhand weapon: no bonus yet (undecided).

## Quality

Confirmed:

- There are quality grades.
- Confirmed grades:
  - Poor.
  - Average.
  - Common.
  - Fine.
  - Good.
  - Superior.
  - Exceptional.
  - Excellent.
  - Wonderful.
  - Master.
  - GrandMaster.
  - Godlike.

Confirmed:

- Terrain has quality.
- Terrain quality defines a derived level.
- In the prototype, the terrain level is the quality's position on the scale plus one.

Pending decision:

- Define whether quality applies to items, materials, monsters, regions, buildings or only terrain.
- Define the final names of the quality grades.
- Define whether Godlike should exist in the final game.

## Materials

Confirmed:

- There are raw materials.
- Raw materials are items.
- Raw materials have a name, level and weight.

Confirmed:

- Rare materials are the ones marked "Rare" in the material editor (Rare Ore I to IV for now; other kinds will get rare
  materials too).
- Material names and levels come from Ramiro's materials spreadsheet (2026-12-07): ores, woods, fish, herbs and gems.
  Prices and difficulties stay the game's own (selling curve and skill test difficulty), not the spreadsheet's.
- The 20 common ores were renamed by level (Iron became Primordial Iron, and so on) and keep their weights. Level 12 has
  three ores: Scalding Platinum, Snow Mercury and Lightning Iron, all weighing 3. When mining rolls the level 12 ore, a
  second roll picks one of the three evenly. Rare Ore I to IV stay as they were.
- Oak became Dire Oak. Woods go from level 1 to 20, several per level, and all weigh 4 like the oak. Each wood has a
  color and an element (Physical, Fire, Ice, Electric, Acid, Sonic, Holy, Unholy, Arcane); the element has no effect yet.
- Fish are species in three stages: Young, Adult and Elder, from level 1 to 20, weighing 1.
- Herbs weigh 0.5 and have a color and the terrains where they grow (they have no level of their own, see the gathering
  rules), mapped from the spreadsheet's environments:
  mountains (Mountain, Hills, Peak), forests (Forest, Dense forest, Jungle), swamps (Swamp, Marsh), ice (Snow, Ice), arid
  lands (Desert, Caatinga), plains (Plain), waters (Water), volcanoes (Volcano) and deserts (Desert). Special herbs, such
  as Death Oregano (found in cemeteries), have no terrain yet.
- Gems go from level 2 to 18, weigh 0.5 and have a color.

Confirmed (gathering):

- Every terrain is configured in the editor: Allows mining, woodcutting, hunting, fishing and prospecting. Herbs grow on
  the terrains each herb lists.
- Every gathering action uses the same logic (2026-12-08): mining (Mining, Strength, 4 s), woodcutting (Lumberjacking,
  Strength, 15 s), hunting (Skinning, Agility, 15 s), fishing (Fishing, Intuition, 15 s), herb gathering (Gathering,
  Wisdom, 7.5 s) and prospecting (Prospecting, Wisdom, 15 s) roll among the three highest common material levels of their
  kind up to the tile's hazard level, 30% / 60% / 10% from the oldest to the newest (90% / 10% with two levels, 100% with
  one). Materials that share a level split its chance evenly.
- Herbs are the exception (Ramiro, 2026-12-08): a herb has no level in the catalog. Any herb that lists the tile's terrain
  can be collected there, all with the same chance, and the level of the collected herb comes from the tile's hazard
  level: the hazard level and the two below it (fewer near level 1), 30% / 60% / 10% from the lowest to the highest
  (90% / 10% with two levels, 100% with one). The same herb can be carried at several levels, each level its own stack.
  The collection test uses the herb's level, and the price follows the level on the usual curve. In Alchemy the herb's
  level sets the test's difficulty and the brewed item's level, not what the item does (Ramiro, 2026-12-24). Herbs in
  old saves keep the level they had.
- Rare herbs (Ramiro, 2026-12-08): there will be one rare herb per biome, marked "Rare" with its terrains in the editor.
  It is collected at the hazard level of the tile (any hazard from 1 to 20) with the usual rare chance (1%, taken from
  the highest level), and rare herbs of the same terrain share that chance evenly.
- A failed collection test gets a second chance (Ramiro, 2026-12-08): the cycle's material stays the same (Ramiro, 2026-12-10) and a new test is made against it. Only when both fail does the hero get nothing for that cycle.
- When the kind has a rare material for the hazard level, it takes 1% from the newest level. A rare material covers the
  hazard levels from the previous rare level up to its own (Rare Ore I, level 5, covers hazards 1 to 5). The percentages
  and the rare chance are in `collection` in game_config.json.
- Sell price follows gathering time: 25 copper per second of a cycle at level 1, then the selling curve. Fish and gems
  375, herbs 188.
- Merchants can buy fish, herbs and gems.
- Rings (Finger), necklaces (Neck) and bracelets (Wrist) are made from 3 gems and 1 ingot at the Jeweler, testing Tinkering with Agility (see Crafting and Economy).

Pending decision:

- Define the crafting uses of each material.

## Terrain

Confirmed:

- The map uses a 2D top-down hex grid.
- Heptagonal tiles will not be used as the map base.
- Octagonal tiles will not be used as the map base.
- Terrain has walkability.
- Terrain has movement speed.
- Terrain has quality.
- Terrain has an encounter modifier.
- Terrain has a level derived from quality.

Confirmed:

- Movement speed by type:
  - Forest: 70.
  - Plain: 100.
  - Mountain: 30.
  - Desert: 50.
  - Jungle: 60.
  - Road: 100.
  - Swamp: 40.
  - Snow: 50.
  - Water: 20.
  - Ice: 60.
  - Hills: 60.
  - Volcano: 30.

Confirmed:

- Each terrain/biome type must have a configurable hex tile.
- Beach and Mangrove each have their own terrain tile.
- Forest allows woodcutting.
- Mountain allows mining.
- Place may allow entering a dungeon in the future; `Dungeon`/`EnterDungeon` is postponed as a late TODO.
- Road uses Road speed.
- Plain uses Plain speed.
- Mine uses Mountain speed.
- Wall is not walkable.

Pending decision:

- Define all final terrain types.
- Define whether Desert, Jungle, Swamp, Snow, Water, Ice and Hills will exist on the starting map.
- Define whether Wall represents a wall, the map edge, an impassable mountain or another block.
- Define whether Mine will differ from Mountain.

## Regions

Confirmed:

- Regions have a name.
- Regions have a configurable encounter chance modifier.
- A region has a single list of encounters, independent of terrain. The encounters are simply added to the region.
- Region colors are automatic: the editor assigns a distinct color to each region and has no color field.

Confirmed:

- Zones have a name.
- Zones have a configurable level.
- Zones have a configurable encounter chance modifier.
- A map cell combines terrain, region and zone.

Pending decision:

- Define what a region represents in the world.
- Define whether regions have factions, events or special resources.

## Travel

Confirmed:

- A party can receive destination points.
- Those points form a travel queue.
- The party moves to the next point.
- When it reaches the point, that destination is removed from the queue.
- If the party tries to walk over invalid terrain, the trip is canceled.
- Movement speed depends on the current terrain.
- Cautious mode (travel and gathering): the party sneaks through the zone with a Stealth test against the zone's level, and its result sets the speed (`cautious` in game_config.json). Every living hero of the party takes the test and the worst result counts (Ramiro, 2026-12-28: "o PIOR resultado"). A dead hero does not take it and the tamed animal does not either, as in any test of the party's heroes (my reading from the base, told to Ramiro). Each test is recorded and can raise the hero's own Stealth as any test does.
- A living party can choose any walkable hex it can reach. It can travel there before learning about a place on that hex.
- The travel map is shown on the main screen, always visible when no other screen is open (Ramiro, 2026-12-23). It writes the name of every place the party knows under its tile. Clicking a tile on it opens a menu beside the click with what the party can do there (Ramiro, 2026-12-23): Travel, plus the activities of that tile (gathering, rest, exploring, ground loot, selling, taverns, Masters, workshops, revival). Picking one makes the party travel to the tile and perform it. It is the same Plan the dashboard builds (a Travel step followed by the activity, run at once), so an activity at a distant tile asks for its optional amount (cycles or seconds) before the trip, gathering asks for the hero, and Masters and workshops open their screen first and the plan runs when a step is picked there. A party already standing on the tile starts the activity directly, as the dashboard does. While the player is drafting a plan the menu adds steps to the draft instead of running them. Services (rest, selling, taverns, Masters, workshops, ground loot, revival, exploring) show only on a place the party knows or stands on, as when planning.
- The amount of a planned Gather, Train animal, Explore or Rest step is optional (Ramiro, 2026-12-23): left empty, the step goes on until the player stops it, exactly like the same action started outside a plan, and the plan shows "until stopped". Gathering and training the animal also end by themselves (full backpack, highest level) and the plan goes on, so other steps can follow them. Nothing can be added after an Explore or Rest step without a duration, because it never ends by itself (my choice, told to Ramiro; he can change it).
- The menu follows the rules of the dashboard buttons: a party that is traveling, training, in combat, running a Program or a Plan, or too heavy to move, can't take new orders (the rows are disabled); a spirit can only travel to a known church and revive there.

Confirmed:

- While traveling, the party can check whether an encounter happens.
- Encounters don't happen when the party is already in combat.
- Encounters don't happen when the party is dead.
- Encounters happen during the travel action.
- Encounters don't happen at a Safe place. A Rest outside a Safe place is the exception that rolls them (see Resting outside a Safe place).
- The encounter chance uses a base probability and the terrain modifier.
- The encounter chance can also be modified by the region.
- The encounter chance can also be modified by the zone.
- The base encounter probability while traveling must be configurable.

Pending decision:

- Define the final encounter check frequency.
- Define the final base encounter chance.
- Define whether a positive modifier increases or reduces encounters.
- Define whether weather, time of day, region or party level affect encounters.

## Hero Actions

Confirmed:

- Action types:
  - Travel.
  - Mine.
  - CutWood.
  - Hunt.
  - Fish.
  - GatherHerbs.
  - Prospect.
  - Explore (at a known, walkable place with exploration encounters).
  - Rest (at a Safe place, or anywhere with a sleeping bag or a tent: see Resting outside a Safe place).
  - Gossip (at a tavern; the player picks the hero who listens, see Place Knowledge and Gossip).
  - Train (with a master).
  - Craft (at a workshop).
  - Tame and Train animal (see Animal Taming).
  - Build (on the house tile, see House).
- Plans and macros offer the same actions (Ramiro, 2026-12-28): Travel, every action above, Sell, Deposit (into the house, see House), Loot, Revive, Use item and Empty backpack.
  - Gossip takes time like any other action (Ramiro, 2026-12-28: 20 seconds for now, `gossip.testSeconds` in game_config.json and the Balance screen), so plans and macros have it like every other action. It is an action that runs in cycles, one test per cycle: a plan step has how many tests (a step that names none takes one) and a macro repeats it by count.
- Running an action is the same thing whether a plan or a macro runs it (Ramiro, 2026-12-28): the same checks, the same time, the same result and, when it cannot run, the same reason shown to the player. Traveling always takes the time of the terrain.
- An action that doesn't work out is skipped and the plan or the program goes on (Ramiro, 2026-12-28: "normalmente se tento uma ação e nao deu certo, seja pq nao tem o item, ou ja tem oq precisa e etc, nos vamos deixar passar"). It covers every action and every reason: the item is missing or locked, no merchant there buys it, the animal is already at the highest level, the backpack is full, the party is too heavy to travel. The next steps are tried where the party stands. The plan marks the step as skipped and both show the reason.
- Only a party that can't act at all stops the plan and the program: a defeat, or no living hero.

Confirmed:

- An action can end by count.
- An action can end by item quantity.
- An action can end by time.
- Actions can have an execution time.
- Actions can record elapsed time.
- Actions can record the executed quantity.
- Actions can be queued.
- A party runs one action at a time.
- Map actions are programmed per party.
- Combat actions are programmed per hero.
- An action can be set to run once.
- An action can be set to repeat forever.
- An action can be set to repeat a set number of times.
- An action can be set to repeat for a set time.
- An action that can't be done, or can't go on, never blocks the next ones: the plan or the program passes over it and goes on (Ramiro, 2026-12-28; see Hero Actions).

Current detailing focus:

- Define the flow for programming map actions, from clicking the map until the party starts running.
- The flow must cover the existing actions: Travel and the gathering actions.
- `Dungeon`/`EnterDungeon` is not part of this focus and stays a late TODO.

Confirmed:

- Mining uses Mining.
- Woodcutting uses Lumberjacking.
- Hunting uses Skinning and gathers raw leather.
- Gathering is balanced by the time per material ready for crafting, and the ingot is the slowest (2026-12-07): ore has a 4 s cycle and 5 ores make 1 ingot (20 s); hunting has a 15 s cycle and 1 raw leather makes 1 leather (15 s); woodcutting has a 15 s cycle and 1 log makes 2 timbers (7.5 s each).

Hunting (confirmed 2026-12-07):

- New map action, enabled by terrain with "Allows hunting" (initially Plain, Forest, Dense forest and Hills).
- Leathers are `Raw Leather` + the level in Roman numerals (I to XX), weight 7.5, rolled like every other gathering action
  from the hex's Hazard (since 2026-12-08; before, only the leather of the Hazard's own level).
- 1 unit per successful test. It follows the same rules as mining (encounters, cautious mode, failures).
- No monster drops leather for now; in the future there will be monsters with special leather.
- A merchant with "Buys leather" buys raw and tanned leather.

Pending decision:

- Define whether actions can be canceled manually.
- Define whether a gathering failure consumes the full time.
- Define whether a gathering success always produces an item.

## Gathering

Confirmed:

- Mountain provides metals.
- Forest provides wood.
- Gathering difficulty depends on the material's level.
- The success chance uses the skill test (see Skill Tests) against the material's level, with the gathering and crafting formula (Ramiro, 2026-12-10): 1 to 100 + 4 x points against 120 + 40 x (level - 1), so a hero at the material's level has a 20% chance and each extra point adds 4%. This holds for every gathering: mining, woodcutting, hunting and skinning, fishing, herb gathering and prospecting.
- Mining gathers metals.
- Lumberjacking gathers wood.
- When an item is gathered, it goes into the inventory of the hero who gathers. The player picks that hero in a modal when starting the gathering (Ramiro, 2026-12-20); a party with a single living hero skips the question. The modal shows each hero's load and lists, greyed out and not pickable, a hero who can't carry any material the gathering can bring at that tile (the same weight check that ends a gathering; Ramiro, 2026-12-23). While drafting a plan every hero stays pickable, since the load changes before the step runs. A planned Gather step and a recorded Macro gathering store the hero. A hero who dies or leaves the party stops the gathering (a Macro or Plan step naming a hero who is gone fails).
- The game shows available gathering actions and cycle progress. Material names are revealed when collected. The list of possible materials and their selection chances are hidden from the player.
- Each successful Hunting cycle has a 20% chance to add one Wool alongside raw leather. Each successful herb gathering cycle has a separate 20% chance to add one Cotton alongside the herb. The extra material takes the level of the main reward and needs room in the gathering hero's inventory. The two chances are set under `collection` in `game_config.json`.

Confirmed:

- The material found depends on the hazard level of the tile and a random roll among the three highest levels up to it (see Materials).
- A higher hazard level gives access to higher-level materials.

Pending decision:

- Define whether a failed gathering can give experience even without an item.
- Define whether gathering wears out tools.

## Animal Taming

Confirmed (Ramiro, 2026-12-25):

- A hero tames an animal with the Animal Taming skill, tested with Charisma. Tame is a map action that follows the rules of Hunt: the gathering formula (1 to 100 + 4 x points against 120 + 40 x (level - 1)), a failed first test gets a second one in the same cycle, encounters can ambush the party, cautious mode works, and the progression chance grows with the cycle length like every gathering.
- The terrain record lists the creatures that can be tamed there (Tamable creatures in the terrain editor), and a region record can list its own on top of them (Ramiro, 2026-12-28; Tamable creatures in the region editor). Taming is available wherever one of the two lists is not empty and the tile has a level. With both lists, each taming picks one of them the way encounter lists are picked: the terrain's `encounterTuning.secondaryPoolChance`% of the time (10%), the region's otherwise. A creature can be listed only if its record has the Tamable flag; Ramiro creates the animals himself. Every successful test draws one creature of the list, by the chance each one has in the terrain (Ramiro wants rare animals): the same rule as the encounter lists, where a chance left empty shares what remains equally, and with no chance filled in every animal has the same chance. The percentages are set per animal in the terrain editor.
- The tamed animal's level is half of the place level (the level of the tile's zone, the Hazard), rounded down, never below 1. The test is made against that level.
- The cycle of taming is longer than Hunt's and the cycle of training is shorter than taming's. Both are in `animals` in game_config.json (30 s and 10 s are only starting values, Ramiro adjusts them), shown in the Balance screen, next to the highest animal level, 20.
- Training (Train animal action, Ramiro 2026-12-25) is focused: the player picks one skill or attribute of the animal (any of them) and trains it. It works like training with a master: every cycle (`animals.trainingActionTime`) is a test of the hero's Animal Taming against the level of the animal (same formula as the master lesson: 1 to 100 + points against 50 + 10 x (level - 1)), and a passed test adds to a bar how far its total went past the difficulty (a failure adds 0). When the bar reaches the goal, the stat gets +1 point and the bar starts over. The goal is `animals.progressPerLevel` (500 for now, Ramiro: "igual mestre por enquanto") times the level of the stat being trained (points / 5, rounded down, at least 1; so a stat with fewer than 5 points still asks for 1 x 500, my reading of the minimum). The animal has one bar: training another stat starts it over (Ramiro, 2026-12-25). The hero's Animal Taming can progress from these tests as in any test. Training no longer raises the animal's level directly and never recreates the animal, so what it earned in combat stays. Training makes no ambush: it is a local action.
- The level of the animal is the general level of every creature (average of the 10 highest skills plus average of the 3 highest attributes, summed and divided by 10, rounded down, at least 1; Ramiro 2026-12-25), computed on every read. The protection, the test difficulty and the highest level (20, Ramiro: "do animal, 20") read it, so every point training gives counts. Training is unavailable once the level of the animal reaches `animals.maxLevel`: the row shows "Highest level", and a plan step or macro action is skipped or ends there, going on with the next one; a running training ends when a point brings the animal to it.
- An animal is trained only at the house when it has a stable (Ramiro, 2027-01-01, replacing 2026-12-25: "any place where the party can Rest"). A plain Safe place is not enough. It applies to the activity list, the map click menu, plans and macros.
- The animal belongs to the hero who tamed it and goes with them when they change party. A party holds one fighting animal in total until houses exist (Ramiro). Taming is never refused for what the hero or the party already has (Ramiro, 2026-12-28: "errado ficar bloqueando as ações"): a creature the hero can't keep, a second fighting animal of the party or a second mount of the hero, runs away ("Tamed X, but it ran away" in the history) and the hero goes on taming. The player lets an animal go with Release (with a confirmation). Releasing is final.
- An animal can be handed to another hero of the same party, or to a hero of another party, on the Parties screen: drag the animal onto the hero. It follows the rules of moving a hero (same location, no party in combat, traveling or training), and a party that already has an animal refuses another one, with the reason on screen.
- The animal is a normal monster of the catalog. It fights on the heroes' side beside them and takes no hero seat, made at its level like any monster of that level. It trains skills and attributes by use in combat, on the same base as a hero (Ramiro, 2026-12-25). The combat does not end in defeat while the animal stands, even with every hero fallen (Ramiro, 2026-12-25); an animal of a fallen hero keeps fighting. If it wins, the party stays defeated and the heroes are spirits. An animal that falls dies for good and is removed when the combat ends.
- Protection: while the party stands on the terrain the animal was tamed on, and the animal is alive and its level is at least the place level, the party meets no random encounter while traveling or while gathering, taming or training there. Exploring a place and combat started by hand are not affected.
- Sex (Ramiro, 2027-01-01, "ja faz animais serem machos e femeas", ahead of a future breeding system): every tamed creature, an animal or a mount, is male or female. It is drawn when the creature is tamed (even when it then runs away) and saved with it. The chance of a female is `animals.femaleChancePercent` in game_config.json (Balance screen; 50 is my starting value, Ramiro adjusts it). A creature already tamed in a save without a sex gets one drawn once when the save loads and keeps it. The sex is shown wherever the animal or mount is shown (Parties screen tag, activity list, stable cards). It changes nothing else yet: no bonuses, no breeding; heroes and monsters have no sex.
- Tame and Train animal follow the same base as Hunt: they are in the activity list, the map click menu, plans and macros.
- Plan steps: Tame has a hero and no amount and ends when the animal is tamed. Train animal has the skill or attribute to train and an amount of points gained (not tests); an empty amount trains until stopped or until the highest level, and other steps can follow it.
- Macros: recorded Tame and Train animal actions repeat as Hunt does. A failed taming cycle is not counted and starts again.
- A plan step or macro action that cannot run (no animal to train, the tile has no tamable animals) is skipped and the plan or program goes on, like any other action (Ramiro, 2026-12-28).

## Encounters

Confirmed:

- An encounter has monsters.
- An encounter has a configurable level.
- There is a single kind of encounter: no separate travel and exploration encounters.
- There is no encounter catalog (Ramiro, 2026-12-16). Every encounter is created inside the Region, Place or Terrain record that uses it and belongs only to that record; nothing is shared, and the content editor has no Encounters tab. Existing catalog encounters were copied into each record that used them (the unused ones were dropped).
- An encounter is a name and its monsters, plus an optional percentage chance of being picked from its record's list. A monster slot references the creature by id and can override the creature's strategy.
- A monster slot has no sprite of its own (Ramiro, 2026-12-17: a sprite per encounter makes no sense): a monster always uses the sprite of its creature record.
- A region can contain encounters, as one list that doesn't depend on terrain.
- A place can have its own list of encounters. When traveling through its tile (or gathering there), it replaces the region's list. A place with an empty list is the same as a place without a list.
- Exploring a place uses only the place's own encounters (Ramiro, 2026-12-17): the region and terrain lists never take part in Explore, and a place without encounters can't be explored. This replaces the earlier 90% place / 10% region (or terrain) rule. Travel and gathering on the place's tile keep using the place's list as before (the list of its first level, see Place Levels and Bosses).
- Exploring only happens at a place.
- A single map tile can have its own encounters (Ramiro, 2026-12-16), created in the map editor's "Tile encounters" tab by clicking the tile. They are the tile's alone, like those of a region, place or terrain. The tile list enters together with the region and terrain lists, and a place always wins: on a tile with a place, the tile's list is ignored.
- A tile's list has its own Chance % (set per tile, no default). While traveling or gathering on that tile, the tile's list is used that percentage of the time; the rest of the time the region and terrain rule above applies. When the tile has no region or terrain list (my reading, not confirmed), its list is always used. The tile's list is never used when exploring a place.
- Exploring a place brings every creature of the encounter.
- When a tile has both a region list and a terrain default list and they differ, the terrain's list is used 10% of the time and the region's 90%. When only one of them has encounters, that one is used.
- Outside exploration (traveling, ambushes while gathering, and combat started by hand at a place), once an encounter is picked, 94% of the time one creature of it comes out, 5% two creatures and 1% all of them.
- The creatures are drawn at random from the encounter without taking the same slot twice, so only an encounter that lists the same creature more than once can bring it twice.
- When the drawn amount is larger than the encounter (for example two creatures from an encounter with one), every creature the encounter has comes out. Ramiro will always build encounters with three creatures.
- When an encounter starts, the monsters are created from creature templates.
- The encounter level uses the terrain level in the prototype.
- Tiles without a zone have no encounters today. Ramiro will create default encounters per terrain for them (planned, not implemented yet).

Pending decision:

- Define whether encounters are random, fixed, from a weighted table or from events.
- Define whether encounters scale by terrain, region, party or another criterion.
- Define whether encounters can hold rewards beyond monster loot.

## Place Levels and Bosses

Confirmed (Ramiro, 2026-12-17):

- A place has levels. Each level has its own encounter list, a level modifier (+0, +1, +2...) added to the Hazard of the place's tile for the level of its monsters, a boss encounter (a full encounter with its own name and monsters, not a single monster) and a loot list.
- Exploring a place meets only the encounters of the level the party is on. Travel and gathering on the place's tile use the first level's list.
- Only victories while exploring count toward the boss. Once the party has won the required number of fights, the boss replaces the next encounter (the normal encounter chance still decides when it comes). The boss brings every creature of its encounter.
- The number of victories before a boss is drawn from 4 to 8, the same for the whole game, with 5 a little more likely (Ramiro let Claude choose the weights): 4 = 18, 5 = 28, 6 = 18, 7 = 18, 8 = 18 (`placeLevels.victoriesBeforeBoss` in game_config.json, shown in the Balance screen). A new number is drawn every time a countdown starts.
- Beating the boss rolls the level's loot (item, chance % and quantity, each line rolled once, like a monster's drops) and moves the party to the next level, where the count starts again.
- Beating the boss of the last level keeps the party on that level and starts the count again, so the boss comes back and its loot is rolled every time.
- The progress belongs to one Explore run of one party: every Explore starts at level 1 with no victories. Stopping the exploration, by hand or because the whole party was defeated, sends the next Explore back to level 1. Leaving the place stops it too. Two parties exploring the same place count separately. A hero dying while the party wins the fight doesn't reset anything. The player can't choose the level.
- A place with a single level and no boss works like a place without levels.
- The player sees only the level the party is exploring ("Exploring · Level 2"), never the count.
- Editor: once a place has a boss or more than one level, every level needs encounters, and only the last level may lack a boss (a level without a boss can't be left). The level modifier is 0 or more.

## Monsters

Confirmed:

- A monster has a name.
- A monster has an image.
- A monster has an archetype (Ramiro, 2026-12-07; "class" was renamed to "archetype"). Archetypes are registered in the content editor; the current names (Fighter, Caster, Agile) are provisional.
- A monster may have a race; it is optional (Ramiro, 2026-12-07). Races are registered in the content editor.
- The race's bonuses and penalties apply to every monster of that race, whatever its archetype (e.g. Goblin Warrior, Goblin Hunter and Goblin Caster share the Goblin bonuses).
- A race carries attribute points and property points (Ramiro, 2026-12-07; property points added 2026-12-15, see Race and creature property bonuses). A penalty is a negative amount and is never more than 5 on one attribute (Ramiro, 2026-12-10); the content loader and the editor reject more.
- An archetype has skill points; a monster has its own attribute and skill points on top of its race and archetype. Negative amounts are allowed.
- An archetype also has innate property points, edited in the Properties tab of the Archetypes editor (Ramiro, 2026-12-21: they apply just like the archetype's skill points). They are fixed at any level, may be negative, and add to the race's and the monster's own; the properties races cannot give are excluded (Life, Spirit points, Valiant points, Reaction).
- Everything but the race is summed when the monster is created; the race is read at every query, as for every creature. No attribute reads below 1, as for every creature; skill points can go below 0.
- Natural weapon and natural armor (Ramiro, 2026-12-09): many monsters (animals, for example) cannot wield a weapon or wear armor, but they must be configured as if they did. In the monster editor the main hand and the chest each have a source, either equipment or natural.
- A natural weapon has a size (Light, Medium or Heavy) and a damage type (Smashing, Piercing or Cutting, the same types the weapon editor offers). Its combat numbers come from the size table and its skill and attributes from the damage type, exactly as for a real weapon. A natural armor has a category (Light, Medium or Heavy) and its protection and evasion come from the armor table.
- Each slot uses one source or the other, never both. A creature can wear real armor and carry a shield and still attack with natural claws. A monster still needs a main hand, which can be a natural weapon.
- Natural gear is not an item: it has no material, no weight, never drops and its level is rolled like any monster item (see Monster magic level). The monster's drops stay the list set in the editor.
- Natural in every slot (Ramiro, 2026-12-14): each of the 11 monster slots (main hand, offhand, head, neck, chest, wrist, hands, left finger, right finger, waist, feet) can be natural. The main hand is always a natural weapon and the chest always a natural armor, as above.
- The offhand, when natural, is set to None, Weapon or Shield, starting at None. A natural offhand weapon has a size and a damage type, as the main hand does. A natural shield is a shield of the creature with a size chosen per monster in the editor (Ramiro, 2026-12-19); one whose size is not chosen yet gives nothing. None is a natural offhand that holds nothing but exists as a natural slot.
- Every other natural slot (head, neck, wrist, hands, fingers, waist, feet) is a natural piece with no base stats. It exists so the slot can carry a magic level and bonus like a real item (see Item level bonuses).
- The monster editor has a shortcut that marks all slots natural at once. The main hand, chest and offhand then take the initial values of a newly chosen natural weapon, armor and offhand (None).
- A race's Monsters view lists its monsters and uses the same editor to create and update them. New monsters created there take that race automatically.
- Monster magic level (Ramiro, 2026-12-14): the level of each monster item, natural gear included, is rolled slot by slot against the monster level L: L+2 with 0.5%, L+1 with 2.5%, L with 7%, L-1 with 10%, L-2 with 15%, otherwise (65%) level 1. A result below 1 becomes 1. The table is `monsterMagicLevels` in `game_config.json`. The item level never goes above 20 (`maxItemLevel` in the same table; a result above 20 becomes 20). Hero gear and crafted items are not rolled.
- Rank (Ramiro, 2026-12-16): a monster has a Type, Normal, Superior or Elite, set in its record. The Type has a multiplier, 1 for Normal, 2 for Superior and 3 for Elite. The maximum life is multiplied by it (worked out on every read, never stored). A kill counts as one monster for the drop (the drop list rolls once) and for the Bestiary progress. There is no experience for monsters.
- A Superior or Elite takes no more room in an encounter than any other monster: every creature counts as one (Ramiro, 2026-12-16, replacing the slot rule of the same day), so an encounter can be made harder with more of them. There is no limit on the creatures of an encounter in the content loader or the editor.
- Rank abilities (Ramiro, 2026-12-16): a Superior or Elite record is marked with any of three abilities, which make up for the damage of being one monster instead of several, and each scales with the multiplier of the rank. Area: each weapon attack hits as many targets as the multiplier (Elite 3, Superior 2), taking the targets in aggro order, highest first; each target gets its own hit test and damage, and the damage on attack of the attacker applies once. Fast: the time of every weapon attack is divided by the multiplier, after the attack speed bonuses are added up. More weapons: one extra main-hand weapon for each point of the multiplier beyond the first (Elite 2, Superior 1), each configured in the record (an equipment pool or a natural weapon) and working as a main-hand weapon with its own cooldown. This is not the off hand: the off hand rules are unchanged. The abilities do not apply to powers.
- Animal companions are tamed with the Animal Taming skill (see Animal Taming).
- Innate effects (Ramiro, 2026-12-15): a race or a monster record can list effects the creature has through the whole combat. Each is picked from the effect catalog or written in the record (a name and its parts, with no duration). They never end, do not scale and are not saved with the combat; the creature brings them back. The innate effects of the race and of the monster add up, and a hero has the ones of their race. If a power applies an effect the target has as innate, the effect is applied normally and both stay active and add up (Ramiro, 2026-12-22; it replaced the 2026-12-15 rule that blocked the application).
- Weaknesses and resistances (Ramiro, 2026-12-15): see Damage Types.
- A monster can have its own Anima Stone. The monster editor sets the chance to drop one stone, the number of stones needed to learn, and which of that monster's powers the stone teaches. A hero can use the required stones from their inventory to learn that power. The one-hero-per-power rule applies to Anima Stones as well.
- Exclusive powers can be created within a monster or race record. A monster's own powers are available in its strategies. Every monster of a race can use that race's powers, and if the race has an Anima Stone, those monsters roll its drop chance for the same item. A monster can also drop its own configured stone. A hero of any race can learn either kind of exclusive power through the corresponding stone. Once learned, it appears in that hero's powers and strategy options. Exclusive powers are absent from the shared Powers catalog and from master lessons.
- Heroes also have a race (Ramiro, 2026-12-07). The player picks it for each hero when creating the character (Ramiro, 2026-12-10).
- A race has a "hero race" flag (Ramiro, 2026-12-08). Any race can be given to monsters, including hero races. Only hero races can be picked for a hero.
- A hero can only have a race marked as a hero race; creating a hero with any other race is an error.
- A hero's starting attribute points are the initial points plus the race attribute points, with no minimum while the player builds the hero (Ramiro, 2026-12-10). The points the player distributes are added on top, and character creation does not start while any final attribute is 0 or below. Once made, the hero has the 1-point minimum of every creature (Ramiro, 2026-12-25).

Pending decision:

- Define whether monsters use the same attributes, skills and properties as heroes.
- Define whether monsters use real equipment or abstract values.
- Define whether monsters can drop loot by type, by region or by material.

## Combat

Confirmed:

- Combat happens between a party and an encounter.
- Heroes attack monsters.
- Monsters attack heroes.
- Living characters can attack.
- Combat runs until all monsters die or all heroes die.
- When all monsters die, the heroes win.
- When all heroes die, the heroes lose.

Confirmed:

- The basic attack uses the main weapon's cooldown.
- If there is an off-hand weapon, it has its own cooldown.
- AttackSpeed speeds up attack recovery.
- The attack speed of one weapon's cooldown (Ramiro, 2026-12-14): AttackSpeed is measured in points and each point speeds up attacks by 2% (`attackSpeed.percentPerPoint` in `game_config.json`, one value, editable in the Balance screen). The bonus is `(AttackSpeed Property points + Agility level x 1 + weapon points) x 2 / 100`, and the weapon base time is divided by `1 + bonus`. Sources of points: the weapon gives +1 point per item level above 1 (n = level - 1, `itemLevelBonuses.weaponAttackSpeedPerLevel`), its own stat applied only to the cooldown of that weapon (main hand and off hand each with their own); the Feet give +1 point per level above 1 (`feetAttackSpeedPerLevel`), a character bonus for every weapon; each Agility level (the attribute value combat reads, including attribute effects) gives +1 point (`attackSpeed.pointsPerAgilityLevel`) to every weapon; effects and powers modify the AttackSpeed Property in points (a spell giving +5 points gives +10%). The total bonus cannot go below -99%. When Agility or AttackSpeed change through effects, the cooldowns follow it and keep their progress.
- SpecialHit exists as a concept, but its rule is not defined yet.
- Initiative and the power delay are one test (Ramiro, 2026-12-26: "tudo é somente iniciativa", still Agility + Tactics). When a combat starts, every living creature (hero, monster and tamed animal alike, through the same code) rolls its d100 and adds its Agility points and its Tactics points (effects it carries count, as in any test). It has no difficulty to pass, so it trains no skill or attribute, and it is recorded in the roll journal as `initiative`. The totals do two things. First, they rank all the living creatures, highest first (a tie goes to more Agility points), and the rank sets the starting progress of every weapon bar, from 50% for the first to 0% for the last, evenly spread. Second, each total sets how long that creature waits before it can use any power, in a straight line: 10 seconds at a total of 50 or less, 2 seconds at a total of 250 or more (`powerDelay` in `game_config.json`: `baseSeconds` 10, `minimumSeconds` 2, `noReductionTotal` 50, `fullReductionTotal` 250, editable in the Balance screen). Each point of Agility or Tactics is worth 0.04 s, so with an average die a creature with 0 points waits 10 s, 25 and 25 points 8 s, 50 and 50 points 6 s, 75 and 75 points 4 s, and 100 and 100 points 2 s. The delay covers every power (techniques, spells and Use Item) and none of the weapon attacks, counts combat time, and is the same for every creature. What is left of the delay is saved with the combat; the combat screen shows "Powers ready in N s" under a fighter while it waits.

Confirmed:

- Combat is automatic by cooldown. Each character attacks when their weapon's cooldown ends.
- Main and off-hand weapons have independent cooldowns.
- AttackSpeed speeds up the cooldown.

Pending decision:

- Define whether there is positioning in combat.
- Define whether a party can flee.
- Define whether defeat ends the trip or gives an additional penalty.

## Target Selection

Confirmed:

- Automatic attacks choose a target among the enemies.
- The choice prioritizes the target with the highest aggro.
- Aggro increases with Threat.
- Aggro increases when the target has less life.

Prototype inconsistency:

- The aggro formula uses the life percentage in a way that needs validating, since the stated intent is that less life gives more aggro.

Pending decision:

- Define whether low-life targets should be targeted more or less.
- Define whether a tank should draw enemies through Threat.
- Define whether healing, damage dealt or abilities increase Threat.

## Hit and Evasion

Confirmed:

- An attack makes a hit roll.
- The target does not roll: its evasion total is always 50 + its points (see Skill Tests).
- The attack hits when the hit roll is greater than or equal to the evasion total.

Confirmed:

- Hit takes into account:
  - base roll;
  - the weapon category's skill;
  - the weapon category's hit attribute;
  - Hit;
  - the weapon size's hit modifier.

Confirmed:

- Evasion takes into account:
  - the fixed base of 50 (no die);
  - Agility;
  - Tactics;
  - Evasion;
  - the chest armor's evasion.

Pending decision:

- Define the final roll values.
- Define whether there is a minimum hit and a minimum miss.
- Define whether the difference between hit and evasion affects critical hits or damage.

## Damage

Confirmed:

- Damage takes into account the weapon's base damage.
- Damage takes into account the weapon size's multiplier.
- Damage takes into account the skill tied to the weapon.
- Damage takes into account Armslore.
- Damage takes into account AttackDamage.
- Damage takes into account the weapon category's damage attribute.
- Damage is first reduced by the target's fortitude (subtracted, never below 0).
- Protection then reduces the remaining damage in proportion (Confirmed, Ramiro, 2026-12-15): with D = max(0, raw damage - fortitude) and P = max(0, protection - armor penetration), the final damage is D * D / (D + P), and 0 before the minimum when D is 0 (the minimum of 1 then applies). Protection never brings positive damage to zero. The weapon's penetration stays the fixed value of its size, not scaled by level.
- There is no zero damage (Ramiro, 2026-12-15): every damage that lands, after Fortitude, Protection, the critical and the weaknesses and resistances of its type, is at least 1. This holds for weapon attacks, powers and effect damage. A resistance of 100% or more brings the damage to 1, not to 0.
- A critical hit multiplies the damage.

Confirmed:

- Fortitude takes into account:
  - Parry;
  - Vitality;
  - Fortitude.

Confirmed:

- Protection takes into account:
  - Protection;
  - the chest armor's protection.

Confirmed:

- ArmorPenetration takes into account:
  - the weapon's penetration;
  - ArmorPenetration.

Confirmed:

- The legacy combat structure is kept: hitRoll vs evadeRoll (fixed 50 + points), damage combining skill + attribute + weapon, critical hits by chance with Critical/Resiliense, counterattack through Counter.
- Numeric values will be adjusted later (balancing).

Pending decision:

- Define whether damage is an integer or a decimal.

## Damage Types

Confirmed (Ramiro, 2026-12-15):

- The types are Smashing, Piercing and Cutting (physical) and Fire, Cold, Electricity, Holy, Unholy, Acid and Poison (the elements).
- Everything that deals damage carries exactly one type: a weapon, a power that deals damage (the editor requires it), and the damage parts of an effect (damage on attack and damage over time). Existing content: Goblin Punch and Tackle are Smashing, the Poison effect is Poison and the Burn effect is Fire.
- A weapon with an element deals the element instead of its physical type. Damage without a type is never changed by weaknesses or resistances and applies no effects; every weapon attack has a type except a Catalyst's.
- Race and monster records carry lists of reactions, which add up (the race's plus the monster's; heroes get their race's). A type can have several reactions:
  - Weakness: the damage of the type taken is raised by a percent.
  - Resistance: the damage of the type taken is reduced by a percent.
  - Apply effect: any damage of the type that is dealt to the creature applies an effect to it, taken from the effect catalog or written in the record. There is no test, the effect lasts its minimum duration and it does not scale. Every damage that lands is at least 1, so every hit of the type applies the effect.
- The percents of one type are summed and applied as the last step of the damage, after Fortitude and Protection and after a critical, on weapon, power and effect damage alike. The damage never goes below zero.
- The damage log shows the final damage.

## Critical Hits

Confirmed:

- There is a critical hit chance.
- Critical increases the critical hit chance.
- Resiliense reduces the chance of taking a critical hit.
- A critical hit increases damage.
- CriticalDamage increases critical damage. It is a percentage (Ramiro, 2026-12-28): each point adds 1% to what a critical hit multiplies the damage by, so 20 turns x1.5 into x1.7.

Confirmed:

- There is a critical modifier from the relation between weapon size and armor category.
- Light against Light gets a critical bonus in the prototype.
- Heavy against Heavy gets a critical bonus in the prototype.
- Medium gets a smaller critical bonus in the prototype.
- Other combinations get a penalty in the prototype.

Pending decision:

- Define whether these weapon-armor relations will be kept.
- Define the final base critical chance.
- Define the final critical damage multiplier.

## Counterattack

Confirmed:

- When an attack misses, there can be a counterattack.
- Counter increases the counterattack chance.
- The weapon has a counterattack potential.
- There is a counterattack modifier from the relation between weapon size and armor category.

Confirmed:

- Light against Heavy gets a counterattack bonus in the prototype.
- Heavy against Light gets a counterattack bonus in the prototype.

Pending decision:

- Define whether a counterattack uses the defender's weapon or the attacker's.
- Define whether a counterattack can trigger another counterattack.
- Define the final base counterattack chance.

## Powers and Magic

Confirmed:

- There are concepts related to magic and powers:
  - Magery.
  - ResistSpells.
  - SpiritSpeaking.
  - SpiritPoints.
  - SpecialHit.
  - PowerDefense.
  - SpecialPower.
  - CastingSpeed.
  - Catalyst.

Confirmed:

- SpecialHit appears as a possible action, but without a defined rule.
- CastingSpeed exists as a property and speeds up casts (see Properties).
- Catalyst uses Magery, Intuition and Wisdom.
- Each power is either a Technique or a Spell. Combat effects can restrict either category.

Pending decision:

- Define the magic system.
- Define the rest of the powers system.
- Define whether ValiantPoints is a heroic resource, morale, courage or something else.
- Define whether every hero can use magic.

## Spirit Points

Every creature has Spirit Points. The maximum is 50 plus 10 times the whole-number modifier of Intuition. A new creature starts with a full pool. The current points are saved.

A power can have a Spirit Points cost, a material cost, or both. The caster pays the cost when the cast begins. A material cost is taken from the caster's inventory. Interrupting a cast does not refund its cost. When a creature cannot pay, its combat strategy can try the next eligible rule. Powers without an explicit Spirit Points cost use 20 Spirit Points. Meditate costs zero Spirit Points.

Apply Bandages is a healing technique that can target the caster or an ally. It costs 1 Bandages and zero Spirit Points. Its initial setup uses the same six-second cast and 5–15 base roll as Heal, plus twice Intuition and twice Healing.

By default, living heroes recover 1 Spirit Point every 10 seconds outside Rest and 10 Spirit Points every 5 seconds while resting at a Safe place. Both rates are configurable under `recovery`. Recovery stops at the creature's maximum. The SpiritPointsRegen property speeds up both cycles, passive and Rest (see Properties); monsters recover passively in combat too.

Meditate is a self-targeted power learned through the normal training rules. Its current setup restores the value of SpiritSpeaking in whole Spirit Points at the end of each one-second cast. It uses Channeling.

The master, price and training duration for Meditate still need to be set.

## Combat Strategy and Powers

Confirmed:

- Combat strategy belongs to each hero. Macros and Program still belong to the party.
- The strategy is edited from the hero sheet, on the Hero status screen.
- Each rule has the fields Power, Target, Condition and Value.
- Power, Condition and Value must be learned by the hero. The list of what each hero has learned is called Powers. Target doesn't need to be learned.
- Values are specific (for example, 50% life), and each one is learned separately.
- A new hero starts knowing only the conditions "Life at most" and "Life at least" and the value 50%. The starting list is in `assets/data/game_config.json` (`startingKnowledge`).
- The strategy editor shows only what the hero knows. Rules from old saves that use something the hero doesn't know are removed on load.
- A condition appears in the strategy editor only when the hero knows it, it can be used with the selected target, and the hero knows at least one value of its kind (conditions without a value need none). The Value field lists only the learned values of the condition's kind and is hidden for conditions without a value.

Conditions (confirmed):

- A condition is checked against the candidate target. Self checks the caster. Allies and Enemies take the first living candidate, in list order, that matches.
- "Always": no value.
- "Life at most" and "Life at least": value is a life percent. The teachable percents are 10, 20, 30, 40, 50, 60, 70, 80, 90 and 100, listed in `assets/data/game_config.json` (`combatStrategy.lifePercents`).
- "Armor is": value is an armor category (Light, Medium or Heavy). Only the chest piece has a category, so a target without chest armor never matches.
- "Weapon size is": value is a weapon size (Light, Medium or Heavy). It looks at the main-hand weapon, so a target without a main-hand weapon never matches.
- "Weapon type is": value is a weapon damage type (Smashing, Piercing or Cutting, the types the weapon editor offers). It looks at the main-hand weapon, so a target without a main-hand weapon never matches.
- "Has effect" and "Lacks effect": value is an effect from the Effects catalog (see "Effects and Conditions"). New effects become teachable values automatically. The former values Stunned, Poisoned, Frozen and Scared were removed; they will be created in the catalog when designed.
- "Is casting" matches a target with an active cast, including a channeled cast. "Is channeling" matches an active cast of a power that has Channeling enabled. Both conditions take a specific power or "Any Power" as their value. Heroes learn the conditions and their values through the regular training rules.
- "Highest aggro" and "Lowest aggro": no value. Among the living candidates of the target side, they pick the one with the highest or lowest aggro (the aggro that decides who monsters attack). A tie goes to the first name in ordinal order. They can't be used with the target Self.
- "Archetype is": value is a monster archetype from `assets/data/content/monster_archetypes.json`. Only monsters have archetypes, so it can only be used with the target Enemies. New archetypes become teachable values automatically.
- Every condition and every value is learned from masters like the first two conditions; none of the new ones is part of the starting knowledge.
- Saves from before typed values still load: a saved life percent becomes a life value.

- A new hero starts without any power, always (Ramiro, 2026-12-10). `startingKnowledge.powerIds` in `game_config.json` must stay empty: the game refuses to load a config that lists a power there.
- One hero per power (Ramiro, 2026-12-10): a power can be learned by only one hero at a time, counting every hero of the save, whatever their party. Conditions and Values have no such limit: every hero can learn all of them.
- Repeatable powers (Ramiro, 2026-12-25): a power marked "Repeatable between heroes" in the Powers editor is free of that rule: any number of heroes can know it at once. Masters teach it to a hero whoever else knows it, and a save keeps it on every hero who has it.
- Instant powers (Ramiro, 2026-12-25): a power with a casting time of 0 lands the moment the strategy uses it. There is no cast to prepare, interrupt or show, and the creature keeps attacking as usual. Any power can be instant, passive powers apart.
- Power cooldowns (Ramiro, 2026-12-25), a rule separate from the casting time: a power can have a cooldown in seconds (Powers editor; 0 for none). After a creature uses the power, that creature waits the cooldown before it can use it again; every creature waits on its own. The wait starts when the cast begins, together with the cost, so an interrupted cast keeps it, as it keeps the cost. It counts play time, in and out of combat alike, and it is saved. While a power waits, its strategy rules give way to the next rule, as when the creature cannot pay.
- The Powers tab of the hero sheet has an Unlearn button beside each learned power. Outside combat, one click unlearns it immediately for free at any location. It removes the hero's strategy rules that use the power. The power can be learned again by this hero or another one. Only powers can be unlearned.
- A save where several heroes already have the same power keeps it with the first hero in the save (parties and members in save order); the others forget it and lose the strategy rules that used it.
- Monsters keep their own list of Powers and are not limited by this rule.
- Removing a power (Ramiro, 2026-12-11): the Powers editor has a Remove power button. Removing a power also removes it everywhere: the techniques that masters teach, the powers of monsters, and the strategy rules of monsters and encounter overrides (of regions, places, terrain and single map tiles) that use it. Any power can be removed, including the original Heal and Goblin Punch. A save written before the removal forgets the power on load: heroes and monsters no longer know it, their strategy rules that used it are dropped, and a cast of it still being prepared is cancelled.
- Power target (Ramiro, 2026-12-09): each power has a Target, "Free" (the strategy chooses among the targets of its effect) or "Caster only" (the strategy can only aim it at Self). A power that deals damage cannot be Caster only. Casting on yourself with a Resistance makes the caster resist itself, and training works as in any other test.
- Channeling is configured per power. While a creature channels, it pauses automatic attacks from both hands and cannot counterattack. Its attack timers resume from the same point when the cast finishes or is interrupted.
- Damage that reduces the channeler's life removes 20% of the progress already on the casting bar at that moment. A bar at 50% drops to 40%. Each instance of damage applies the loss again, including damage over time.

Monster strategy (confirmed, Ramiro 2026-12-09):

- A monster has its own strategy, edited in the creature editor with the same Power, Target, Condition and Value rules as the heroes. Every monster of that kind follows it in every encounter.
- An encounter can override the strategy of one monster slot (confirmed). Monsters are never grouped in an encounter: the editor shows one row per monster, and two slots of the same monster can have different strategies.
- The override replaces the monster's own strategy for that slot entirely; the rules are not merged.
- A slot without an override uses the monster's strategy. A slot with an override and no rules uses no powers.
- A monster has a list of learned Powers, edited in the creature editor (`powerIds` in `creatures.json`). Its strategy, and the override of an encounter slot, can only use powers from that list. A monster without powers has no rules.
- Monsters have every Condition and every Value available (Ramiro, 2026-12-09); only the Powers are limited to the monster's own list.

Masters and training (confirmed):

- Masters are added directly to the place, in the place editor. There is no separate master catalog.
- Each master has a name and a list of Powers to teach. Each entry is a power, a condition or a value and has its own price and training time.
- Training is a party activity, one entry at a time, and the player picks which hero of the party learns it on the Masters screen (Ramiro, 2026-12-20; the picker starts on the party leader). Only that hero takes the Lore tests and learns the entry; the party pays. There is no "party owner" in the game (Ramiro, 2026-12-20). A planned Train step stores the picked hero.
- A power is taught by one master only (Ramiro, 2026-12-10): the content loader rejects content where two masters teach the same power, and the place editor refuses to save a place whose master teaches a power another master already teaches. Conditions and Values can be on several masters.
- A master trains one hero at a time (Ramiro, 2026-12-10), whichever party the hero belongs to. While a lesson is under way, the master's other entries show "Master busy" for every other party.
- A power that another hero has learned shows on the Masters screen as blocked, "Learned by {hero}", and cannot be trained.
- Training is paid with the party's coins when it starts.
- Training is a series of Lore tests (1 to 100 + Lore points + Wisdom points) against 50. Each test adds to the progress how far the total went past 50 (a failure adds 0). The entry is learned at 500 progress.
- A test happens every 1/10 of the entry's time. A hero who beats 50 by 50 on average learns in the listed time; any hero can learn, and more Lore makes it faster.
- Each passed test can raise Lore and Wisdom as if the target were level 20. Values under `training` in game_config.json.
- Training can't be interrupted. During training the party is safe, with no encounters.
- The "Masters" button appears among the local activities when the place has masters.

## Passive Powers

Confirmed (Ramiro, 2026-12-21):

- A passive power is a kind of power that is never cast. It points to one effect of the Effects catalog, and while the power is active that effect is on its bearer for the whole combat, exactly like an innate effect of a race: no duration, it never ends, it does not scale and it is not saved with the combat. The effect is read from the catalog every time, so a change to it applies at once.
- Every passive power has a category, and a creature keeps at most one active passive power of each category. Turning one on turns off the active one of the same category. A hero can also have no active power in a category. Battle Stance is the first category; more categories and more stances will come, and BattleStance is not the only kind of passive power.
- A passive power has no casting time, no Spirit Points cost, no material cost, no test and no target. A strategy rule can never use it, and it is not a value of "Is casting".
- A hero learns a passive power like any other power: from a master, with its own price and training time (the same training rules, one hero per power, Unlearn, Remove power). Unlearning it also turns it off.
- A hero turns passive powers on and off in the Powers tab of the hero sheet (and the passive powers of their animal there too, Ramiro 2026-12-25), listed by category, with an Activate / Deactivate button. This is possible only outside combat (Ramiro, 2026-12-21: for now it cannot be done in combat). The active ones are saved with the hero and stay active across combats, saves and loads.
- Monsters can have passive powers too, in their power list (or as exclusive powers of a monster or race). Like any creature, a monster has a passive power active from birth (Ramiro, 2026-12-25: a passive power comes active when born with or learned, unless its category already has one); the content loader refuses a monster with two passive powers of the same category.
- Stacking (Ramiro, 2026-12-22): a passive power's effect is an Innate bonus, the same as the innate effects of a race, so it always adds up with the other bonuses (see "Bonuses of effects"). Bulwark Stance's Threat +20 with a Magic effect of Threat +10 gives +30.

Battle Stances (Ramiro, 2026-12-21; each one points to an effect of the same name that has no duration):

- Bulwark Stance: Protection +10 and Threat +20.
- Assault Stance: Hit +10 (Ramiro, 2026-12-21: no Threat change; his first message said it lowers Threat, then he removed it).
- Empowered Stance: SpecialPower +10.
- Provisional masters (Ramiro, 2026-12-21: drawn at random, he will redo them): Bulwark Stance is taught in Rymora Crossing (40 coins, 120 s), Assault Stance by the Graveyard master (70 coins, 30 s) and Empowered Stance in Rymora Crossing (70 coins, 120 s).

Idea bank (Ramiro, 2026-12-21): spending Valiant Points to change the stance during combat.

## Effects and Conditions

Confirmed (2026-12-08):

- Effects are registered in their own catalog (Effects tab in the content editor). Each effect has a name, one minimum duration and a list of parts. Effects have no nature (removed 2026-12-09): nothing in an effect says whether the tests it takes are opposed or against a difficulty, the power decides that. Effects have no tiers (changed 2026-12-09), so there are no Roman numerals in effect names.
- Removing an effect (Ramiro, 2026-12-14) also removes everything that refers to it, like removing a power: the effect leaves the effect list of every power that applies it, exclusive powers of monsters and races included, the innate effects and damage reactions of monsters and races, and the strategy rules and master techniques that use it as a Has effect / Lacks effect value are deleted. A power that only works through its effects (it applies effects, or it is passive) and has no other effect left is removed too, with everything that refers to it (Ramiro, 2026-12-21), so the game never loads a power without its effect. The editor reports how many of each were removed.
- The parts of an effect can be mixed:
  - Property bonus or penalty: a fixed value, in the property's own unit (Hit adds to the roll, Critical is a percent, Protection is damage).
  - Attribute bonus or penalty (Ramiro, 2026-12-09): a fixed number of points added to one of the six attributes (Strength, Agility, Vitality, Wisdom, Intuition, Charisma). It does not scale with the caster.
  - Damage on attack (for example Poison): the bearer takes damage every time it makes a weapon attack.
  - Damage over time (for example Burn) and heal over time (for example Regeneration): the bearer loses or recovers life every X seconds. Each part chooses its amount type, a percent of the bearer's maximum life or a fixed value (Ramiro, 2026-12-09); the amount type, the amount and X are set in the effect.
  - A damage on attack or damage over time part has a damage type (Ramiro, 2026-12-15), so the weaknesses and resistances of the bearer change it. Effect damage still ignores Protection and Fortitude.
  - Restriction (Ramiro, 2026-12-16): takes away what the bearer can do while the effect lasts. It has no value, so it does not scale. It has no type to choose: it has five checkboxes, each taking one thing away from the bearer. All of them start unchecked (a restriction takes nothing away until a box is checked), so an effect only marks what it blocks:
    - Can't attack: the bearer cannot make weapon attacks, not even a counterattack, and its attack timers stand still (they go on from where they stopped when the effect ends).
    - Can't cast spells: the bearer cannot use Spells (power category Spell). A restriction that lands cancels a Spell the bearer is casting.
    - Can't use techniques: the bearer cannot use Techniques (power category Technique). A restriction that lands cancels a Technique the bearer is casting.
    - Can't heal over time: every healing over time of the bearer stops for as long as the effect lasts: passive life recovery, Rest and heal over time effects, in and out of combat (Rest included by Ramiro, 2026-12-24: Rest is a healing over time like any other). Spirit Points recovery, passive or by Rest, goes on.
    - Can't be directly healed (confirmed, Ramiro 2026-12-16): heal powers do not heal the bearer. The heal is still cast and logged, with 0 recovered.
    - Stun, Silence, Exhaust and Aggravated Wound are not kinds of restriction: they are ordinary effects of the catalog that check these boxes (Stun: can't attack, can't cast spells and can't use techniques; Silence: can't cast spells; Exhaust: can't use techniques; Aggravated Wound: can't heal over time). Each has its own duration, like any effect, and weaknesses and powers pick them directly. The catalog ships only Stun (2 s); the others are created in the editor.
    - When a strategy rule picks a power the bearer cannot use, the rule is skipped and the next rule is tried.
- Heal over time never takes the bearer past its maximum life. A tick that heals nothing because the life is full is not logged.
- Effect damage ignores Protection and Fortitude and can kill.
- Each effect has a minimum duration in seconds. Effects end when the combat ends.
- Any power can carry effects besides its damage or healing; a power can also only apply effects. Effects land on the power's target.
- A power that heals and carries a beneficial effect always heals; only the effect makes the test.
- Scaling (Ramiro, 2026-12-09): the value of a scaling part is its base value x (1 + P / K). P is the caster's points in the power's test skill plus its test attribute, and K is 100 (`powerTests.effectScalingPoints` in game_config.json). A caster with 100 points in the test applies twice the base value.
  - Scaling parts: damage on attack, damage over time and heal over time, in both amount types (fixed value and percent of maximum life). Property bonuses and penalties do not scale, for any property.
  - The multiplier has no limit, but healing never goes below zero: a caster whose points would make it negative heals 0 (Ramiro, 2026-12-28).
  - The value is computed once, when the effect is applied. Later gains of the caster do not change an effect already running.
  - The duration does not scale: the effect's minimum duration + 0.2 seconds per point of margin, as before.
- Applying an effect the target already has from a source of the same bonus type always replaces it with the new one, even when the new one is weaker; the duration and the scaling are the new ones. The same effect from a source of another bonus type is a separate application (see "Bonuses of effects").
- An effect the bearer has as innate is never replaced and never blocks: the same effect applied by a power is a separate application and both count (Ramiro, 2026-12-22).
- Bonuses of effects (Ramiro, 2026-12-22; this follows the Bonuses section): the source that applies an effect decides the type of its bonus, not the effect (Ramiro, 2026-12-22: the same Regen can come from food or from a spell). Today the source is a power: every power that applies effects has a bonus type, edited in the Powers editor: Innate, Magic, Equipment, Food or Furniture (a future source such as food will give its own). The type decides how the property and attribute modifiers of the effect add up with the modifiers of the other effects on the same property or attribute (the same rule for each attribute):
  - Bonuses of different types add up.
  - Innate bonuses always add up, all of them.
  - Within each other type, only the highest bonus and the worst penalty count.
  - An effect a creature has as innate (from a race, a monster record or a passive power) is always an Innate bonus. A passive power has no bonus type to choose.
  - A power with no bonus type chosen yet is not guessed: until it is set, the effects it applied (and those of a damage reaction, which has no power) form one group that keeps only the highest bonus and the worst penalty, as all effects did before the types existed. Effects with no property or attribute modifier are not affected by the type. The effect catalog has no bonus type.
  - The same effect from sources of different bonus types stays active twice and the two add up (Ramiro, 2026-12-22): Regen from food and Regen from a spell both run. Applying an effect the bearer already has from a source of the same bonus type (an untyped source counts as a type of its own) replaces it, as below. An effect the bearer has as innate does not block it either: both stay and add up (Ramiro, 2026-12-22).
  - The innate bonuses of the creature (its own points, race and creature property bonuses) and the equipment bonus add up with the effects, as before.
  - Tackle, Hard Shell and Entangle give Magic bonuses (Ramiro, 2026-12-22).
- Attribute modifiers (Ramiro, 2026-12-09): the bonus counts in points, in every combat test and calculation that uses the attribute: weapon hit and evasion, the power test and the resistance, the beneficial effect test, the caster's scaling points (P) and the attribute terms of power amounts. Training still improves the creature's own points, never the effect's.
- A Vitality bonus or penalty changes the maximum life by what the same points would give a hero at creation, for as long as the effect lasts. It does not give current life: the life stays as it was.
  - When the maximum life drops, by the end of the effect or by a penalty, and the current life is above the new maximum, the current life drops to the new maximum (Ramiro, 2026-12-09).
  - A Vitality penalty counts down to the 1-point minimum of every attribute (Ramiro, 2026-12-28) and never takes the maximum life below 1, so it does not kill by itself (Ramiro, 2026-12-09).
- An Intuition bonus or penalty changes the maximum Spirit Points in the same way, in and out of combat, for as long as the effect lasts: it does not give current Spirit Points, and the ones above a maximum that drops are lost.
- A Strength bonus or penalty changes the carrying capacity for as long as the effect lasts, so it can free a slowed hero or slow a free one in the middle of the combat. It only acts through the existing weight slowdown; there is no new speed rule (Ramiro, 2026-12-09).
- "Has effect" and "Lacks effect" match the effect; each effect is one value to learn.
- Timed effects cannot modify the Life, SpiritPoints, ValiantPoints or Reaction properties directly.

Power test (2026-12-08):

- A power makes one test (changed 2026-12-09, Ramiro): if the power has a Resistance, an opposed test against it, always, even when the power is aimed at its own caster, who then resists itself; if it has none, the test against a difficulty (below). Damage and all the effects of the power land together when the test is passed. A power that deals damage must have a Resistance. The opposed test: 1 to 100 + the caster's test skill points + test attribute points + SpecialHit against 50 + the target's resistance skill points + its attribute points + PowerDefense (the target does not roll). If the caster wins, the damage and the effects land.
- The test skill and test attribute are chosen per power in the editor.
- Resistance (any power, Technique or Spell): each power chooses its resistance in the editor, or none: Resist Spells + Wisdom, Reflex + Agility, Military + Strength, Vigor + Vitality or Awareness + Intuition.
- The difficulty test, for a power without Resistance: 1 to 100 + test skill points + test attribute points against 50 + 10 x (the average level of the enemies - 1).
- Duration = the effect's minimum duration + 0.2 seconds for each point of margin (`secondsPerMarginPoint` in game_config.json), where the margin is how far the total went past the opposing total or difficulty. There is no maximum duration, and a landed effect always lasts at least its minimum (a tie the caster wins has margin 0).
- Only the winner of the test rolls progression, as in the weapon hit test: the caster when the power lands, the target (resistance skill and attribute) when it resists.
- Vigor is a new skill.
- Goblin Punch tests Wrestling + Strength and is resisted with Military + Strength.
- The combat screen shows the active effects under each combatant (name and seconds left; green when every part helps the bearer, red when every part harms it, yellow when they differ; a bonus and a heal over time help, a penalty, damage and a restriction harm), and the combat log records when an effect is applied or resisted.

Pending decision:

- Whether Dead is a condition or a separate state.
- Effects on weapons (listed in the original notes) are not designed yet.

## Dungeons

Confirmed:

- Place can allow entering a dungeon.
- A dungeon has encounters.
- A dungeon has a level.
- A place has no level of its own (Ramiro, 2026-12-17: the old optional Place level field was removed): its monsters take the Hazard of its tile, plus the level modifier when exploring.

Postponed:

- `Dungeon`/`EnterDungeon` must not be implemented now.
- `Dungeon`/`EnterDungeon` stays a late TODO, after map action programming, travel, gathering, encounters and HUD are closer to the final result.
- While postponed, `EnterDungeon` must not appear as an immediate map action.

Pending decision:

- Define how dungeons work.
- Define whether dungeons are fixed places, temporary events or instances.
- Define whether dungeons have floors, a boss, rewards, a time limit or risk of death. Places already have levels and bosses (see Place Levels and Bosses).
- Define whether entering a dungeon interrupts map travel.

## Mounts

Ramiro, 2026-12-28. A mount is a tamed creature that a hero rides or loads with cargo. It is not the animal that fights in the party.

- A creature record is Tamable as an animal that fights or as a mount, never both (creature editor, "Tamable": No, Animal that fights, Mount). A mount record has its own travel speed in percent (`mountSpeedPercent`, "Mount travel speed (%)"): +50 makes a mounted trip 50% faster. The values are Ramiro's, set per creature. Idea bank, not built: a mount more or less effective on each terrain.
- Mounts are tamed with the same Tame action and the same terrain and region lists as fighting animals: the creature drawn decides what the hero gets. Riding needs no test for now.
- Each hero has at most one mount, used either to ride or as a pack animal. It belongs to the hero who tamed it, goes with them when they change party, can be handed to another hero without a mount on the Parties screen (the rules of handing an animal over) and let go for good with Release, with everything it carries.
- A mount has its own backpack and its own carrying capacity, from its Strength like every creature. Items pass between a hero and a mount like between heroes (Inventory screen), a mount sells from its own backpack (its stacks are listed for sale under its name) and the backpack emptying macro step empties mounts too.
- Each hero has a "Mount backpack first" choice (Inventory screen, shown while they have a mount). When it is on, everything the hero receives goes into the mount first: combat loot, gathering and crafting; what does not fit there goes to the hero. When it is off, the hero receives it as before. Crafting takes its materials from the hero and their mount together (Ramiro, 2026-12-28): from the hero first, then from the mount.
- Riding is a travel option, like Cautious mode: the "Mounted (travel)" checkbox, always shown (Ramiro, 2026-12-28: when no hero of the party has a mount, clicking it explains why it can't be turned on), and a Mounted flag on travel steps of plans and macros. On a mounted trip each hero with a mount rides it: the mount carries its backpack plus the rider's weight, a fixed body weight (`carrying.riderBodyWeight`, 75, Ramiro) plus everything the hero carries, and the rider is no longer slowed by their own load. The mount moves at its travel speed times its own weight slowdown. A hero without a mount walks, and the party keeps the pace of its slowest member (base rule), so riding only speeds the party up when every hero rides. A mount above its capacity (with the rider on it) stops a mounted trip, as an overloaded hero stops any trip.
- When the heroes walk, a mount is a pack animal: it gives no speed, and its own load can slow the party or stop it like any member's.
- A mount does not fight, takes no part in combat and gives no protection from encounters. When the party is defeated, its mounts die with it and everything in their backpacks is lost for good; the hero keeps what they carry. Ramiro wants to elaborate this rule later.

## House

Ramiro, 2027-01-01. The player can build one house on the map. It keeps items, is a Safe place, keeps tamed animals and mounts, holds furniture, takes workstations, has a garden ("horta") and, in the biggest type, a stable ("estábulo").

- One house per game, and it belongs to the player: any party can use it. It is never destroyed and cannot be demolished.
- Building needs the kingdom's permission (Ramiro, 2027-01-01): a Building Charter, one for each house size (type). It is bought from the Chancellor of a Royal Chancery, a service a place can have (Places editor, "Royal Chancery"; Ramiro plans to allow it only in capitals later, and the game has no "city" concept, so any place can have one for now). The names (Royal Chancery, Chancellor, Building Charter) are Claude's, easy to rename. The charter belongs to the player like the house, is bought once for each type with the group's coins, and also covers an upgrade to that type; without it the first house or the upgrade to that type can't be started. The price of each charter is set on the house type (Houses editor, "Building Charter price", in coins); a type with no price set is shown as not for sale yet. Claude proposed the starting prices (Ramiro, 2027-01-01: "Proponha", he tunes them later): 10% of what the type's planks, ingots and herbs sell for at its minimum level (the `selling` prices of the economy), rounded to two significant digits: Type 1 59 silver, Type 2 38 gold, Type 3 24 platinum (recomputed on 2027-01-01 with the 1.5 level factor; the first proposal, 5,900 / 24,000,000 / 280,000,000,000 copper with the old factor, had left the herbs of Types 2 and 3 out by mistake). Buying is an action (by hand, plan and macro, Ramiro 2026-12-28 rule that plans and macros offer the same actions) and is skipped when it can't run.
- It is built on a walkable tile outside any place and outside any region (Ramiro may change this). The party must be on the tile to start it. The tile is Safe once the house stands: no encounters and Rest needs no shelter.
- There are several house types (`assets/data/content/house_types.json`, "Houses" tab of the content editor). Each has: a total per part, a minimum material level, its parts, a storage weight, a number of workstations, whether it allows plants, whether it raises animals and how many animals it keeps. Type 1, Type 2 and Type 3 are placeholders with the approved table; Ramiro names them and sets the values in the editor.
- A house can be upgraded to another type on the same tile, paying the full cost of the new type (no discount for what was already built). The current house keeps working until the new one is done. Claude's reading: any other type can be chosen (no order between types); what the house holds is never taken away by the change of limits.
- Construction works like training but with several skills (the house belongs to the three heroes). Each type lists parts, each with a skill: Carpentry (planks) and Blacksmithing (ingots) on every type, Gathering (herbs) on types with plants, Animal taming (tests only, no material) on types with animals. Every part needs the type's full total (it is not split between parts). The house is done when every part is full.
- A part's progress grows by tests like training: 1 to 100 + the skill points + its attribute points against the training difficulty (50); how far the total went past the difficulty is added to the part's progress, and a failure adds 0. One test takes `houses.testSeconds` (10 s). The player picks the part and the hero who builds (modal); a party builds one part at a time, another party on the tile can build another part. There are no encounters while building.
- Materials are put into the building site (the "house"): only the material of the part, at the minimum level or higher, and no more units than the part still needs. What does not fit stays with the hero. Units are used first in, first out. Each unit is worth progress (`houses.unitWorth`: plank 50, ingot 125, herb 37.5, by gathering time; Ramiro approved with the table): a part cannot go past what its used and deposited units are worth, a unit is used as soon as progress enters it, and a part with no unit left stops the action with its progress kept. Animal taming has no material.
- Building can be stopped and resumed at any time; the progress is kept.
- Storage holds items up to the weight of the house type. Any party on the tile puts items in and takes them out like a transfer between heroes. Locked stacks can go to storage but not into the building site.
- Kept animals: the house keeps tamed animals and mounts beyond the limit of one fighting animal per party. The animals and mounts kept together cannot pass the type's number. A kept animal taken out follows the normal rules (one fighting animal per party; a hero has at most one mount).
- Deposit is an action (by hand, plan and macro, Ramiro 2027-01-01 "Sim"): it puts items into the building site or the storage, with the same options as Sell (a number of units, all, or until a number is left), naming the hero or mount that carries them. Build is an action too (plan step "Build", macro, map menu on the house tile). Both follow the shared rules: an action that cannot run is skipped and the plan or macro goes on, so gather, travel to the house and deposit can be automated.
- The types are named by size: Cottage, Manor and Villa (Ramiro, 2027-01-01). Their numbers are starting values, edited in the Houses tab.
- Furniture (Ramiro, 2027-01-01): a piece of furniture is an item of the items catalog that names an effect and a duration (Items editor, "Furniture effect" and "Furniture bonus duration"; Ramiro registers them himself, none is shipped). It is crafted at the sawmill with Carpentry from planks like any crafted item (Items editor, "Crafting material": Plank) and is placed in the house with Deposit (destination "furniture"), as many pieces as the type has furniture slots (`furnitureSlots`; Claude proposed Cottage 3, Manor 6, Villa 12, to be tuned); pieces can be taken out again. A Rest in the house gives every hero and animal resting there the effect of each distinct piece (the same effect from several pieces counts once) as a Furniture bonus, for the piece's duration or until the creature rests again, whichever comes first: starting any Rest ends the furniture bonuses of the last one first, and a Rest outside the house gives none. Furniture bonuses count only the highest bonus of that type (see Bonuses); they act in and out of combat like any lasting effect, and the save keeps their bonus type.
- Workstations (Ramiro, 2027-01-01): the house can hold the same workshops a place has (forge, tannery, sawmill, jeweler, tailor, apothecary), working exactly as at a place (crafting, processing), as many as the finished type allows (`workstations`); each kind once. Installing one is built like a house part (Claude's reading of the construction base, Ramiro gave no cost): a site with a Carpentry part and a Blacksmithing part, each needing `houses.workstationTotal` (Claude proposed 2,500, half of a Cottage part; Balance screen, "Housing"), with planks and ingots put in, tests taken and the type's minimum material level, stopped and resumed like the rest. A finished house is needed first, the house can't be upgraded while a workstation is being installed, and a smaller type never takes installed workstations away.
- Garden ("horta", Ramiro 2027-01-01: planting needs a seed made from the herb at a workstation; the level of the herb is limited by the level of the house; rare herbs cannot be planted). A type that allows plants has `gardenPlots` plots (Houses tab; Claude's proposal Cottage 0, Manor 3, Villa 6). Seeds need no registration (Ramiro, 2027-01-01): every herb that is not rare has its own seed, named after it ("Mint Seed"), as heavy as the herb and worth `alchemy.seedPriceMultiplier` times the herb at the seed's level (2, tunable in Balance). Alchemy makes it at the Apothecary, a place's or the house's, from `alchemy.seedHerbs` of that herb (proposal 1) with the same test as any brew; the seed has the level of the herb it was made from. Planting is a Deposit step (destination "garden": by hand, plan and macro) that puts one seed into each free plot. A planted seed ripens after `houses.gardenGrowthSeconds` of play time (proposal 3,600, 1 hour) and then holds `houses.gardenYield` herbs (proposal 10) of its herb. The herbs are harvested with Gather herbs at the house (map menu, plan and macro, the same action, cycle and test as anywhere): at a house with a garden that action takes its herbs from the ripe plots, oldest first, instead of the terrain's; a failed test takes nothing from the plot, and with no ripe herb left the action is skipped. Each herb harvested has the level of its seed, at most the level of the house, which is its type's minimum material level (Cottage 1, Manor 7, Villa 14). A plot is free to plant again when its last herb was harvested. The house tile never rolls encounters, also while gathering. Seeds are not sold anywhere for now (Ramiro, 2027-01-01).
- Stable ("estábulo", Ramiro 2027-01-01: training an animal needs a stable; raising animals gives materials; offspring go to the idea bank). A house type that `raisesAnimals` has a stable (Claude's reading: Villa). Training an animal (Train animal) is possible only at the house with a stable, no longer at any Safe place. Every tamed creature record can list materials (Monsters editor, "Stable materials", more than one allowed; none is filled in). Claude's readings, numbers editable: each animal kept at a house with a stable makes `houses.stableUnitsPerHour` units per hour of play time (10), as many as `houses.stableStock` waiting (100); a creature with several materials makes each unit as one of them, all equally likely. The units wait in the stable until someone collects them with Collect from the stable, a gathering action (map menu, plan and macro, cycle `collection.stableActionTime`, 15 s) whose test is the hero's Animal Taming against the level of the material; a failed test takes nothing and a passed one puts one unit in the hero's backpack, like any gathering. A material that has no level in the catalog (wool) gets the level of the animal that made it. An animal starts making materials when it is left at the house (or when the house becomes a stable) and stops when it is taken out. A mount kept at the house makes nothing (Ramiro, 2027-01-01), so the stable materials of a mount's record are not used there. Picking one of several materials with equal chance, and a level-less material taking the animal's level, are confirmed by Ramiro (2027-01-01). With nothing ready the action is skipped.
- On the map the house shows its type's sprite (set in the editor like a place sprite); without one it shows a marker and the label "House".

## Resting outside a Safe place

Ramiro, 2026-12-27. Rest is the same action everywhere: it heals over time as it does at a Safe place, and everything that stops healing over time stops it. What changes outside a Safe place is that the party needs a shelter and can be ambushed.

- Without a shelter the party cannot rest outside a Safe place. Shelters are items of the items catalog with a coverage and two reductions (Items editor, "Rest shelter"). The catalog ships a Sleeping Bag and a Tent.
- The Sleeping Bag covers one hero: the party needs one for each living hero. The Tent covers the whole party: one is enough. Units can be in any hero's backpack.
- The shelter is used up when the Rest starts (one Rest, one shelter). A Rest that goes on after an ambush uses nothing more, and a Rest at a Safe place uses nothing.
- Shelters do not add up: a party with a tent and sleeping bags rests under the one that reduces the encounter chance most, and only that one is used up. When it takes several units of different levels, the highest levels are used first. When the sleeping bags used have different levels, the lowest level among them gives the reduction (Ramiro: the worst one counts).
- A sheltered Rest can be ambushed with the same chance as exploring (Ramiro, 2026-12-27): every encounter interval (`encounterInterval`) it rolls the chance of an Explore, which grows with the time without an encounter and starts over after one, as in Explore. On a place the encounter is the one of exploring the place's first level (the level's encounters, all its creatures, the level modifier; never the boss). Outside a place it is the one of traveling the tile (region and terrain lists, 94% one creature, 5% two, 1% all, and the travel protection of an animal).
- The shelter takes a percentage off that chance (relative: 20% reduction on a 50% chance leaves 40%). The reduction grows in a straight line with the shelter's level from the value at level 1 to the value at level 20 (Claude chose the straight line, Ramiro delegated the scale); the level of a shelter is the level of the leather it was made of. Tent: 20% at level 1, 80% at level 20. Sleeping Bag: 0% at level 1, 60% at level 20. The values are in the item, not in code.
- A fight that starts during a Rest goes by the normal combat rules; when it ends the Rest goes on.
- Crafting (Ramiro, 2026-12-27): the Tannery crafts both with Leatherworking, from leather of any level, like the leather equipment: the Sleeping Bag takes 1 leather and the Tent 5, and each comes out at the level of the leather. Weight is half the leather used (3.75 and 18.75) and the base price is the leather's worth times the quantity times 1.5 (1,125 and 5,625 copper at level 1), as for other crafted gear.
- Any item can name a crafting material kind and quantity in the Items editor ("Crafting material"), which makes it craftable at the workshop of that kind.

## Safe Places, Merchants and Churches

Confirmed:

- The concept of a city no longer exists. What a place offers is added directly to it, at any place (for example, a merchant or a church inside a cave).
- A place can be marked as Safe: no encounters happen there.
- Regions have no Safe flag: only places do.
- A place can have several merchants. Each merchant defines the kinds of items it buys. An item can only be sold where a merchant buys its kind.
- A place can have several churches, including churches of different gods. A church can have a god's name for description.
- Merchants, churches, taverns, masters and workshops can use their service labels as names.
- Heroes are only resurrected at a place with a church. The spirit doesn't travel by itself: the player has to make the spirit travel to a place with a church.
- A single place is marked as the Starting place; the game starts there.
- Dungeon/EnterDungeon is outside the immediate focus and stays a late TODO.
- When dungeons return to scope, they must have their own design before implementation.

Pending decision:

- Define whether merchants sell items to the player and whether each one has its own prices.

## Rules and data are always read live

Ramiro, 2026-12-15: nothing worked out by a rule is ever stored. A value such as maximum life is a formula that runs every time it is read, so a rule or data changed in the editor applies at once, saves already written included. Only what really happened stays in a save: current life, spent points, progress, items, effects. A creature refers to its race, template and archetype and reads from them; a weapon refers to its template; none of them is copied. A hero saves only the attribute points it owns (initial plus distributed or trained); the race bonus is added when the attribute is read. Equipment is saved as which piece it is, its level, its material and its state; its name, stats and weight are read from the current template and material.

## Bestiary

Confirmed (Ramiro, 2026-12-15):

- The Bestiary holds what the player has learned about each kind of monster. It is game-wide (not per hero or party) and counts per monster, never per race.
- Learning works like training with a master: every living hero takes one Lore test (1 to 100 + Lore points + Wisdom points) against 50 for each monster killed. Three goblins killed means three tests for each living hero, and a dead hero does not test. The tamed animal does not test (Ramiro, 2026-12-28). Each test adds to the monster's progress how far its total went past 50 (a failure adds 0). There is no cap.
- A passed test can raise Lore and Wisdom as if the target were level 20 (`bestiary.progressionLevel`, same value as training).
- A monster killed for the first time gets its entry even when every test failed (progress 0).
- Tiers revealed by the progress (`bestiary` in game_config.json, shown in the Balance screen): attributes at 150, skills at 300, weaknesses at 500, everything else at 800.
- Roll history shows the tests as "Bestiary test".
- Monster sheet (Ramiro, 2026-12-15): clicking an enemy during a combat opens its sheet. The name is always shown; each part appears once the progress of that monster's kind reaches its tier: attributes (150), skills (300), weaknesses and resistances (500), and details (800). A part that is not revealed says when it will be. The sheet header shows the progress and the next threshold.
- The sheet never shows the monster's level (Ramiro, 2026-12-15: showing it makes no sense). The details part holds life, spirit points, equipment, powers, innate effects, innate property bonuses and drops. The weaknesses part holds the damage reactions (more or less damage taken by type, and effects a damage type applies). Innate effects and drops sit in the details tier because the tiers named by Ramiro are attributes, skills, weaknesses and "everything else".
- The Bestiary screen (button "Bestiary" on the dashboard) lists every monster killed with its progress and the tiers already learned. Its Open button shows the sheet of that kind of monster with only what does not depend on level (Ramiro, 2026-12-15): the attribute bonuses of the kind (150), its skill bonuses (300), weaknesses and resistances (500) and, at 800, powers, innate effects, innate property bonuses and drops. The attribute and skill bonuses are those of its race plus its own (and its archetype, for skills). The points of attributes and skills, life, spirit points and equipment are shown only on the sheet of a monster in combat.

## Place Knowledge and Gossip

A place is revealed on the map when a hero in the selected party knows about it. Heroes keep this knowledge when changing parties, and it is saved with them. Traveling through an unknown place leaves it undiscovered. The party must know a place before it can Explore there.

Every hero knows the Starting place from the beginning, including heroes from older saves. When heroes join a party, each of them learns the places the others know (Ramiro, 2026-12-15). A ghost can only travel to churches the party knows.

A place can offer taverns. Each tavern has its own Gossip entries. Each entry contains the text shown to the player and can reveal any configured places. An entry can give a hint without revealing a place.

Gossip works like training (Ramiro, 2026-12-28). Each gossip has its own total to fill, set on the gossip in the tavern form of the content editor (`requiredProgress`, above 0; the two gossips already registered hold 500, the value of a training, only as a starting value until Ramiro sets them). Listening takes the time of one test (20 seconds, see Hero Actions). At the end of that time the game draws one of the tavern's gossips with equal probability, whether or not it is already full, and takes the test for it: 1 to 100 + Persuasion points + Charisma points against the difficulty of a training test (50). The test adds to the gossip how far the total went past the difficulty, and a failure adds 0. The progress never goes past the total. A gossip that reaches its total gives its text and every place it reveals to every hero in the party (Ramiro, 2026-12-15); one that is still short shows only its progress, since Ramiro left what it says before that for later (he plans to turn gossip into a conversation, with several lines sent in turn). A complete gossip that is drawn again shows its text again, and the test still counts as a Persuasion test.

The player picks the hero who listens on the Gossip screen, as for any action that has a hero (modal, starting on the leader; Ramiro, 2026-12-28); that hero takes the test, and a hero who dies or leaves the party ends the action. The progress belongs to the party, as the known places do: the party's progress on a gossip is the highest any of its heroes has, a test raises it for every hero in the party, and when heroes join a party each takes the highest progress any of them has on each gossip, together with the places. The progress is saved on each hero.

The Gossip screen (the `Gossip` button of the tavern row, or the tavern in the map menu) shows the tavern's name, how many gossips it has and how many are complete, the listener button, a `Listen` button (`Add gossip` while drafting a plan), the current test with its time, and every gossip with a progress bar. A gossip shows "???" as its title, with its progress, until it is complete; a complete one shows its text. The history records each test: "???" with the progress, or the text when the gossip is complete.

## Crafting and Economy

Confirmed:

- There are crafting skills:
  - Blacksmithing, for weapons and armor.
    - Carpentery.
  - Leatherworking.
  - Tailoring.
  - Tinkering, for jewelry.
  - Alchemy.

Confirmed:

- There are materials that can be used for crafting.
- Mercantilism exists as a skill.

Confirmed (blacksmithing):

- Equipment doesn't define which material to use. The catalog entry gives the material kind (Ingot, Leather or Timber) and the quantity per item. Equipment without a material kind can't be crafted.
- The player chooses the material when crafting, among the ones of the right kind the crafting hero carries. The workshop lists what any hero of the party carries; pressing Craft opens a modal with the heroes who can craft it, each with their success and material-loss chances (Ramiro, 2026-12-20). A metal weapon can be made from an ingot of any metal.
- Smelting: at the forge, 5 ores of the same metal become 1 ingot of that metal, which weighs 2.5x one ore. Smelting follows the same rules as crafting (Blacksmithing test against the ore's level, time per attempt and loss of the material on the second failure in a row). Values under `smelting` in game_config.json.
- A merchant who buys ore also buys ingots.
- Tanning (2026-12-07): at the tannery, 1 raw leather becomes 1 tanned leather of the same level and weight (7.5), with a Leatherworking (Agility) test. Values under `tanning`.
- Sawmill (2026-12-07): 1 log becomes 2 planks or 2 timbers, with a Carpentry (Strength) test. Plank is for furniture and houses (no use yet); timber is for weapons. Values under `sawing`.
- Tanning and sawing follow the smelting rules (time per attempt and loss on the second failure in a row).
- A Tailor makes one Bandages from one Wool or one Cotton, keeping the material's level and weight. The crafting test uses Tailoring. A Tailor service can be configured on a place in the editor. The recipe quantities and weight multiplier are set under `bandageCrafting`.
- Each workshop crafts the equipment of its material: forge (ingot, Blacksmithing), tannery (leather, Leatherworking), sawmill (timber, Carpentry). Places list forges, tanneries and sawmills in the editor.
- Leather pieces: Leather Armor and Studded Leather Armor (chest armor, 2/4/6 like metal ones); Leather Boots, Gloves, Belt, Hood, Bracer and Helmet (Ramiro, 2026-12-24) use 1 leather. Padded Armor is cloth (Tailoring, to be discussed).
- Metal pieces (Ramiro, 2026-12-24): Chain Mail, Brigandine, Scale Mail, Plate Armor, Splint Mail and Full Plate are ingot chest armor (2/4/6 by category); Great Helm, Gauntlets and Greaves use 1 ingot. They are crafted at the forge.
- Jewelry (Ramiro, 2026-12-24): Ring, Necklace and Bracelet take 3 gems of one kind and 1 ingot, made with Tinkering at the jeweler. The ingot can be any metal of the gems' level or higher; the player picks it at the jeweler. The gems alone give the piece its level, its name (such as "Ruby Ring") and the test's difficulty. The second failure in a row loses the gems and the ingot.
- Weight of crafted gear other than weapons, shields and chest armor (Claude chose it, Ramiro allowed, 2026-12-24; editable in the editor): Great Helm, Gauntlets and Greaves weigh 3.75 (half an iron ingot); Leather Boots, Gloves, Belt, Hood, Bracer and Helmet weigh 3.75 (half a leather); Ring, Necklace and Bracelet weigh 0.5.
- Shoes, Sash and Girdle have no crafting material yet (to be defined).
- Quantity and weight by size (Ramiro, 2026-12-07; `EquipmentMaterialRule`): an ingot or timber weapon uses 1/2/3 units (Light/Medium/Heavy); ingot or leather chest armor uses double, 2/4/6 (Light/Medium/Heavy). The equipment weighs half the weight of the material used. The quantity and weight of these pieces aren't editable in the editor; other equipment keeps editable quantity and weight.
- Non-crafted equipment (the hero's starting weapon, monster equipment) is iron (`standardEquipmentOre` in game_config.json). The hero's starting weapon is level 1; a monster's item gets its level from the magic level roll (Ramiro, 2026-12-14, see Monster magic level). Monsters with other materials will come later.
- The hero starts with an iron Longsword, level 1. The goblin uses an iron Spear. Club is timber; the other weapons are ingot. Armor can't be wood.
- Difficulty comes from the material, not the equipment: a silver dagger is harder to make than an iron one.
- A crafted item has the material's level, a name in the format "Silver Dagger" and goes into the inventory of the hero who crafted it.
- Crafting only happens at places with the recipe's workshop listed on the place.
- The crafter is the hero the player picks, using the workshop's skill. Armorcrafting and Bowcrafting were removed.
- Each attempt is a test of the workshop's skill (see Skill Tests) against the material's level, with the gathering and crafting formula (Ramiro, 2026-12-10): 1 to 100 + 4 x points against 120 + 40 x (level - 1), so a hero at the material's level has a 20% chance and each extra point adds 4%. Smelting, tanning and sawing follow the same rule.
- A failure loses only the time and the attempt repeats. The second failure in a row on the same item also loses the material, and the next item starts with no failures.
- Each attempt can raise the workshop's skill and its attribute.
- Time per attempt and failures in a row to lose the material (2) are under `crafting` in game_config.json.

Confirmed (alchemy, Ramiro, 2026-12-24):

- Alchemy makes potions and elixirs from herbs. A potion has an instant effect and can also carry an effect, usually short; an elixir gives an effect that lasts long (1 hour of play time).
- A potion takes 5 herbs and an elixir takes 20 herbs.
- Each herb makes a different potion; the herb's level does not change what the potion does.
- A creature carries only one elixir at a time (Ramiro, 2026-12-24; for every creature by the creature rule). Using another elixir replaces the effect of the one it carries; using the same elixir again starts its time over, like any effect applied again. An elixir does not replace effects from other sources. An item is an elixir when its "Elixir" box is checked in the Items editor (shown with the effect of a consumable); an elixir needs an effect.
- The strength of a potion's or elixir's effect is fixed: it does not scale with anyone's points.
- The Alchemy test uses Wisdom.
- Potions and elixirs are sold to merchants with "Buys items"; there is no separate potion mark.
- Built (2026-12-25), on the base every workshop uses (screen, plans, macros, test, failures): a herb can name, in the Materials editor, the potion and the elixir it brews, both items of the items catalog (the potion list shows consumable items, the elixir list shows elixirs). The herb's screen also shows and edits what each of them does: what it restores, its effect, the effect's duration and the effect's parts (an elixir's effect is still its own Elixir box in the Items editor). Those edits are saved into the items and effects catalogs, which stay the only place that data lives. A potion takes 5 of that herb and an elixir 20 (`alchemy` in game_config.json, Balance screen). Brewing happens at an Apothecary (Ramiro, 2026-12-25), a workshop places list in the editor like the others; Pilpothar has one.
- The test is the crafting test (1 to 100 + 4 x points against 120 + 40 x (level - 1)) with Alchemy and Wisdom against the herb's level; the second failure in a row loses the herbs. Each level of a herb is its own stack and its own order, as in every workshop. The brewed item takes the herb's level, as every crafted item takes its material's level, and is priced from its base price on the usual level curve.
- A consumable item can restore life and Spirit Points at once (Items editor: Restores life, Restores Spirit Points), besides its effect. The life it restores is a direct heal: "Can't be directly healed" stops it, as it stops heal powers. Using an item applies its effect first and then restores, so a maximum life the effect raises counts.
- The Primordial herbs (Ramiro approved the table, 2026-12-25, "por hora"; values chosen by Claude, Ramiro delegated them and will adjust). Potion effects last 60 seconds, elixirs 1 hour. Every effect is its own effect in the catalog.

  | Herb | Potion (5 herbs) | Elixir (20 herbs) |
  |---|---|---|
  | Primordial Herb | restores 30 life | LifeRegen +25 |
  | Primordial Algae | restores 20 Spirit Points | Agility +5 |
  | Primordial Bark | Protection +4 | Vitality +5 |
  | Primordial Shrub | AttackSpeed +10 | Strength +5 |
  | Primordial Moss | CastingSpeed +10 | Wisdom +5 |
  | Primordial Mushroom | SpecialPower +10 | Intuition +5 |
  | Primordial Flower | Evasion +10 | Charisma +5 |

- Weight and price (Claude's estimate, Ramiro allowed): the brewed item weighs half the herbs it takes, as crafted gear weighs half its material (potion 1.25, elixir 5), and its base price is the herbs' worth times the equipment multiplier (1.5): potion 1,410 copper, elixir 5,640 copper at level 1.
- Using an item is the Use item power (Ramiro, 2026-12-25), the same for every creature in and out of combat. It is instant (casting time 0), has a cooldown, is repeatable between heroes and goes only to its user (Caster only: a creature uses an item only on itself; harmful throwing potions are an idea for later). Being one power, it has one cooldown for every item: 30 seconds to start with (Claude's value, Ramiro will adjust it in the Powers editor). It costs no Spirit Points and is a technique, so what stops techniques stops it.
- In combat, a strategy rule with Use item names the item it uses (the Item field, offering every item that can be used). When the rule comes up, the creature uses one unit of that item from its own backpack, the lowest level it carries first; a creature that carries none, or still waits for the cooldown, goes to the next rule. The unit is taken when the use begins, as a cost. The item works as outside combat: the creature carries its effect for its duration beyond the combat too, then gets back what it restores; an elixir takes the former elixir's effect out of the combat as well. The combat log says "Aria used Primordial Herb Potion and restored 30 life."
- Use item is learned like any other power (Ramiro, 2026-12-26: "vou fazer ter que aprender"); heroes still start without powers. A hero who has not learned it uses no item anywhere: not in the strategy, not with the backpack's Use button and not in a step of a plan or macro. The master of Rymora Crossing, the starting place, teaches it (Ramiro, 2026-12-26) for 30 copper and 60 seconds, as Apply Bandages (Ramiro's "ok" to that proposal); being repeatable, every hero can train it there.
- Outside combat, the backpack's Use button goes through the same power and waits for the same cooldown (the button shows the seconds left). For a hero who has not learned the power the button stays off and says why ("Aria must learn Use Item to use items."). A Use item step of a plan or macro is skipped when the hero has not learned the power, still waits for the cooldown or no longer carries the item.

Using items (Ramiro, 2026-12-24; implemented):

- A consumable item of the items catalog can carry an effect of the effects catalog and a duration in seconds (Items editor: Effect and Effect duration, shown when Consumable is checked).
- Outside combat, a living hero who knows the Use item power uses one unit with the Use button of the backpack (Inventory and Hero status), once the power's cooldown is over. Using it is immediate and does not stop the party's activity. In combat, items are used by the strategy (see the Use item power above).
- The hero carries the effect for its duration in play time, in and out of combat: every combat the hero starts applies it for the time it has left, and the time keeps running outside combat. The effect is saved with the hero. Using an item whose effect the hero already carries starts its time over, like an effect applied again in combat.
- While a macro is being recorded, using an item adds a Use item step: the same hero uses one unit of the same item. While a plan is being made, the button of the backpack reads Plan use and adds the same step to the plan (Ramiro, 2026-12-28).
- Removing an effect in the editor also removes it from the items that give it (an elixir that loses its effect stops being an elixir).
- A bonus is a bonus (Ramiro, 2026-12-24): outside combat, the attribute and property bonuses and penalties of the effects a hero carries count wherever the value is read: gathering, crafting, training, Gossip and Stealth tests, carrying capacity (Strength), maximum life (Vitality) and passive recovery. They have no bonus type, so only the best bonus and the worst penalty count.
- The whole effect acts outside combat (Ramiro, 2026-12-24: "faz usar", no limit). Damage and healing over time tick in play time with the same interval and amount as in combat (percent of maximum life or fixed value). Effect damage outside combat follows the combat rules: it ignores protection and fortitude, counts the weaknesses and resistances of its type, is never less than 1, and applies the effects the hero answers that type with, for their minimum duration. Healing over time never passes the maximum life. Restrictions stop what they take away: Can't heal over time stops every healing over time: heal over time effects, passive life recovery and Rest. In combat the effect acts only through the combat, so nothing ticks twice.
- A hero whose life an effect takes to zero outside combat dies, like a death in combat (Ramiro, 2026-12-24: "ele morre"), and the existing death rules apply: the hero becomes a ghost and revives at a church; if the whole party is dead, the party-death rules apply (plan and macro stop, the player moves the spirit to a church). The hero's gathering, crafting or training stops, as gathering and crafting already did when their hero died. The history records "Died from {effect}".

Pending decision:

- Define recipes.
- Define whether material quality affects item quality.
- Define whether Mercantilism affects price, negotiation, shops or production.

## Game Interface as a Product Rule

The content editor saves valid form edits automatically after a short pause. Painting a map tile writes the change immediately. A new power or offhand item is saved when leaving its draft so the type can be chosen before the record is created. Validation errors stay visible until the form is corrected, and destructive catalog removals keep their confirmation.

Confirmed:

- The player needs to see the current hero.
- The player needs to see the current hero's name and level.
- The player needs to see the action queue.
- The player needs to see the current action's progress.
- In the game and in the content editor, selectors for growing lists show the current value in a single editable field. The field is empty when no value is selected. Clicking it opens a scrollable list of options below, and typing filters the list immediately.
- Content editor (Ramiro, repeated several times, last on 2026-12-16): there are no Add buttons anywhere. A single-value field is always shown, empty or with "None". A list of several entries always ends with one empty row ready to use: filling it in adds another empty row below, and empty rows are not saved. Remove stays on the filled rows. When it is unclear whether something is a single value or a list, ask Ramiro.
- Content editor (Ramiro, 2026-12-16): there are no accordions or collapsible sections. Sections are tabs of the form (`FormTabs`), with no tab inside another tab: a creature has the tabs General, Attributes, Skills, Properties, Innate effects, Weaknesses and resistances, Equipment, Powers, Strategy and Loot; a race has Attributes, Properties, Innate effects, Weaknesses and resistances and Powers. The only tabs inside a tab are the encounters of a list (one tab per encounter, named after it), such as in the Levels tab of a place. A place has the tabs General, Levels, Services and Workshops (Ramiro, 2026-12-17: one Levels tab, the level chosen in a dropdown). The dropdown lists Level 1, Level 2... and an empty New level at the end; filling New level creates the level. The level shown holds its level modifier, boss encounter, boss loot and encounters.
- Game layout (Ramiro, 2026-12-23): the party menu on the left (parties, Manage party, Inventory, Hero status, History, Bestiary, Combat, Macros and the program controls) is always on screen. Pressing one of its buttons changes only the center: the screen opens there, and pressing another button replaces it. The center shows the map by default, with the hero card, the plan, the current activity and the local activities beside it. There is no separate Places card and no Map button: the map is the main screen. The screens opened from the menu have no Back button (Ramiro, 2026-12-23): choosing a party in the menu, even the one already selected, returns to the map (the screens belong to the party that was selected when they opened). Screens opened from inside another screen or from a map action (Strategy, Empty backpack, the monster sheet, Masters, workshops) keep their Back button. The Cautious mode checkbox sits in the hero card.
- In combat, the player needs to see life.
- In combat, the player needs to see attack progress.
- In combat, damage, healing and critical events can be highlighted.

Pending decision:

- Define which information must always be shown.
- Define which information appears only when a hero is selected.
- Define whether the player can set combat priorities.

## Known Prototype Inconsistencies

This information exists in the old prototype, but must not become a final rule without an explicit decision:

- CbtTriggerType uses the same value for CriticalDamage and SpellName.
- The aggro formula needs to be validated against the design intent.

## Decisions Made

1. [Confirmed] Language: English kept.
2. [Postponed] Properties with pending definitions remain listed under Properties. [Confirmed] Spirit Points are spent on powers.
3. [Confirmed] Progression: by use (attributes and skills).
4. [Confirmed] Combat: automatic by cooldown, legacy formulas kept (values adjustable later).
5. [Confirmed] Death: ghost, spirit moved by the player to a church, revival there. Body recovery of items is planned, not implemented yet.
6. [Confirmed] Inventory: per hero; a hero takes equipment and carried items when changing party. Coins belong to the party.
7. [Confirmed] Materials: the list comes from Ramiro's materials spreadsheet (see Materials).
8. [Confirmed] Cities replaced by Safe places, merchants and churches configured on each place. [Postponed] Dungeon/EnterDungeon: late TODO, don't implement now.
9. [Confirmed] Crafting: forge, tannery, sawmill, tailor, jeweler and apothecary implemented. Tailoring produces Bandages. Tinkering makes jewelry at the jeweler. Alchemy brews potions and elixirs from herbs at the apothecary.
10. [Confirmed] Pure idle in v1. ValiantPoints as a player resource (details postponed).
11. [Confirmed] No offline progress: the game only advances while it is open.
12. [Confirmed] New game: title screen, single save, and the player creates the three heroes (name, race, weapon, 20 attribute points and 50 skill points to distribute). See New Game and Character Creation.

## Pending Decisions Still Valid

- Define the function of SpecialHit, PowerDefense, ValiantPoints, Reaction and Life.
- Define attribute limits beyond character creation.
- Define skill categories (combat, gathering, crafting, magic, survival, social, knowledge).
- Define skill limits beyond character creation.
- Define the exact social interaction rules (Charisma + Mercantilism).
- Define bard skills and their relation to Charisma.
- Define whether properties improve naturally or only through bonuses/equipment.
- Define final difficulty and progression values.
- Define whether there is a progression limit.
- Define whether damage is an integer or a decimal.
- Define how long the body stays available after death.
- Define what happens to items not recovered from the body.
- Define the inventory slot limit.
- Define final material values.
- Define the crafting uses of each material.
- Define detailed shop rules.
- Define crafting recipes.
- Define whether material quality affects item quality.
- Define the function of Mercantilism.

## Idle

Confirmed:

- First version: pure idle. The player programs actions and switches between parties.
- There is no offline progress: actions only run while the game is open (Ramiro, 2026-12-06).
- Possible future: player interaction while professions run could speed up the action (not decided).

## Valiant Points

Confirmed:

- ValiantPoints: a player-level resource (not party or hero).
- ValiantPoints can be used to give extra actions in combat.
- Planned concept, details postponed.

## Governance Rule for This Document

No rule marked as a pending decision may be treated as if it were decided.

No new rule may be added to this document without an explicit decision from the creator.

When a decision is made, it must leave "Pending decision" and become "Confirmed".
