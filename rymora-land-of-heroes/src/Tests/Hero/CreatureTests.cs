using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Hero;

public sealed class CreatureTests
{
    [Theory]
    [InlineData(-5, 0)]
    [InlineData(5, 5)]
    public void A_heal_weakened_below_zero_heals_nothing(float amount, float healed)
    {
        var hero = TestObjectMother.CreateCreature("Hero");
        hero.TakeDamage(10);

        Assert.Equal(healed, hero.HealDirectly(amount));
        Assert.Equal(healed, hero.HealOverTime(amount));
    }

    [Fact]
    public void Constructor_uses_the_global_spirit_point_pool()
    {
        var scenario = HeroObjectMother.CreatureConstructorInput();
        var settings = new SpiritPointsConfig(20, 3);
        var intuition = (int)scenario.InputAttributes[AttributeType.Intuition].GetValue();

        var creature = new Creature(scenario.InputName, scenario.InputAttributes, scenario.InputSkills, scenario.InputProperties,
            scenario.InputEquipment, scenario.InputLifeConfig, spiritPointsConfig: settings);

        Assert.Equal(20 + 3 * intuition, creature.SpiritPoints);
    }

    [Fact]
    public void Constructor_calculates_max_life_from_life_config()
    {
        var scenario = HeroObjectMother.CreatureConstructorInput();

        var creature = new Creature(
            scenario.InputName,
            scenario.InputAttributes,
            scenario.InputSkills,
            scenario.InputProperties,
            scenario.InputEquipment,
            scenario.InputLifeConfig);

        Assert.Equal(scenario.ExpectedMaxLife, creature.MaxLife);
    }

    [Fact]
    public void TakeDamage_clamps_life_at_zero()
    {
        var scenario = HeroObjectMother.LivingCreatureAndFatalDamage();

        scenario.InputCreature.TakeDamage(scenario.InputDamage);

        Assert.Equal(scenario.ExpectedLife, scenario.InputCreature.Life);
    }

    [Fact]
    public void Heal_clamps_life_at_max_life()
    {
        var scenario = HeroObjectMother.InjuredCreatureAndLargeHeal();

        scenario.InputCreature.Heal(scenario.InputHeal);

        Assert.Equal(scenario.ExpectedLife, scenario.InputCreature.Life);
    }
}
