using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

/// <summary>
/// Every hero and monster here has 5 points in each skill and attribute. A hero with a base damage 10 weapon deals 13 to a
/// target with nothing to reduce it, and 11 to one with the Parry and Vitality of an untrained creature.
/// </summary>
public sealed class ItemLevelCombatTests
{
    private const int HitDamageOfTenBaseDamage = 13;
    private const int UntrainedFortitude = 2;

    private static IEnumerable<CombatEvent> Of(CombatInstance combat, CombatEventType type) =>
        combat.RecentEvents.Where(entry => entry.Type == type);

    [Theory]
    [InlineData(ShieldSize.Light, 1, 1)]
    [InlineData(ShieldSize.Medium, 1, 3)]
    [InlineData(ShieldSize.Heavy, 1, 5)]
    [InlineData(ShieldSize.Medium, 2, 6)]
    public void A_shield_adds_levels_of_parry_to_the_fortitude_of_its_wearer(ShieldSize size, int shieldLevel, int extraFortitude)
    {
        var hero = QuietFighter("Hero");
        hero.Creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Quick weapon", 1, baseDamage: 10);
        var monster = QuietFighter("Monster");
        monster.Creature.Equipment.Equip(EquipmentSlot.Offhand, new SlottedEquipmentInstance("Shield", shieldLevel, EquipmentSlot.Offhand,
            EquipmentKind.Shield, ShieldSize: size));
        var combat = CombatBetween(new Combatant(hero.Creature), monster, new FixedRandomSource(1));

        combat.RunTurn(1);

        var hit = Of(combat, CombatEventType.Hit).Single();
        Assert.Equal(HitDamageOfTenBaseDamage - UntrainedFortitude - extraFortitude, hit.Damage);
    }

    [Theory]
    [InlineData(null, 50, CombatEventType.Hit)]
    [InlineData(ShieldSize.Light, 50, CombatEventType.Hit)]
    [InlineData(ShieldSize.Medium, 54, CombatEventType.Miss)]
    [InlineData(ShieldSize.Medium, 55, CombatEventType.Hit)]
    [InlineData(ShieldSize.Heavy, 59, CombatEventType.Miss)]
    [InlineData(ShieldSize.Heavy, 60, CombatEventType.Hit)]
    public void A_shield_takes_points_of_hit_from_every_attack_of_its_bearer(ShieldSize? size, int hitRoll, CombatEventType expected)
    {
        var hero = TestObjectMother.CreateCreature("Hero", new(1000, 0));
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Sword", attackSpeed: 1);
        if (size is { } shieldSize)
        {
            hero.Equipment.Equip(EquipmentSlot.Offhand, new SlottedEquipmentInstance("Shield", 1, EquipmentSlot.Offhand,
                EquipmentKind.Shield, ShieldSize: shieldSize));
        }

        var monster = TestObjectMother.CreateCreature("Goblin", new(1000, 0));
        monster.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow weapon", attackSpeed: 100);
        var rules = TestObjectMother.CreateGameConfig().Combat with { HitRollRange = new RollRange(1, 100), DefenseBase = 50 };
        var combat = new CombatInstance([hero], [monster], rules, new SequenceRandomSource(hitRoll),
            initiativeRandomSource: new SequenceRandomSource(100, 1), progressionRandomSource: new FixedRandomSource(10_000));

        combat.RunTurn(1);

        Assert.Equal(expected, combat.RecentEvents.First().Type);
    }

    [Fact]
    public void The_attack_damage_of_the_weapon_level_counts_in_the_damage()
    {
        var hero = QuietFighter("Hero");
        hero.Creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Quick weapon", 1, baseDamage: 10) with { Level = 3 };
        var combat = CombatBetween(new Combatant(hero.Creature), QuietFighter("Monster"), new FixedRandomSource(1));

        combat.RunTurn(1);

        var hit = Of(combat, CombatEventType.Hit).Single();
        Assert.Equal(HitDamageOfTenBaseDamage - UntrainedFortitude + 24, hit.Damage);
    }

    [Fact]
    public void An_offhand_weapon_adds_its_level_bonus_to_its_own_attacks_only()
    {
        var hero = QuietFighter("Hero");
        hero.Creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Quick weapon", 1, baseDamage: 10) with { Level = 3 };
        hero.Creature.Equipment.Offhand = TestObjectMother.CreateWeapon("Quick dagger", 1, baseDamage: 10) with { Slot = EquipmentSlot.Offhand };
        var combat = CombatBetween(new Combatant(hero.Creature), QuietFighter("Monster"), new FixedRandomSource(1));

        combat.RunTurn(1);

        var damages = Of(combat, CombatEventType.Hit).Select(hit => hit.Damage).Order().ToArray();
        Assert.Equal([HitDamageOfTenBaseDamage - UntrainedFortitude, HitDamageOfTenBaseDamage - UntrainedFortitude + 24], damages);
    }

    [Fact]
    public void An_offhand_weapon_of_a_higher_level_gives_its_bonus_to_its_own_attacks()
    {
        var hero = QuietFighter("Hero");
        hero.Creature.Equipment.Offhand = TestObjectMother.CreateWeapon("Quick dagger", 1, baseDamage: 10) with
        {
            Slot = EquipmentSlot.Offhand, Level = 3
        };
        var combat = CombatBetween(new Combatant(hero.Creature), QuietFighter("Monster"), new FixedRandomSource(1));

        combat.RunTurn(1);

        var hit = Of(combat, CombatEventType.Hit).Single();
        Assert.Equal(HitDamageOfTenBaseDamage - UntrainedFortitude + 24, hit.Damage);
    }
}
