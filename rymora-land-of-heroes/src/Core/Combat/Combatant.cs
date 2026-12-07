using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Combat;

public sealed class Combatant
{
	public Combatant(Creature creature)
	{
		Creature = creature;

		var attackSpeed = creature.Properties[PropertyType.AttackSpeed].GetValue();
		MainHandCooldown = CreateCooldown(creature.Equipment.MainHand, attackSpeed, nameof(creature.Equipment.MainHand));
		OffhandCooldown = creature.Equipment.Offhand is null
			? null
			: new WeaponCooldown(creature.Equipment.Offhand, attackSpeed);
	}

	private Combatant(Creature creature, WeaponCooldown mainHandCooldown, WeaponCooldown? offhandCooldown)
	{
		Creature = creature;
		MainHandCooldown = mainHandCooldown;
		OffhandCooldown = offhandCooldown;
	}

	public Creature Creature { get; }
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
