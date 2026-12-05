using System.Text.Json;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class WeaponTraitTests
{
    [Theory]
    [InlineData(WeaponTrait.Ranged, "B")]
    [InlineData(WeaponTrait.Exotic, "B")]
    public void Traits_change_the_target_selected_by_aggro(WeaponTrait trait, string expectedTarget)
    {
        var attacker = TestObjectMother.CreateCreature("Attacker");
        var withTrait = TestObjectMother.CreateCreature(trait == WeaponTrait.Ranged ? "A" : "B");
        var neutral = TestObjectMother.CreateCreature(trait == WeaponTrait.Ranged ? "B" : "A");
        withTrait.Equipment.MainHand = TestObjectMother.CreateWeapon("Trait weapon", 100) with { Traits = trait };
        neutral.Equipment.MainHand = TestObjectMother.CreateWeapon("Normal weapon", 100);

        var combat = CombatInstance.Restore([new Combatant(attacker)], [new Combatant(withTrait), new Combatant(neutral)], TestObjectMother.CreateGameConfig().Combat);
        combat.RunTurn(1);

        var attack = Assert.Single(combat.RecentEvents, e => e.Source.Creature == attacker && e.Type is CombatEventType.Hit or CombatEventType.Miss);
        Assert.Equal(expectedTarget, attack.Target.Creature.Name);
    }

    [Fact]
    public void Trait_on_an_offhand_weapon_affects_targeting()
    {
        var attacker = TestObjectMother.CreateCreature("Attacker");
        var neutral = TestObjectMother.CreateCreature("A");
        var exotic = TestObjectMother.CreateCreature("B");
        neutral.Equipment.MainHand = TestObjectMother.CreateWeapon("Normal", 100);
        exotic.Equipment.MainHand = TestObjectMother.CreateWeapon("Normal", 100);
        exotic.Equipment.Offhand = TestObjectMother.CreateWeapon("Exotic", 100) with { Traits = WeaponTrait.Exotic };
        var combat = CombatInstance.Restore([new Combatant(attacker)], [new Combatant(neutral), new Combatant(exotic)], TestObjectMother.CreateGameConfig().Combat);
        combat.RunTurn(1);
        var attack = Assert.Single(combat.RecentEvents, e => e.Source.Creature == attacker && e.Type is CombatEventType.Hit or CombatEventType.Miss);
        Assert.Same(exotic, attack.Target.Creature);
    }

    [Fact]
    public void Traits_on_both_weapons_stack_and_opposing_traits_cancel()
    {
        var attacker = TestObjectMother.CreateCreature("Attacker");
        var both = TestObjectMother.CreateCreature("A", new(100, 0));
        var neutral = TestObjectMother.CreateCreature("B", new(100, 0));
        both.Equipment.MainHand = TestObjectMother.CreateWeapon("Bow", 100) with { Traits = WeaponTrait.Ranged };
        both.Equipment.Offhand = TestObjectMother.CreateWeapon("Exotic dagger", 100) with { Traits = WeaponTrait.Exotic };
        neutral.Equipment.MainHand = TestObjectMother.CreateWeapon("Normal", 100);
        neutral.TakeDamage(2);
        var combat = CombatInstance.Restore([new Combatant(attacker)], [new Combatant(both), new Combatant(neutral)], TestObjectMother.CreateGameConfig().Combat);

        combat.RunTurn(1);

        var attack = Assert.Single(combat.RecentEvents, e => e.Source.Creature == attacker && e.Type is CombatEventType.Hit or CombatEventType.Miss);
        Assert.Same(neutral, attack.Target.Creature);
    }

    [Fact]
    public void Two_exotic_weapons_stack_against_lost_life_aggro()
    {
        var attacker = TestObjectMother.CreateCreature("Attacker");
        var exotic = TestObjectMother.CreateCreature("A", new(100, 0));
        var wounded = TestObjectMother.CreateCreature("B", new(100, 0));
        exotic.Equipment.MainHand = TestObjectMother.CreateWeapon("First", 100) with { Traits = WeaponTrait.Exotic };
        exotic.Equipment.Offhand = TestObjectMother.CreateWeapon("Second", 100) with { Traits = WeaponTrait.Exotic };
        wounded.Equipment.MainHand = TestObjectMother.CreateWeapon("Normal", 100);
        wounded.TakeDamage(7);
        var combat = CombatInstance.Restore([new Combatant(attacker)], [new Combatant(exotic), new Combatant(wounded)], TestObjectMother.CreateGameConfig().Combat);
        combat.RunTurn(1);
        var attack = Assert.Single(combat.RecentEvents, e => e.Source.Creature == attacker && e.Type is CombatEventType.Hit or CombatEventType.Miss);
        Assert.Same(exotic, attack.Target.Creature);
    }

    [Fact]
    public void Factory_and_serialization_preserve_traits_and_old_weapons_default_to_none()
    {
        var template = TestObjectMother.CreateWeapon("Trait weapon", 1) with { Traits = WeaponTrait.Ranged | WeaponTrait.Exotic };
        var item = Assert.IsType<WeaponInstance>(new EquipmentFactory().Create(template, 3));
        Assert.Equal(template.Traits, item.Traits);
        var json = JsonSerializer.Serialize(item);
        Assert.Equal(item.Traits, JsonSerializer.Deserialize<WeaponInstance>(json)!.Traits);
        var fields = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!;
        fields.Remove("Traits");
        Assert.Equal(WeaponTrait.None, JsonSerializer.Deserialize<WeaponInstance>(JsonSerializer.Serialize(fields))!.Traits);
    }
}
