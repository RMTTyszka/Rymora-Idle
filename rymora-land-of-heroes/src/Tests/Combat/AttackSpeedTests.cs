using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class AttackSpeedTests
{
    private const float BaseCooldown = 10;

    private static Creature Creature(int mainHandLevel = 1, int? offhandLevel = null)
    {
        var creature = TestObjectMother.CreateCreature("Fighter").WithoutAgility();
        creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Sword", BaseCooldown) with { Level = mainHandLevel };
        if (offhandLevel is { } level)
        {
            creature.Equipment.Offhand = TestObjectMother.CreateWeapon("Dagger", BaseCooldown) with { Level = level };
        }

        return creature;
    }

    [Fact]
    public void Each_weapon_level_above_the_first_speeds_up_that_weapon_by_two_percent()
    {
        var fighter = new Combatant(Creature(mainHandLevel: 6));

        Assert.Equal(BaseCooldown / 1.10f, fighter.MainHandCooldown.TotalCooldown, 3);
    }

    [Fact]
    public void The_weapon_level_only_speeds_up_the_attacks_of_that_weapon()
    {
        var fighter = new Combatant(Creature(mainHandLevel: 6, offhandLevel: 1));

        Assert.Equal(BaseCooldown / 1.10f, fighter.MainHandCooldown.TotalCooldown, 3);
        Assert.Equal(BaseCooldown, fighter.OffhandCooldown!.TotalCooldown, 3);
    }

    [Fact]
    public void Each_weapon_has_the_speed_of_its_own_level()
    {
        var fighter = new Combatant(Creature(mainHandLevel: 6, offhandLevel: 11));

        Assert.Equal(BaseCooldown / 1.10f, fighter.MainHandCooldown.TotalCooldown, 3);
        Assert.Equal(BaseCooldown / 1.20f, fighter.OffhandCooldown!.TotalCooldown, 3);
    }

    [Fact]
    public void Each_level_of_agility_speeds_up_every_weapon_by_two_percent()
    {
        var creature = Creature(offhandLevel: 1);
        creature.Attributes[AttributeType.Agility].AddPoints(5 * 5);

        var fighter = new Combatant(creature);

        Assert.Equal(BaseCooldown / 1.10f, fighter.MainHandCooldown.TotalCooldown, 3);
        Assert.Equal(BaseCooldown / 1.10f, fighter.OffhandCooldown!.TotalCooldown, 3);
    }

    [Fact]
    public void The_property_agility_and_weapon_level_add_up()
    {
        var creature = Creature(mainHandLevel: 6, offhandLevel: 1);
        creature.Attributes[AttributeType.Agility].AddPoints(5 * 5);
        creature.Properties[PropertyType.AttackSpeed].AddPoints(0.5f);

        var fighter = new Combatant(creature);

        Assert.Equal(BaseCooldown / 1.70f, fighter.MainHandCooldown.TotalCooldown, 3);
        Assert.Equal(BaseCooldown / 1.60f, fighter.OffhandCooldown!.TotalCooldown, 3);
    }

    [Fact]
    public void The_total_bonus_cannot_slow_a_weapon_below_a_hundredth_of_its_pace()
    {
        var creature = Creature(mainHandLevel: 6);
        creature.Properties[PropertyType.AttackSpeed].AddPoints(-5);

        var fighter = new Combatant(creature);

        Assert.Equal(BaseCooldown * 100, fighter.MainHandCooldown.TotalCooldown, 2);
    }

    [Fact]
    public void An_agility_effect_changes_every_cooldown_and_keeps_its_progress()
    {
        var fighter = new Combatant(Creature(offhandLevel: 1));
        fighter.MainHandCooldown.Tick(5);
        fighter.OffhandCooldown!.Tick(2);
        var agile = Active(AttributeEffect("agile", AttributeType.Agility, 5 * 5), 10, fighter);

        fighter.ApplyEffect(agile);

        Assert.Equal((BaseCooldown / 1.10f, 5 / 1.10f), (fighter.MainHandCooldown.TotalCooldown, fighter.MainHandCooldown.CurrentCooldown));
        Assert.Equal((BaseCooldown / 1.10f, 8 / 1.10f), (fighter.OffhandCooldown.TotalCooldown, fighter.OffhandCooldown.CurrentCooldown));
        fighter.RemoveEffect(agile);
        Assert.Equal((BaseCooldown, 5f), (fighter.MainHandCooldown.TotalCooldown, fighter.MainHandCooldown.CurrentCooldown));
    }
}
