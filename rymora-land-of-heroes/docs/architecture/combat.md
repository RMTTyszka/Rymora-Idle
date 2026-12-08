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

`TotalCooldown = weapon.AttackSpeed / (1 + combatant.Properties.AttackSpeed)`

The cooldown is reduced every tick by `deltaTime`. `AttackSpeed` speeds up attacks by lowering `TotalCooldown`, not by doubling the cooldown's progress.

---

## 5. Target selection

Target = the enemy with the highest aggro.

```
aggro = targetingConfig.LowLifeWeight * (1 - currentLife / maxLife)
      + targetingConfig.ThreatWeight * combatant.Properties.Threat
```

The less life, the higher the aggro if `LowLifeWeight` is positive. The final weight stays in configuration until the targeting rule is validated.

---

## 6. Attack resolution

### 6.1 Hit

```
hitRoll = combatRandom.Roll(combatConfig.HitRollRange) + weaponSkill + weaponAttribute + Hit + weaponSizeHitMod
evadeRoll = combatRandom.Roll(combatConfig.EvadeRollRange) + Agility + Tactics + Evasion + armorEvasion

hit = hitRoll >= evadeRoll
```

### 6.2 Damage

```
baseDamage = weaponDamage * weaponSizeMultiplier
skillDamage = weaponSkillValue + Armslore
attributeDamage = damageAttributeValue
bonusDamage = AttackDamage

rawDamage = baseDamage + skillDamage + attributeDamage + bonusDamage

fortitude = Parry + Vitality + Fortitude
protection = Protection + armorProtection
penetration = weaponPenetration + ArmorPenetration
effectiveProtection = max(0, protection - penetration)

finalDamage = max(0, rawDamage - fortitude - effectiveProtection)
```

### 6.3 Critical hit

```
criticalChance = Critical - target.Resiliense + weaponVsArmorModifier
if critical: finalDamage *= (combatConfig.BaseCriticalMultiplier + CriticalDamage)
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

- All monsters dead -> `HeroesVictory`. Clears the instance, no loot implemented yet.
- All heroes dead -> `MonstersVictory`. The Party dies and the death action starts.

### 8.1 Current persistence

- Active combat is saved per Party.
- Heroes are referenced by their member index in the Party.
- Monsters are saved in full, including life, stats, sprite and equipment.
- Current weapon cooldowns are saved so combat continues after loading.
- Events already published and subscribers are not part of the save; presenters resubscribe to events in the bootstrap.

---

## 9. Effects and conditions

Placeholder in v1. Planned structure:

```csharp
public enum Condition { Dead, Stunned, Poisoned, Frozen, Scared }
```

Effects: beneficial or harmful, stackable, with a maximum duration and a countdown.

Until effects exist, the strategy conditions "Has effect" and "Lacks effect" read `Creature.ActiveEffects`, which is always empty. The `StatusEffect` enum (Stunned, Poisoned, Frozen, Scared) lists the effects a strategy can refer to.
