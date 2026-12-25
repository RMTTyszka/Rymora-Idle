using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class AttackSpeedTests
{
    private const float BaseCooldown = 10;

    private static Creature Creature(int mainHandLevel = 1, int? offhandLevel = null, bool agilitySpeedsWeapons = false)
    {
        var creature = TestObjectMother.CreateCreature("Fighter", agilitySpeedsWeapons: agilitySpeedsWeapons).WithoutAgility();
        creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Sword", BaseCooldown) with { Level = mainHandLevel };
        if (offhandLevel is { } level)
        {
            creature.Equipment.Offhand = TestObjectMother.CreateWeapon("Dagger", BaseCooldown) with { Level = level };
        }

        return creature;
    }

    [Fact]
    public void Each_weapon_level_above_the_first_gives_one_point_worth_two_percent()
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
    public void Each_level_of_agility_gives_one_point_to_every_weapon()
    {
        var creature = Creature(offhandLevel: 1, agilitySpeedsWeapons: true);
        creature.Attributes[AttributeType.Agility].AddPoints(5 * 5);

        var fighter = new Combatant(creature);

        Assert.Equal(BaseCooldown / 1.10f, fighter.MainHandCooldown.TotalCooldown, 3);
        Assert.Equal(BaseCooldown / 1.10f, fighter.OffhandCooldown!.TotalCooldown, 3);
    }

    [Fact]
    public void The_property_points_agility_and_weapon_level_add_up_before_the_percent_per_point()
    {
        var creature = Creature(mainHandLevel: 6, offhandLevel: 1, agilitySpeedsWeapons: true);
        creature.Attributes[AttributeType.Agility].AddPoints(5 * 5);
        creature.Properties[PropertyType.AttackSpeed].AddPoints(25);

        var fighter = new Combatant(creature);

        Assert.Equal(BaseCooldown / 1.70f, fighter.MainHandCooldown.TotalCooldown, 3);
        Assert.Equal(BaseCooldown / 1.60f, fighter.OffhandCooldown!.TotalCooldown, 3);
    }

    [Fact]
    public void The_total_bonus_cannot_slow_a_weapon_below_a_hundredth_of_its_pace()
    {
        var creature = Creature(mainHandLevel: 6);
        creature.Properties[PropertyType.AttackSpeed].AddPoints(-500);

        var fighter = new Combatant(creature);

        Assert.Equal(BaseCooldown * 100, fighter.MainHandCooldown.TotalCooldown, 2);
    }

    [Fact]
    public void An_agility_effect_changes_every_cooldown_and_keeps_its_progress()
    {
        // Agility never reads below 1 point (a fifth of a level), so it already gives a fifth of a point before the effect.
        var before = 1 + 0.02f * (1 / 5f);
        var after = 1 + 0.02f * (26 / 5f);
        var fighter = new Combatant(Creature(offhandLevel: 1, agilitySpeedsWeapons: true));
        fighter.MainHandCooldown.Tick(5);
        fighter.OffhandCooldown!.Tick(2);
        var mainHandLeft = fighter.MainHandCooldown.CurrentCooldown;
        var offhandLeft = fighter.OffhandCooldown.CurrentCooldown;
        var agile = Active(AttributeEffect("agile", AttributeType.Agility, 5 * 5), 10, fighter);

        fighter.ApplyEffect(agile);

        Assert.Equal(BaseCooldown / after, fighter.MainHandCooldown.TotalCooldown, 3);
        Assert.Equal(mainHandLeft * before / after, fighter.MainHandCooldown.CurrentCooldown, 3);
        Assert.Equal(BaseCooldown / after, fighter.OffhandCooldown.TotalCooldown, 3);
        Assert.Equal(offhandLeft * before / after, fighter.OffhandCooldown.CurrentCooldown, 3);
        fighter.RemoveEffect(agile);
        Assert.Equal(BaseCooldown / before, fighter.MainHandCooldown.TotalCooldown, 3);
        Assert.Equal(mainHandLeft, fighter.MainHandCooldown.CurrentCooldown, 3);
    }

    [Fact]
    public void An_effect_of_five_points_speeds_up_every_weapon_by_ten_percent()
    {
        var fighter = new Combatant(Creature(offhandLevel: 1));

        fighter.ApplyEffect(Active(PropertyEffect("quick", PropertyType.AttackSpeed, 5), 10, fighter));

        Assert.Equal(BaseCooldown / 1.10f, fighter.MainHandCooldown.TotalCooldown, 3);
        Assert.Equal(BaseCooldown / 1.10f, fighter.OffhandCooldown!.TotalCooldown, 3);
    }

    [Fact]
    public void Worn_boots_give_one_point_per_level_above_the_first_to_every_weapon()
    {
        var creature = Creature(mainHandLevel: 1, offhandLevel: 1);
        creature.Equipment.Equip(EquipmentSlot.Feet, new SlottedEquipmentInstance("Boots", 6, EquipmentSlot.Feet, EquipmentKind.Other));

        var fighter = new Combatant(creature);

        Assert.Equal(BaseCooldown / 1.10f, fighter.MainHandCooldown.TotalCooldown, 3);
        Assert.Equal(BaseCooldown / 1.10f, fighter.OffhandCooldown!.TotalCooldown, 3);
    }

    [Fact]
    public void A_point_is_worth_the_configured_percent_and_an_agility_level_the_configured_points()
    {
        var config = new AttackSpeedConfig(PercentPerPoint: 3, PointsPerAgilityLevel: 2);

        Assert.Equal(0.30f, config.BonusOf(10), 5);
        Assert.Equal(0.02f * 10, AttackSpeedConfig.Default.BonusOf(10), 5);
        Assert.Equal(1, AttackSpeedConfig.Default.PointsPerAgilityLevel);
    }
}
