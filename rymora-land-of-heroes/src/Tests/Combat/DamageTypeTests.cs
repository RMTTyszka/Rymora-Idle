using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

/// <summary>Damage types: what a weapon, a power and an effect deal, and how weaknesses and resistances change it.</summary>
public sealed class DamageTypeTests
{
    private static readonly CombatConfig PowerRules = TestObjectMother.CreateGameConfig().Combat with { DefenseBase = 50 };

    private static Combatant Fighter(string name, params DamageReaction[] reactions) => FighterWith(name, new CreatureTraits { DamageReactions = reactions });

    private static Combatant FighterWith(string name, CreatureTraits traits, WeaponInstance? weapon = null)
    {
        var creature = TestObjectMother.CreateCreature(name, new LifeConfig(1000, 0), traits: traits, agilitySpeedsWeapons: false).WithoutAgility();
        creature.Equipment.MainHand = weapon ?? TestObjectMother.CreateWeapon("Slow weapon", 100);
        return new Combatant(creature);
    }

    private static IEnumerable<CombatEvent> Of(CombatInstance combat, CombatEventType type) =>
        combat.RecentEvents.Where(entry => entry.Type == type);

    private static PowerDefinition Spell(DamageType type, int damage = 100) =>
        new PowerDefinition("spell", "Spell", CombatPower.GoblinPunch, 2, damage, damage, []).WithTest() with { DamageType = type };

    /// <summary>A hero that casts the power on its first turn against the monster, with a die that always lets it land.</summary>
    private static (CombatInstance Combat, Combatant Hero, Combatant Monster) Cast(PowerDefinition power, Combatant monster)
    {
        var hero = Fighter("Hero");
        hero.Creature.SetCombatStrategy([new(power.Behavior, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: power.Id)]);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(100), powers: new PowerCatalog([power]), combat: PowerRules);
        combat.RunTurn(power.CastingTime);
        return (combat, hero, monster);
    }

    private static float PowerDamage(CombatInstance combat) => Of(combat, CombatEventType.PowerHit).Single().Damage;

    [Theory]
    [InlineData(50, 150)]
    [InlineData(-25, 75)]
    [InlineData(-100, 1)]
    [InlineData(-250, 1)]
    public void A_weakness_or_resistance_changes_the_damage_of_its_type(float percent, float expected)
    {
        var (combat, _, _) = Cast(Spell(DamageType.Fire), Fighter("Monster", new DamageTakenReaction(DamageType.Fire, percent)));

        Assert.Equal(expected, PowerDamage(combat));
    }

    [Fact]
    public void The_percents_of_one_type_are_summed_and_other_types_are_not_touched()
    {
        var monster = Fighter("Monster", new DamageTakenReaction(DamageType.Fire, 50), new DamageTakenReaction(DamageType.Fire, -20),
            new DamageTakenReaction(DamageType.Cold, 100));

        var (combat, _, _) = Cast(Spell(DamageType.Fire), monster);

        Assert.Equal(130, PowerDamage(combat));
        Assert.Equal(870, monster.Creature.Life);
    }

    [Fact]
    public void A_creature_without_reactions_takes_the_damage_as_it_is()
    {
        var (combat, _, monster) = Cast(Spell(DamageType.Acid), Fighter("Monster"));

        Assert.Equal(100, PowerDamage(combat));
        Assert.Equal(900, monster.Creature.Life);
    }

    [Fact]
    public void The_element_of_a_weapon_replaces_its_physical_type()
    {
        var plain = TestObjectMother.CreateWeapon("Sword", 1);
        var burning = plain with { Element = DamageType.Fire };

        Assert.Equal(DamageType.Cutting, plain.DamageType);
        Assert.Equal(DamageType.Fire, burning.DamageType);
    }

    [Theory]
    [InlineData(WeaponDamageCategory.Smashing, DamageType.Smashing)]
    [InlineData(WeaponDamageCategory.Piercing, DamageType.Piercing)]
    [InlineData(WeaponDamageCategory.Cutting, DamageType.Cutting)]
    [InlineData(WeaponDamageCategory.None, DamageType.Smashing)]
    public void A_weapon_has_the_physical_type_of_its_category(WeaponDamageCategory category, DamageType expected)
    {
        var weapon = new WeaponTemplate("Weapon", WeaponSize.Light, category);

        Assert.Equal(expected, weapon.DamageType);
    }

    [Fact]
    public void A_catalyst_has_no_physical_type_but_can_carry_an_element()
    {
        var weapon = new WeaponTemplate("Weapon", WeaponSize.Light, WeaponDamageCategory.Catalyst);

        Assert.Null(weapon.DamageType);
        Assert.Equal(DamageType.Holy, (weapon with { Element = DamageType.Holy }).DamageType);
    }

    [Fact]
    public void Damage_that_lands_is_never_below_one_even_against_a_full_resistance()
    {
        var hero = FighterWith("Hero", CreatureTraits.None, TestObjectMother.CreateWeapon("Torch", 1, baseDamage: 20) with { Element = DamageType.Fire });
        var monster = Fighter("Monster", new DamageTakenReaction(DamageType.Fire, -100), new DamageTakenReaction(DamageType.Fire, -50));
        var combat = CombatBetween(hero, monster, new FixedRandomSource(100));

        combat.RunTurn(1);

        Assert.All(Of(combat, CombatEventType.Hit), hit => Assert.Equal(DamageReactionRules.MinimumDamage, hit.Damage));
    }

    [Fact]
    public void A_weapon_hit_follows_the_reactions_to_the_type_of_the_weapon()
    {
        float HitDamage(params DamageReaction[] reactions)
        {
            var hero = FighterWith("Hero", CreatureTraits.None, TestObjectMother.CreateWeapon("Torch", 1, baseDamage: 20) with { Element = DamageType.Fire });
            var monster = Fighter("Monster", reactions);
            var combat = CombatBetween(hero, monster, new FixedRandomSource(100));
            combat.RunTurn(1);
            return Of(combat, CombatEventType.Hit).First().Damage;
        }

        var plain = HitDamage();

        Assert.True(plain > 0);
        Assert.Equal(plain * 2, HitDamage(new DamageTakenReaction(DamageType.Fire, 100)), precision: 3);
        Assert.Equal(plain, HitDamage(new DamageTakenReaction(DamageType.Cutting, 100)), precision: 3);
    }

    [Fact]
    public void Damage_over_time_follows_the_reactions_to_its_type_too()
    {
        var hero = Fighter("Hero");
        var monster = Fighter("Monster", new DamageTakenReaction(DamageType.Fire, 50));
        monster.ApplyEffect(Active(Burn, 10, hero));

        var combat = CombatBetween(hero, monster);
        combat.RunTurn(2);

        Assert.Equal(150, Of(combat, CombatEventType.EffectDamage).Single().Damage);
    }

    [Fact]
    public void Damage_on_attack_follows_the_reactions_to_its_type()
    {
        var hero = FighterWith("Hero", new CreatureTraits { DamageReactions = [new DamageTakenReaction(DamageType.Poison, -50)] },
            TestObjectMother.CreateWeapon("Quick weapon", 1));
        hero.ApplyEffect(Active(Poison, 10, Fighter("Monster")));

        var combat = CombatBetween(hero, Fighter("Monster"), new FixedRandomSource(1));
        combat.RunTurn(1);

        Assert.Equal(1.5f, Of(combat, CombatEventType.EffectDamage).First().Damage);
    }

    [Fact]
    public void Damage_of_a_type_applies_the_effect_its_reaction_names_for_its_minimum_duration()
    {
        var monster = Fighter("Monster", new ApplyEffectReaction(DamageType.Fire, Slow));

        var (combat, _, _) = Cast(Spell(DamageType.Fire), monster);

        var slow = Assert.Single(monster.ActiveEffects);
        Assert.Equal((Slow.Id, Slow.MinimumDuration, 1f), (slow.Definition.Id, slow.RemainingSeconds, slow.Scaling));
        Assert.Single(Of(combat, CombatEventType.EffectApplied));
    }

    [Fact]
    public void Damage_of_another_type_applies_nothing()
    {
        var monster = Fighter("Monster", new ApplyEffectReaction(DamageType.Fire, Slow));

        Cast(Spell(DamageType.Cold), monster);

        Assert.Empty(monster.ActiveEffects);
    }

    [Fact]
    public void Damage_brought_to_the_minimum_still_applies_the_effect()
    {
        var monster = Fighter("Monster", new DamageTakenReaction(DamageType.Fire, -100), new ApplyEffectReaction(DamageType.Fire, Slow));

        var (combat, _, _) = Cast(Spell(DamageType.Fire, damage: 0), monster);

        Assert.Equal(DamageReactionRules.MinimumDamage, PowerDamage(combat));
        Assert.Single(monster.ActiveEffects);
    }

    [Fact]
    public void A_weakness_percent_and_an_applied_effect_can_share_a_type()
    {
        var monster = Fighter("Monster", new DamageTakenReaction(DamageType.Fire, 100), new ApplyEffectReaction(DamageType.Fire, Slow));

        var (combat, _, _) = Cast(Spell(DamageType.Fire), monster);

        Assert.Equal(200, PowerDamage(combat));
        Assert.Single(monster.ActiveEffects);
    }

    [Fact]
    public void A_power_that_deals_damage_needs_a_damage_type()
    {
        var typeless = new PowerDefinition("spell", "Spell", CombatPower.GoblinPunch, 2, 5, 5, []).WithTest() with { DamageType = null };

        Assert.Throws<ArgumentException>(() => new PowerCatalog([typeless]));
    }

    [Fact]
    public void Only_elements_can_replace_the_physical_type_of_a_natural_weapon()
    {
        Assert.Equal(DamageType.Acid, new NaturalWeapon(WeaponSize.Light, WeaponDamageCategory.Piercing, DamageType.Acid).Element);
        Assert.Throws<ArgumentOutOfRangeException>(() => new NaturalWeapon(WeaponSize.Light, WeaponDamageCategory.Piercing, DamageType.Cutting));
    }

    [Fact]
    public void An_invalid_reaction_makes_the_traits_invalid()
    {
        var invalid = new CreatureTraits { DamageReactions = [new DamageTakenReaction(DamageType.Fire, 0)] };

        Assert.False(invalid.IsValid());
        Assert.True(new CreatureTraits { DamageReactions = [new DamageTakenReaction(DamageType.Fire, 10)] }.IsValid());
    }
}
