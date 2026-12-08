using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Combat;

public sealed class Combatant
{
	/// <summary>Like the casting speed, the attack speed can slow a combatant down to a hundredth of its pace and no further.</summary>
	private const float MinimumAttackSpeedBonus = -0.99f;

	private readonly ActiveEffectSet _effects = new();
	private float _appliedAttackSpeed;

	public Combatant(Creature creature)
	{
		Creature = creature;
		_appliedAttackSpeed = AttackSpeedBonus;
		MainHandCooldown = CreateCooldown(creature.Equipment.MainHand, _appliedAttackSpeed, nameof(creature.Equipment.MainHand));
		OffhandCooldown = creature.Equipment.Offhand is null
			? null
			: new WeaponCooldown(creature.Equipment.Offhand, _appliedAttackSpeed);
	}

	private Combatant(Creature creature, WeaponCooldown mainHandCooldown, WeaponCooldown? offhandCooldown)
	{
		Creature = creature;
		MainHandCooldown = mainHandCooldown;
		OffhandCooldown = offhandCooldown;
		_appliedAttackSpeed = AttackSpeedBonus;
	}

	public Creature Creature { get; }

	/// <summary>The effects acting on this combatant. They end with the combat.</summary>
	public IReadOnlyList<ActiveEffect> ActiveEffects => _effects.All;
	public string? MonsterTemplateName { get; internal set; }
	public string? MonsterTemplateId { get; internal set; }
	public CombatPowerCast? ActiveCast { get; internal set; }

	/// <summary>How fast this combatant's weapons and powers recover; a hero weighed down by what they carry is slower.</summary>
	public float ActionSpeed { get; internal set; } = 1;
	public WeaponCooldown MainHandCooldown { get; }
	public WeaponCooldown? OffhandCooldown { get; }

	public IEnumerable<WeaponCooldown> Cooldowns
	{
		get
		{
			yield return MainHandCooldown;
			if (OffhandCooldown is not null)
			{
				yield return OffhandCooldown;
			}
		}
	}

	/// <summary>
	/// The one place combat reads a property from: the creature's own value plus what its active effects add. Reading
	/// <see cref="Creature.Properties"/> directly would ignore the effects.
	/// </summary>
	public float GetProperty(PropertyType property) => Creature.Properties[property].GetValue() + _effects.Modifier(property);

	public bool HasEffect(string effectId) => _effects.Has(effectId);

	private float AttackSpeedBonus => Math.Max(MinimumAttackSpeedBonus, GetProperty(PropertyType.AttackSpeed));

	public bool TryApplyEffect(ActiveEffect effect)
	{
		var applied = _effects.TryApply(effect);
		FollowAttackSpeed();
		return applied;
	}

	internal bool IsAffectedBy(ActiveEffect effect) => _effects.Contains(effect);

	public void RemoveEffect(ActiveEffect effect)
	{
		_effects.Remove(effect);
		FollowAttackSpeed();
	}

	public void ClearEffects()
	{
		_effects.Clear();
		FollowAttackSpeed();
	}

	/// <summary>Puts back the effects of a saved combat. The saved cooldowns already follow them.</summary>
	internal void RestoreEffects(IEnumerable<ActiveEffect> effects)
	{
		_effects.Restore(effects);
		_appliedAttackSpeed = AttackSpeedBonus;
	}

	/// <summary>Keeps the progress of the weapon cooldowns while effects speed them up or slow them down.</summary>
	private void FollowAttackSpeed()
	{
		var attackSpeed = AttackSpeedBonus;
		if (attackSpeed == _appliedAttackSpeed)
		{
			return;
		}

		foreach (var cooldown in Cooldowns)
		{
			cooldown.ChangeAttackSpeed(_appliedAttackSpeed, attackSpeed);
		}

		_appliedAttackSpeed = attackSpeed;
	}

	public static Combatant Restore(Creature creature, WeaponCooldown mainHandCooldown, WeaponCooldown? offhandCooldown)
	{
		return new Combatant(creature, mainHandCooldown, offhandCooldown);
	}

	private static WeaponCooldown CreateCooldown(WeaponInstance? weapon, float attackSpeed, string slotName)
	{
		if (weapon is null)
		{
			throw new InvalidOperationException($"Combatant requires weapon in {slotName}.");
		}

		return new WeaponCooldown(weapon, attackSpeed);
	}
}

public sealed class CombatPowerCast(CombatPower power, Combatant target, float remainingSeconds,
    string? powerId = null, PowerDefinition? definition = null)
{
	public CombatPower Power { get; } = power;
	public Combatant Target { get; } = target;
	public float RemainingSeconds { get; internal set; } = remainingSeconds;
	public string? PowerId { get; } = powerId;
	public PowerDefinition? Definition { get; } = definition;
}
