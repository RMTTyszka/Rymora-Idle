using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Combat;

public sealed class Combatant
{
	/// <summary>Like the casting speed, the attack speed can slow a combatant down to a hundredth of its pace and no further.</summary>
	private const float MinimumAttackSpeedBonus = -0.99f;

	private readonly ActiveEffectSet _effects = new();
	private CarryingConfig? _carrying;

	/// <param name="creature">Who fights.</param>
	/// <param name="passiveEffects">The effects of its active passive powers (see <see cref="PassivePowers"/>): like innate ones, they last the whole combat.</param>
	public Combatant(Creature creature, IEnumerable<EffectDefinition>? passiveEffects = null)
	{
		Creature = creature;
		AddInnateEffects(passiveEffects);
		BringLastingEffects();
		FollowMaximums();
		MainHandCooldown = CreateCooldown(creature.Equipment.MainHand, nameof(creature.Equipment.MainHand));
		OffhandCooldown = creature.Equipment.Offhand is null
			? null
			: new WeaponCooldown(creature.Equipment.Offhand, AttackSpeedBonusOf(creature.Equipment.Offhand));
		ExtraCooldowns = creature.Equipment.ExtraMainHands.Select(weapon => new WeaponCooldown(weapon, AttackSpeedBonusOf(weapon))).ToArray();
	}

	private Combatant(Creature creature, WeaponCooldown mainHandCooldown, WeaponCooldown? offhandCooldown, IReadOnlyList<WeaponCooldown> extraCooldowns,
		IEnumerable<EffectDefinition>? passiveEffects)
	{
		Creature = creature;
		AddInnateEffects(passiveEffects);
		MainHandCooldown = mainHandCooldown;
		OffhandCooldown = offhandCooldown;
		ExtraCooldowns = extraCooldowns;
		FollowRestoredAttackSpeed();
	}

	public Creature Creature { get; }

	/// <summary>Whether this is a hero's tamed animal: it fights beside the heroes but is not one of them.</summary>
	public bool IsCompanion { get; init; }

	/// <summary>The effects acting on this combatant. They end with the combat.</summary>
	public IReadOnlyList<ActiveEffect> ActiveEffects => _effects.All;
	public string? MonsterTemplateName { get; internal set; }
	public string? MonsterTemplateId { get; internal set; }
	public CombatPowerCast? ActiveCast { get; internal set; }

	/// <summary>Seconds of combat this combatant must still wait before it can use any power; set by the test at the start of the combat.</summary>
	public float PowerDelayRemaining { get; internal set; }

	/// <summary>Whether the start of the combat still keeps this combatant from using powers.</summary>
	public bool IsPowerDelayed => PowerDelayRemaining > 0;

	internal void AdvancePowerDelay(float deltaTime) => PowerDelayRemaining = Math.Max(0, PowerDelayRemaining - deltaTime);

	/// <summary>How fast this combatant's weapons and powers recover; a creature weighed down by what it carries is slower.</summary>
	public float ActionSpeed => _carrying?.GetSpeedMultiplierAt(Creature, GetAttribute(AttributeType.Strength)) ?? 1;
	public WeaponCooldown MainHandCooldown { get; }
	public WeaponCooldown? OffhandCooldown { get; }

	/// <summary>The cooldowns of the extra main-hand weapons of a Superior or Elite monster, in the order of its equipment.</summary>
	public IReadOnlyList<WeaponCooldown> ExtraCooldowns { get; }

	public IEnumerable<WeaponCooldown> Cooldowns
	{
		get
		{
			yield return MainHandCooldown;
			if (OffhandCooldown is not null)
			{
				yield return OffhandCooldown;
			}

			foreach (var extra in ExtraCooldowns)
			{
				yield return extra;
			}
		}
	}

	/// <summary>
	/// The one place combat reads a property from: the creature's own value plus what its race and kind, its equipment and its active effects add. Reading
	/// <see cref="Creature.Properties"/> directly would ignore the effects.
	/// </summary>
	public float GetProperty(PropertyType property) => Creature.PropertyWithoutEffects(property) + _effects.Modifier(property);

	/// <summary>The points of an attribute that combat reads: the creature's own plus what its active effects add.</summary>
	public float GetAttributePoints(AttributeType attribute) => Creature.Attributes[attribute].PointsWith(_effects.Modifier(attribute));

	/// <summary>The value of an attribute that combat reads, from <see cref="GetAttributePoints"/>.</summary>
	public float GetAttribute(AttributeType attribute) => Creature.Attributes[attribute].ValueWith(_effects.Modifier(attribute));

	public bool HasEffect(string effectId) => _effects.Has(effectId);

	/// <summary>Whether the active effects stop this combatant from attacking. Its attack timers stand still meanwhile.</summary>
	public bool CannotAttack => _effects.BlocksAttacks;

	/// <summary>Whether the active effects stop this combatant from using powers of this category.</summary>
	public bool CannotUse(PowerCategory category) => _effects.BlocksPowers(category);

	/// <summary>
	/// The attack speed bonus, as a fraction, of the attacks made with <paramref name="weapon"/>. Attack speed counts in points: the
	/// character's AttackSpeed, plus what each level of Agility gives to every weapon, plus what the level of the weapon gives to its
	/// own attacks; each point is worth <see cref="AttackSpeedConfig.PercentPerPoint"/> percent. A Fast monster then multiplies the
	/// resulting speed by the multiplier of its rank, so its attack time is divided by them.
	/// </summary>
	public float AttackSpeedBonusOf(WeaponInstance weapon)
	{
		var points = GetProperty(PropertyType.AttackSpeed)
			+ GetAttribute(AttributeType.Agility) * Creature.AttackSpeed.PointsPerAgilityLevel
			+ Creature.WeaponBonus(weapon, PropertyType.AttackSpeed);
		var bonus = Math.Max(MinimumAttackSpeedBonus, Creature.AttackSpeed.BonusOf(points));
		return (1 + bonus) * Creature.Rank.AttackSpeedMultiplier - 1;
	}

	private void FollowRestoredAttackSpeed()
	{
		foreach (var cooldown in Cooldowns)
		{
			cooldown.FollowsAttackSpeed(AttackSpeedBonusOf(cooldown.Weapon));
		}
	}

	/// <summary>What the active effects take away from this combatant.</summary>
	public IEffectRestrictions Restrictions => _effects;

	/// <summary>Passive recovery during combat, with the regen properties and the restrictions of the active effects.</summary>
	public void AdvancePassiveRecovery(float deltaTime, RecoveryConfig recovery) =>
		Creature.AdvancePassiveRecovery(deltaTime, recovery, GetProperty, _effects);

	/// <summary>Healing over time during combat, stopped while an active effect takes it away. Returns the life recovered.</summary>
	public float HealOverTime(float amount) => Creature.HealOverTime(amount, _effects);

	/// <summary>A direct heal during combat, stopped while an active effect stops direct heals. Returns the life recovered.</summary>
	public float HealDirectly(float amount) => Creature.HealDirectly(amount, _effects);

	/// <summary>Puts the effect on the combatant, replacing the one it already has from a source of the same bonus type.</summary>
	public void ApplyEffect(ActiveEffect effect)
	{
		_effects.Apply(effect);
		FollowEffects();
	}

	/// <summary>How this combatant's damage taken changes by type, and what damage of each type applies to it.</summary>
	public IReadOnlyList<DamageReaction> DamageReactions => Creature.Traits.DamageReactions;

	private void AddInnateEffects(IEnumerable<EffectDefinition>? passiveEffects)
	{
		foreach (var definition in Creature.Traits.InnateEffects.Concat(passiveEffects ?? []))
		{
			_effects.AddInnate(ActiveEffect.Innate(definition, this));
		}
	}

	/// <summary>
	/// The effects the creature carries beyond combat, such as an elixir's, act in the combat for the play time they have left.
	/// Their strength is fixed.
	/// </summary>
	private void BringLastingEffects()
	{
		foreach (var lasting in Creature.LastingEffects.All)
		{
			_effects.Apply(new ActiveEffect(lasting.Definition, scaling: 1, lasting.RemainingSeconds, source: this, lasting.ElapsedSeconds, lasting.Bonus));
		}
	}

	internal bool IsAffectedBy(ActiveEffect effect) => _effects.Contains(effect);

	public void RemoveEffect(ActiveEffect effect)
	{
		_effects.Remove(effect);
		FollowEffects();
	}

	public void ClearEffects()
	{
		_effects.Clear();
		FollowEffects();
	}

	/// <summary>Puts back the effects of a saved combat. The saved cooldowns already follow them.</summary>
	internal void RestoreEffects(IEnumerable<ActiveEffect> effects)
	{
		_effects.Restore(effects);
		FollowRestoredAttackSpeed();
		FollowMaximums();
	}

	/// <summary>Makes the weight this combatant carries slow it down, by a capacity that follows the Strength of its effects.</summary>
	internal void UseCarrying(CarryingConfig carrying) => _carrying = carrying;

	private void FollowEffects()
	{
		FollowAttackSpeed();
		FollowMaximums();
	}

	/// <summary>The maximum life and Spirit Points follow the Vitality and Intuition the effects add or take away.</summary>
	private void FollowMaximums() => Creature.FollowEffects(_effects.Modifier);

	/// <summary>Keeps the progress of the weapon cooldowns while effects speed them up or slow them down.</summary>
	private void FollowAttackSpeed()
	{
		foreach (var cooldown in Cooldowns)
		{
			var attackSpeed = AttackSpeedBonusOf(cooldown.Weapon);
			if (attackSpeed != cooldown.AttackSpeedBonus)
			{
				cooldown.ChangeAttackSpeed(attackSpeed);
			}
		}
	}

	public static Combatant Restore(Creature creature, WeaponCooldown mainHandCooldown, WeaponCooldown? offhandCooldown,
		IReadOnlyList<WeaponCooldown>? extraCooldowns = null, IEnumerable<EffectDefinition>? passiveEffects = null, bool isCompanion = false,
		float powerDelayRemaining = 0)
	{
		return new Combatant(creature, mainHandCooldown, offhandCooldown, extraCooldowns ?? [], passiveEffects)
		{
			IsCompanion = isCompanion,
			PowerDelayRemaining = powerDelayRemaining
		};
	}

	private WeaponCooldown CreateCooldown(WeaponInstance? weapon, string slotName)
	{
		if (weapon is null)
		{
			throw new InvalidOperationException($"Combatant requires weapon in {slotName}.");
		}

		return new WeaponCooldown(weapon, AttackSpeedBonusOf(weapon));
	}
}

/// <param name="itemId">The catalog item a Use item cast uses; its unit was taken when the cast began.</param>
public sealed class CombatPowerCast(CombatPower power, Combatant target, float totalSeconds, float remainingSeconds,
    string? powerId = null, string? itemId = null)
{
	public CombatPower Power { get; } = power;
	public Combatant Target { get; } = target;

	/// <summary>The casting time of the power when the cast began, before the caster's casting speed.</summary>
	public float TotalSeconds { get; } = totalSeconds;
	public float RemainingSeconds { get; internal set; } = remainingSeconds;
	public string? PowerId { get; } = powerId;
	public string? ItemId { get; } = itemId;

	/// <summary>How much of the cast is done, from 0 when it begins to 1 when the power is about to land.</summary>
	public float Progress => TotalSeconds <= 0 ? 1 : Math.Clamp(1 - RemainingSeconds / TotalSeconds, 0, 1);
}
