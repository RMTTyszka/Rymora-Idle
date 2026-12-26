# Roll journal

Created: 2026-12-15
Architecture: `docs/architecture/data.md` (section 4)

The game records every roll it makes in a file, silently, so balance can be analyzed outside the game. The journal never shows
in the UI and does not depend on the advanced history view.

## Where the files are

`user://balance/rolls-<start UTC>-<id>.jsonl`, one file for each run of the game (on Windows, `%APPDATA%\Godot\app_userdata\<project>\balance\`).
Starting a New Game deletes every earlier journal file (Ramiro, 2026-12-15: the records restart at each new game); loading a save keeps them and starts a new file. Nothing else rotates or deletes them. A hit line is about 0.6 KB.

The format is JSON Lines: one JSON object per line, UTF-8, keys in camelCase, absent values omitted. In Python:
`pd.json_normalize([json.loads(line) for line in open(path)])` flattens `terms` into `terms.skillPoints` and so on.

## Fields

| Field | Meaning |
| --- | --- |
| `sequence`, `session` | Order of the roll inside its run, and the run it belongs to (the file name). Joining files keeps both. |
| `utc`, `playTimeSeconds` | Real time and the game's play time when the roll was made. |
| `kind` | The kind of roll (below). |
| `partyId`, `x`, `y`, `zoneLevel` | The party that rolled, where it stood and the level of the zone. |
| `encounterId` | The encounter being fought, for rolls made in combat. |
| `actor`, `actorSide` | Who rolled, and whether it was a `hero` of the party or a `monster`. Absent for rolls nobody made (encounter chance). |
| `actorLevel`, `actorPoints` | The actor's level, and every attribute and skill point it has. A hero's level is not calculated in the game (it stays 1; Ramiro 2026-12-15: no formula wanted), so use `actorPoints` for heroes. |
| `target`, `targetLevel` | The opposing creature and the level the roll was made against: the opponent's level, the material's level, or the zone's. |
| `subject` | What the roll was about: a material, a power, a stat, an encounter. |
| `skill`, `attribute` | The skill and attribute that scored the roll, when it had them. |
| `die`, `dieMin`, `dieMax` | The die and its range. Fixed bases (a defense) have `dieMin = dieMax = die`. |
| `total` | The die plus every input of the actor. |
| `threshold` | For a test, what the total had to reach or beat: the opposing total or the difficulty. For a chance, the highest die that succeeds. |
| `margin` | `total - threshold`, for tests only. |
| `success` | The outcome, when the roll has one. |
| `terms` | Every input by name, such as `skillPoints`. Names starting with `opponent.` are the side rolled against. |

## Kinds

Tests (the die is added to the inputs): `collection`, `crafting`, `training`, `gossip`, `cautious` (skill tests, terms `skillPoints`,
`attributePoints`, `pointsMultiplier`, `baseDifficulty`, `difficultyPerLevel`); `hit` and `evade` (terms of both sides: `skillPoints`,
`attributePoints`, `hitProperty`, `weaponHitBonus`, `weaponHitModifier`, `shieldHitPenalty` (negative) against `opponent.defenseBase`, `agilityPoints`, `tacticsPoints`,
`evasionProperty`, `armorEvasion`); `powerTest` and `powerResistance` (`skillPoints`, `attributePoints`, `specialHitProperty`,
`offhandSpecialHit` against `opponent.defenseBase`, `skillPoints`, `attributePoints`, `powerDefenseProperty`); `effectTest` (`skillPoints`,
`attributePoints` against the difficulty).

Chances (success when `die <= threshold`): `critical`, `counter`, `skillProgression`, `attributeProgression`, `encounterCheck`,
`encounterSource`, `lootDrop`, `bonusMaterial`. Progression terms: `pointsBefore`, `difficulty`, `chanceMultiplier`.

Amounts and draws: `powerAmount` (the damage or heal roll; `total` is what was dealt, terms are `term.<stat>` contributions, `lifeScalingMultiplier`
and `specialPowerProperty`), `initiative` (`total = die + agility`), `powerDelay` (`total = die + skillPoints (Tactics) + attributePoints (Agility)`, `subject` = the delay in seconds it gave), `materialSelection`, `encounterSelection`, `encounterCreatures`.

Both lines of an opposed test (`hit` then `evade`, `powerTest` then `powerResistance`) are written, each from its own side, so they are
consecutive by `sequence`.

## Not recorded

The magic level roll of monster equipment, which happens when a monster is created (Ramiro 2026-12-15: not wanted), and the picks that only choose a text (gossip line).
