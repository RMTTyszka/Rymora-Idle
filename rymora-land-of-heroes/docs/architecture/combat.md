# Combat - Rymora Land of Heroes

Created: 2026-05-23
Business rules: `docs/rules/rpg-bible.md` (sections Combat, Target Selection, Hit and Evasion, Damage, Critical Hits, Counterattack)
General architecture: `docs/architecture/overview.md`

---

## 1. Purpose

The **Combat** domain covers the combat instance, participants, cooldowns, target selection, attack resolution, result events and victory/defeat conditions.

Combat does not own:
- visual bodies on screen
- floating text
- cameras
- buttons or panels

---

## 2. Combat start

1. While traveling, World detects an encounter.
2. Application creates a `CombatInstance` with the participants (the Party's heroes + the encounter's monsters).
3. The Party sets `IsInCombat = true`.
4. The Godot adapter instantiates visual bodies if the Party is the selected one.

---

## 3. CombatInstance

```csharp
public sealed class CombatInstance
{
    public IReadOnlyList<Combatant> Heroes { get; }
    public IReadOnlyList<Combatant> Monsters { get; }
    public CombatState State { get; } // Ongoing, HeroesVictory, MonstersVictory
    public event Action<CombatEvent> OnEvent;
}
```

`Combatant` wraps a hero or monster with combat state:

```csharp
public sealed class Combatant
{
    public Creature Creature { get; }
    public WeaponCooldown MainHandCooldown { get; }
    public WeaponCooldown? OffhandCooldown { get; }
}

public sealed class WeaponCooldown
{
    public WeaponTemplate Weapon { get; }
    public float CurrentCooldown { get; set; }
    public float TotalCooldown { get; }
}
```

---

## 4. Turn

Automatic combat by cooldown. `CombatInstance.RunTurn(float deltaTime)`:

1. Heroes: for each living hero, reduce each weapon's cooldown by `deltaTime`. If the cooldown <= 0, attack with that weapon.
2. Monsters: same process.
3. Check victory/defeat conditions.

Each combatant attacks with the main weapon. If there is an off-hand weapon, it has its own `WeaponCooldown` and resolves an independent attack.

### 4.1 Cooldown

`TotalCooldown = weapon.AttackSpeed / (1 + Combatant.AttackSpeedBonusOf(weapon))`, where the bonus is `max(-0.99, AttackSpeedConfig.BonusOf(points))` and `points = GetProperty(AttackSpeed) + Agility level x pointsPerAgilityLevel + Creature.WeaponBonus(weapon, AttackSpeed)` (AttackSpeed is in points, each worth `percentPerPoint` %, 2% by default; effect modifiers on AttackSpeed are points too). Agility level is `GetAttribute(Agility)`; the weapon term is 1 point per weapon level above 1 and applies only to that weapon's cooldown, so each `WeaponCooldown` keeps its own `AttackSpeedBonus`.

A Fast monster (see 5.1) multiplies the speed `1 + bonus` by `Creature.Rank.AttackSpeedMultiplier` inside `Combatant.AttackSpeedBonusOf`, so the cooldown of every weapon is divided by the multiplier of its rank and everything that follows the bonus (`ChangeAttackSpeed`, saved cooldowns) follows this too. A monster with extra weapons has one more `WeaponCooldown` for each, in `Combatant.ExtraCooldowns`, and `Combatant.Cooldowns` lists main hand, off hand and extras; each one attacks on its own.

The cooldown is reduced every tick by `deltaTime`. `AttackSpeed` speeds up attacks by lowering `TotalCooldown`, not by doubling the cooldown's progress.

---

## 5. Target selection

Target = the enemy with the highest aggro.

```
aggro = targetingConfig.LowLifeWeight * (1 - currentLife / maxLife)
      + targetingConfig.ThreatWeight * combatant.Properties.Threat
```

The less life, the higher the aggro if `LowLifeWeight` is positive. The final weight stays in configuration until the targeting rule is validated.

### 5.1 Rank abilities

`Creature.Rank` is a `MonsterRankProfile` (`MonsterRank` Normal/Superior/Elite plus `MonsterRankAbilities` flags Area, Fast, ExtraWeapons; Core/Content). Every number comes from the multiplier of its rank (`Multiplier`: 1, 2, 3): `LifeMultiplier`, `AreaTargets`, `AttackSpeedMultiplier` and `ExtraWeaponCount` (multiplier - 1). `Creature.MaxLife` multiplies the whole formula result by `LifeMultiplier` on every read. `CombatInstance.ChooseAttackTargets` takes the living opponents in aggro order, highest first, and keeps `AreaTargets` of them (1 for anything without Area); `ResolveAttack(source, targets, weapon)` strikes each target with its own hit and damage test and applies the damage on attack of the attacker once. Powers and counterattacks are not affected by the abilities.

---

## 6. Attack resolution

### 6.1 Hit

```
hitRoll = combatRandom.Roll(combatConfig.HitRollRange) + weaponSkill + weaponAttribute + Hit + weaponLevelHit + weaponSizeHitMod - shieldHitPenalty   (ShieldStats.HitPenalty of the worn shield: 0, 5 or 10)
// weaponLevelHit and weaponLevelDamage come from the level of the weapon making the attack (main hand or off hand) and apply to its attacks only
evadeRoll = combatConfig.DefenseBase + Agility + Tactics + Evasion + armorEvasion   // the defender does not roll

hit = hitRoll >= evadeRoll
```

### 6.2 Damage

```
baseDamage = weaponDamage * weaponSizeMultiplier
skillDamage = weaponSkillValue + Armslore
attributeDamage = damageAttributeValue
bonusDamage = AttackDamage + weaponLevelDamage   (weaponLevelDamage: the level bonus of the weapon used, not a global property, multiplied by weaponSizeMultiplier)

rawDamage = baseDamage + skillDamage + attributeDamage + bonusDamage

fortitude = Parry + shieldParryLevels + Vitality + Fortitude   (shieldParryLevels = ShieldStats.ParryPerLevel x shield level)
protection = Protection + armorProtection        (category protection x armor level)
penetration = weaponPenetration + ArmorPenetration   (size penetration, whatever the weapon level)
effectiveProtection = max(0, protection - penetration)

D = max(0, rawDamage - fortitude)
finalDamage = D == 0 ? 0 : D * D / (D + effectiveProtection)   // CombatInstance.ApplyProtection
landed = max(CombatInstance.MinimumDamage (1), finalDamage * critical * damage type reactions)   // FinalDamage
```

### 6.3 Critical hit

```
criticalChance = Critical - target.Resiliense + weaponVsArmorModifier
if critical: finalDamage *= combatConfig.GetCriticalMultiplier(CriticalDamage)   // BaseCriticalMultiplier + CriticalDamage / 100
```

Weapon vs armor modifier:
- Light vs Light: bonus
- Heavy vs Heavy: bonus
- Medium: smaller bonus
- other combinations: penalty

### 6.4 Counterattack

If the attack misses and wasn't a counterattack:

```
counterChance = Counter + weaponCounterPotential + weaponVsArmorCounterMod
if it passes: the defender attacks the attacker
```

- Light vs Heavy: counterattack bonus
- Heavy vs Light: counterattack bonus

---

## 7. Combat events

`CombatEvent` carries the result of each action:

```csharp
public sealed record CombatEvent(
    Combatant Source,
    Combatant Target,
    EventType Type, // Hit, Miss, Crit, Counter, Kill, Death
    float Damage,
    bool IsCritical,
    bool IsCounter
)
```

Events are published so Godot adapters can render them (floating text, animations).

---

## 8. Combat end

Every `Kill` event of a monster is counted in `CombatStatistics` and studied for the Bestiary (`GameApplication.StudyMonster`): each living hero of the combat rolls a Lore test against `BestiaryConfig.TestLevel` (a first level target) with `RollKind.Discovery`, and the sum of the margins (`SkillTestResult.Progress`, floored, failures 0) is added to the monster's entry in `GameApplication.Bestiary`, keyed by the monster template id. `Bestiary.IsRevealed(id, tier, config)` tells whether the progress reached the threshold of a `BestiaryTier` (`BestiaryConfig.Attributes/Skills/Weaknesses/Everything`, from `bestiary` in `game_config.json`; default 150/300/500/800). The listener is attached per party (`SetActiveCombat`, detached by `DetachCombat`) because the tests need the party's roll recorder.

- All monsters dead -> `HeroesVictory`. Clears the instance, no loot implemented yet.
- All heroes dead -> `MonstersVictory`. The Party dies and the death action starts.

### 8.1 Current persistence

- Active combat is saved per Party.
- Heroes are referenced by their member index in the Party.
- Monsters are saved in full, including life, stats, sprite and equipment.
- Current weapon cooldowns are saved so combat continues after loading, the extra weapons of a Superior or Elite included (`EquipmentSaveData.ExtraMainHands`, slots `ExtraMainHand0`, `ExtraMainHand1`...).
- The rank is not saved: `SaveRestorer.RefreshFromTemplate` reads it from the current template of the monster's kind (`CreatureSaveData.Rank` is filled only there), as it does for the race and the own traits. A party member's tamed animal goes through the same refresh.
- Events already published and subscribers are not part of the save; presenters resubscribe to events in the bootstrap.

---

## 9. Effects

Effects are defined in `assets/data/content/effects.json` (see `content.md`) and exist only during combat. They are cleared when the combat ends and saved with it.

### 9.1 Definition

An `EffectDefinition` has an id, a name, a minimum duration in seconds and a list of parts (no tiers):

| Part | Behavior |
|---|---|
| `PropertyModifier` | Adds a fixed value to a property while the effect lasts. Does not scale. |
| `AttributeModifier` | Adds a fixed number of points to one of the six attributes while the effect lasts. Does not scale. |
| `DamageOnAttack` | The bearer takes damage of its `DamageType` each time it makes a weapon attack. Powers do not trigger it. |
| `DamageOverTime` | The bearer takes damage of its `DamageType` every `IntervalSeconds`: `Amount` is a percent of its maximum life (`PercentOfMaxLife`, up to 100) or a fixed quantity (`Fixed`), per `Mode`. |
| `HealOverTime` | The bearer recovers life every `IntervalSeconds`, with the same `Mode` and `Amount` as `DamageOverTime`, never past its maximum life. |
| `Restriction` | Takes away what the bearer can do while the effect lasts, per its five flags (see below). Does not scale. |

A `RestrictionPart` has five flags, all false by default: `CannotAttack`, `CannotCastSpells`, `CannotUseTechniques`, `CannotHealOverTime` and `CannotBeDirectHealed`; a true flag takes that away from the bearer. Stun, Silence, Exhaust and Aggravated Wound are not types: they are catalog effects that unset the flags they need (`ActiveEffectSet` reads the flags of every active effect, one false is enough). `CannotHealOverTime` blocks every healing over time through one gate: `IEffectRestrictions.BlocksHealOverTime`, implemented by `ActiveEffectSet` (in combat, `Combatant.Restrictions`) and `LastingEffectSet` (outside combat). `Creature.HealOverTime(amount, restrictions)` is the one way life is recovered over time: heal over time ticks (`Combatant.HealOverTime`, `GameApplication.LastingEffects`), Rest (`Creature.HealOverTime(amount)`, outside combat) all go through it, and `Creature.AdvancePassiveRecovery` skips passive life recovery with the same restrictions (Spirit Points recovery goes on). `CannotBeDirectHealed` makes `Combatant.CannotBeDirectHealed` true: `CombatInstance.Heal` heals nothing and still publishes `Healed` with 0. `Combatant.CannotAttack` (`CannotAttack`): `TickSide` does not advance its weapon cooldowns, `ResolveActions` drops a weapon action that comes due after the restriction landed in the same turn, and `TryCounter` does not counterattack. `Combatant.CannotUse(PowerCategory)` is true for spells when `CannotCastSpells` is set and for techniques when `CannotUseTechniques` is set (`RestrictionPart.BlocksPowers`): `TickPowerStrategy` skips a rule whose power is blocked and tries the next one, and `ApplyEffects` calls `CancelBlockedCast` after a restriction lands, which clears `ActiveCast` and publishes `PowerCastCancelled`. A cast cancelled in the middle of a turn also drops the cast action already scheduled for it. Duration, the opposed test, resistance and replacement work as for any other effect.

`DamageOnAttack`, `DamageOverTime` and `HealOverTime` scale: `EffectPart.Scaled(multiplier)` multiplies their damage or amount (both modes). Effect damage ignores Protection and Fortitude and can kill, but goes through the damage reactions below. Life, SpiritPoints, ValiantPoints and Reaction cannot be modified because they have no function yet.

### 9.1.1 Damage types and reactions

`DamageType` (`DamageType.cs`): Smashing, Piercing, Cutting, Fire, Cold, Electricity, Holy, Unholy, Acid, Poison. Everything that deals damage carries one: a damage power (`PowerDefinition.DamageType`, required when the behavior deals damage), an effect damage part (required in the JSON) and a weapon (`WeaponTemplate.DamageType` = its optional `Element`, else the physical type of its category; Catalyst and None have none). A strike takes its type from the weapon, a power from its definition.

A creature carries `CreatureTraits` (`Creature.Traits`): `InnateEffects` and `DamageReactions`. The reactions are `DamageTakenReaction(type, percent)` (signed: weakness positive, resistance negative) and `ApplyEffectReaction(type, effect)`. `CombatInstance.FinalDamage` multiplies the damage by `max(0, 1 + sum% / 100)` as the very last step, after Fortitude, Protection and the critical, also for effect damage, and never returns less than `MinimumDamage` (1): there is no zero damage. `ApplyDamageReactionEffects` applies the effects of the reactions that match the type, with no test, scaling 1 and the effect's minimum duration, on every landed damage of that type while the target is alive. Race and monster traits are combined (`CreatureTraits.Combine`); a hero takes the traits of its race.

Innate effects are put in the `ActiveEffectSet` by the `Combatant` constructors with infinite remaining time (`ActiveEffect.IsInnate`). `ActiveEffectSet.Apply` never replaces an innate effect and does not block the same effect from a power: both stay as separate `ActiveEffect`s; `Restore` and `Clear` keep them, and they are not saved as active effects. An inline effect gets the id `inline:{ownerId}:innate:{i}` (reaction effects: `:reaction:{i}`), so no power can apply it.

### 9.1.2 Passive powers

A power with behavior `CombatPower.Passive` (`PowerDefinition.IsPassive`, `PassiveCategory`) is never cast: `AllowedTargets` is empty, so no strategy rule can use it, and `NeedsTest` is false. Its single effect is put on the bearer like an innate effect (`ActiveEffect.Innate`) when the `Combatant` is created, by `PassivePowers.EffectsOf(creature, powers, effects)`, which reads the catalogs every time. Every creature's effects come from `CombatKnowledge.ActivePassiveIds`: `CombatKnowledge.LearnPower(powerId, powers)` (birth in `MonsterFactory`, master training `TechniqueDefinition.TeachTo`, anima stones) turns a learned passive power on unless its category already has an active one; the one-argument `LearnPower` only adds it (saves). `CombatInstance` and `SaveRestorer` both pass the effects to the `Combatant` constructor (and to `Combatant.Restore`), so a restored combat gets the same attack speed as before.

`Creature.ActivatePassive(powerId, powers)` needs a known passive power and turns off the active one of the same `PassiveCategory`; `DeactivatePassive` leaves the category empty. `GameApplication.ActivatePassivePower` and `DeactivatePassivePower` do the same for any fighter of a party (hero or animal) only outside combat. `CombatKnowledge.UnlearnPower` also turns the power off. The active ids are saved in `CombatKnowledgeData.ActivePassiveIds`; a save that lost the power from the catalog drops the id (`SaveRemovedPowers`). The Powers tab of the hero sheet lists passive powers by category with Activate/Deactivate (`HeroStatusPresenter`), then the passive powers of the hero's animal under its name, with Activate/Deactivate and no Unlearn. `SaveRestorer.RestoreKnowledge` puts back the active ids of heroes, animals and monsters alike.

### 9.2 Active effects

`ActiveEffectSet` (one per `Combatant`) holds the `ActiveEffect` instances (definition, scaling, remaining seconds). Applying an effect the bearer already has from a source of the same bonus type (`ActiveEffectSet.Apply`, null counts as a type) replaces it, even with a weaker one; the same effect from another bonus type stays as a second `ActiveEffect` and both count. An innate effect is never replaced and does not block it either.

An `ActiveEffect` scales its parts once, in its constructor, with the scaling it receives (`1 + P / K`); `Parts<T>()` returns the scaled parts. `CombatInstance.ApplyEffects` computes P from the caster's points in the power's test skill and attribute and K from `powerTests.effectScalingPoints` (100), through `PowerTestConfig.GetEffectScaling`. Later gains of the caster do not change an effect already applied.

All combat properties are read through `Combatant.GetProperty`, which adds the effect modifiers to the equipment and attribute value. The modifiers of the effects add up by bonus type (`ActiveEffectSet.Modifier`): `ActiveEffect.BonusType` (Innate, Magic, Equipment, Food, Furniture, or null) groups them. The type comes from the source that applied the effect, not from the effect: `PutEffect` passes `PowerDefinition.BonusType` to the `ActiveEffect` (null for a damage reaction or a power with none chosen), and it is saved in `ActiveEffectSaveData.BonusType`. An `ActiveEffect` that `IsInnate` (race, monster, passive power) is always Innate. Innate modifiers all add up; within any other group (null included) only the highest bonus and the worst penalty count; the groups add up.

Attributes work the same way through `Combatant.GetAttributePoints` (the tests) and `Combatant.GetAttribute` (points divided by the attribute's divisor, as damage reads it), both from `StatInstance.PointsWith`, which keeps the 1-point minimum with the effects counted, in and out of combat; each attribute follows the same bonus type rule. Every combat test reads them: weapon hit and evasion, the power test and its resistance, the difficulty test, the effect scaling (P) and the attribute terms of power amounts. Training still improves the creature's own points, never the effect's. A Vitality bonus or penalty also moves the maximum life by the same amount the points would (`VitalityLifeMultiplier / divisor` per point) through `Creature.FollowEffects`, without changing the current life. An Intuition bonus or penalty moves the maximum Spirit Points the same way. `Creature.MaxLife` includes the bonus and is a formula worked out at every query (`BaseMaxLife` + `MaxLifeBonus`); nothing of it is saved, and the bonus is recomputed from the restored effects. A life above the maximum reads as the maximum (`Creature.Life`), and a penalty never takes the maximum below 1 (`Creature.MaxLife`). A Strength bonus or penalty changes the capacity the weight slowdown uses: every combatant's `ActionSpeed` (heroes, animals and monsters alike, `CombatInstance` calls `Combatant.UseCarrying` for all of them) is worked out at every read (`CarryingConfig.GetSpeedMultiplierAt`), so it follows the effects and what the creature uses up. A change to AttackSpeed or Agility rescales every weapon cooldown whose bonus changed and keeps its progress (`Combatant.FollowAttackSpeed`, `WeaponCooldown.ChangeAttackSpeed`).

Durations count down inside `RunTurn`. Expiry and the ticks of damage and heal over time are `TimedAction`s ordered with the other actions of the turn; a large delta applies every tick that fell inside it.

### 9.3 Power test

A power that deals damage or applies effects makes a test (`CombatInstance.Powers.cs`). A plain heal makes none.

- A power makes one test, whoever its target is, chosen by its `Resistance` (`RollOpposedTest` or `RollDifficultyTest`). Damage and every effect of the power land together when it passes.
- With a resistance: an opposed test, `d100 + test skill + test attribute + SpecialHit` against `combat.defenseBase + resistance skill + resistance attribute + PowerDefense` (the target does not roll). The caster wins on a tie. The target may be the caster itself, which then resists its own power.
- Without a resistance: `d100 + test skill + test attribute` against `baseDifficulty + difficultyPerLevel x (average enemy level - 1)`. A power that deals damage always has a resistance.
- The resistance is chosen per power: ResistSpells, Reflex, Military, Vigor or Awareness. The attribute of each resistance skill is set in `powerTests.resistanceAttributes` of `game_config.json`.
- A power with `Target` `Caster` can only be aimed at the caster: `PowerDefinition.AllowedTargets` narrows what its behavior allows, and `CombatKnowledge.Allows` and the content loader reject a rule that aims it elsewhere.
- Initiative and power delay: `CombatInstance.RollInitiative` is the one test of the start of the combat (after `ApplyLastingEffects`). For each living combatant it rolls a die from `initiativeRandomSource` (1 to 100) and adds Tactics points and `GetAttributePoints(Agility)`; the totals rank the combatants (tie: more Agility points) and `StartWithProgress` gives every weapon bar 0 to 0.5, and `PowerDelayConfig.SecondsOf(total)` (`CombatConfig.PowerDelay`, `powerDelay` in `game_config.json`, read by `JsonGameContentLoader`) sets `Combatant.PowerDelayRemaining`. `RunTurn` lowers it by `deltaTime` next to the power cooldowns, and `TickPowerStrategy` does not look at the strategy rules of a combatant with `IsPowerDelayed` (weapon attacks go on). It is saved in `HeroCombatantSaveData.PowerDelayRemaining` and `MonsterCombatantSaveData.PowerDelayRemaining`, and a restored combat does not roll again. The rolls are `CombatInstance.InitiativeRolls` (`RollKind.Initiative`, subject = the delay in seconds), recorded by `GameApplication`. The test config of `TestObjectMother` has no delay (`NoPowerDelay`); `PowerDelayTests` use `PowerDelayConfig.Default`. `HeroCombatPresenter` shows "Powers ready in N s" under a delayed fighter.
- Instant powers and cooldowns: `PowerDefinition.CastingTime` may be 0 (`IsInstant`): the cast is due at once in the same turn, publishes no `PowerCastStarted` and `CombatPowerCast.Progress` reads 1. `PowerDefinition.Cooldown` (seconds, `cooldown` in powers.json) is kept per creature in `Creature.PowerCooldowns` (`PowerCooldowns`: `Start` when the cast begins, after the cost is paid; `IsReady`; `Advance`). `CombatInstance.RunTurn` advances the cooldowns of every combatant; `GameApplication.AdvancePowerCooldowns` advances those of the fighters of parties outside combat. They are saved in `CreatureSaveData.PowerCooldowns`. `PowerDefinition.Repeatable` frees a power from the one-hero rule: `PowerCatalog.IsKnownByOneHero` is read by `GameApplication.FindPowerHolder` (masters, Anima Stones) and `SaveRestorer.KeepEachPowerWithItsFirstHero`.
- Use item (`CombatPower.UseItem`, the default power of that behavior in powers.json): a rule names `CombatStrategyRule.ItemId` (required for Use item, refused otherwise). `TryPayPowerCost` takes one unit of the lowest level the creature carries of a usable item (`ItemTemplate.IsUsableWith`) and the cast carries `CombatPowerCast.ItemId` (saved in `CombatPowerCastSaveData.ItemId`). `CombatInstance.Items.cs` resolves it: `Creature.CarryItemEffect` puts the effect into `LastingEffects` (returning what it replaced, which leaves the combatant too) and the combatant gets it as an `ActiveEffect`; then `Creature.TakeRestoration` heals directly through the combat restrictions and recovers Spirit Points; `CombatEventType.ItemUsed` carries `ItemName`, `HealedAmount` and `RecoveredSpiritPoints`. `CombatInstance` takes the `ItemCatalog` (`items`). Outside combat `GameApplication.UseItem` goes through the same power, which the hero must know (`GetItemUsePower`; without it nothing is used and the backpack's Use button explains it in its tooltip): `GetItemUseCooldown`, `Start` on use, `CarryItemEffect`/`TakeRestoration`. The hero strategy editor shows an Item field (`%StrategyItem`) for Use item rules, from `GameApplication.UsableItems`; the creature editor never offers Use item to monsters or races (only heroes carry items).
- Casting speed: `CombatInstance` turns the caster's CastingSpeed points into a bonus with `CastingSpeedConfig.BonusOf` (`castingSpeed.percentPerPoint`, 2% per point) and the cast advances at `max(0.01, 1 + bonus) x ActionSpeed`; Meditate ignores both.
- Duration = effect minimum duration + margin x `powerTests.secondsPerMarginPoint` (0.2), with no maximum. A landed effect always lasts at least its minimum, including a tied test the caster wins (margin 0).
- Only the winner rolls progression.
- SpecialPower (from rings, see `hero.md` 5.2.1) never enters the test. After the power lands it is added to the rolled amount (`RollPowerAmount`: damage, heal, Spirit Point recovery, fixed amounts included), to the points that scale the effects and to the margin that sets the duration.

### 9.4 Events and strategy

`CombatEvent` carries `EffectApplied`, `EffectResisted`, `EffectFailed`, `EffectExpired`, `EffectDamage` and `EffectHealed` (`HealedAmount`), with `EffectName`. The log writes them in English ("Goblin applied Slow to Aria").

The strategy conditions "Has effect" and "Lacks effect" use an effect id from the catalog and match that effect. The old `StatusEffect` enum was removed: when an old save is loaded, values that no longer exist are dropped together with the rules that used them.

### 9.5 Persistence

Each combatant saves its active effects (`ActiveEffectSaveData`: effect id, scaling, remaining and elapsed seconds, source). Saves without the field load with no effects. Effects whose id no longer exists in the catalog are dropped on restore, except the inline reaction effects, which come from the creature's saved traits. Innate effects are not saved: they are recreated from the traits.

### 9.6 Presentation

The combat screen shows the active effects under each combatant with the remaining seconds ("Slow II 12s"), in green when all its parts help the bearer, red when all harm it and yellow when they differ (`EffectDefinition.Tone`, from the parts: a positive modifier, a heal over time help; a negative modifier, damage and restrictions harm).
