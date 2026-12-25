using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class InnateBonusTests
{
    private static Combatant Fighter(params (PropertyType Property, float Amount)[] bonuses) =>
        new(TestObjectMother.CreateCreature("Fighter", innateBonuses: bonuses.ToDictionary(bonus => bonus.Property, bonus => bonus.Amount)));

    [Fact]
    public void The_race_and_kind_bonuses_count_in_the_property_combat_reads()
    {
        var fighter = Fighter((PropertyType.Evasion, 4), (PropertyType.Hit, -3));

        Assert.Equal(4, fighter.GetProperty(PropertyType.Evasion));
        Assert.Equal(-3, fighter.GetProperty(PropertyType.Hit));
        Assert.Equal(0, fighter.GetProperty(PropertyType.Critical));
    }

    [Fact]
    public void The_innate_bonus_adds_up_with_the_creatures_own_points_and_the_effects()
    {
        var fighter = Fighter((PropertyType.Hit, 4));
        fighter.Creature.Properties[PropertyType.Hit].AddPoints(7);

        fighter.ApplyEffect(Active(Focus, 10, fighter));

        Assert.Equal(21, fighter.GetProperty(PropertyType.Hit));
    }

    [Fact]
    public void The_attack_speed_points_of_the_race_speed_the_weapons_up()
    {
        var plain = new Combatant(TestObjectMother.CreateCreature("Plain", agilitySpeedsWeapons: false).WithoutAgility());
        var quick = new Combatant(TestObjectMother.CreateCreature("Quick",
            innateBonuses: new Dictionary<PropertyType, float> { [PropertyType.AttackSpeed] = 5 }, agilitySpeedsWeapons: false).WithoutAgility());

        var weapon = plain.Creature.Equipment.MainHand!;

        Assert.True(quick.AttackSpeedBonusOf(weapon) > plain.AttackSpeedBonusOf(weapon));
    }

    [Fact]
    public void A_creature_without_innate_bonuses_has_none()
    {
        var creature = TestObjectMother.CreateCreature("Plain");

        Assert.Empty(creature.InnateBonuses);
        Assert.Equal(0, creature.InnateBonus(PropertyType.Hit));
    }
}
