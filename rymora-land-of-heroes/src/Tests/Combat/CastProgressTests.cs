using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class CastProgressTests
{
    private static (Combatant Hero, CombatInstance Combat) HeroCastingForTenSeconds(float castingSpeed = 0)
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        var power = Hex("slow-cast", PoisonId) with { CastingTime = 10 };
        hero.Creature.SetCombatStrategy([new(power.Behavior, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: power.Id)]);
        if (castingSpeed != 0)
        {
            hero.ApplyEffect(Active(PropertyEffect("quickening", PropertyType.CastingSpeed, castingSpeed), 100, hero));
        }

        return (hero, CombatBetween(hero, monster, new FixedRandomSource(50), powers: new PowerCatalog([power])));
    }

    [Fact]
    public void A_cast_starts_empty_and_keeps_its_casting_time()
    {
        var (hero, combat) = HeroCastingForTenSeconds();

        combat.RunTurn(0.1f);

        Assert.Equal(10, hero.ActiveCast!.TotalSeconds);
        Assert.InRange(hero.ActiveCast.Progress, 0, 0.02f);
    }

    [Fact]
    public void A_cast_fills_as_the_casting_time_passes()
    {
        var (hero, combat) = HeroCastingForTenSeconds();

        combat.RunTurn(5);

        Assert.Equal(0.5f, hero.ActiveCast!.Progress, precision: 2);
    }

    [Fact]
    public void Casting_speed_makes_the_cast_fill_faster()
    {
        var (hero, combat) = HeroCastingForTenSeconds(castingSpeed: 100);

        combat.RunTurn(2.5f);

        Assert.Equal(0.5f, hero.ActiveCast!.Progress, precision: 2);
        Assert.Equal(10, hero.ActiveCast.TotalSeconds);
    }
}
