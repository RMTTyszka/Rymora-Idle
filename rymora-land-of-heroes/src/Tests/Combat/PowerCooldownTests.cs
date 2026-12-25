using RymoraLandOfHeroes.Core.Combat;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

/// <summary>Instant powers, power cooldowns and powers several heroes can know (Ramiro, 2026-12-25).</summary>
public sealed class PowerCooldownTests
{
    private static PowerDefinition Mend(float castingTime = 0, float cooldown = 0) =>
        new("mend", "Mend", CombatPower.Heal, castingTime, 5, 5, [], Category: PowerCategory.Spell)
        {
            SpiritPointCost = 0,
            Cooldown = cooldown
        };

    private static (Combatant Hero, CombatInstance Combat) HeroMending(PowerDefinition mend)
    {
        var hero = QuietFighter("Hero");
        hero.Creature.SetCombatStrategy([new(mend.Behavior, CombatRuleTarget.Self, CombatRuleCondition.Always, PowerId: mend.Id)]);
        return (hero, CombatBetween(hero, QuietFighter("Monster"), new FixedRandomSource(50), powers: new PowerCatalog([mend])));
    }

    private static int Heals(CombatInstance combat) => combat.RecentEvents.Count(entry => entry.Type == CombatEventType.Healed);

    [Fact]
    public void A_power_with_no_casting_time_lands_in_the_turn_it_is_used_and_leaves_no_cast()
    {
        var (hero, combat) = HeroMending(Mend());

        combat.RunTurn(0.1f);

        Assert.Equal(1, Heals(combat));
        Assert.Null(hero.ActiveCast);
    }

    [Fact]
    public void A_power_waits_its_cooldown_before_it_can_be_used_again()
    {
        var (hero, combat) = HeroMending(Mend(cooldown: 10));

        combat.RunTurn(0.1f);
        for (var turn = 0; turn < 50; turn++)
        {
            combat.RunTurn(0.1f);
        }

        Assert.Equal(1, Heals(combat));
        Assert.Equal(5f, hero.Creature.PowerCooldowns.RemainingOf("mend"), precision: 3);
    }

    [Fact]
    public void A_power_can_be_used_again_once_its_cooldown_is_over()
    {
        var (_, combat) = HeroMending(Mend(cooldown: 1));

        for (var turn = 0; turn < 25; turn++)
        {
            combat.RunTurn(0.1f);
        }

        Assert.Equal(3, Heals(combat));
    }

    [Fact]
    public void The_cooldown_starts_when_the_cast_begins()
    {
        var (hero, combat) = HeroMending(Mend(castingTime: 2, cooldown: 10));

        combat.RunTurn(0.5f);

        Assert.NotNull(hero.ActiveCast);
        Assert.Equal(10, hero.Creature.PowerCooldowns.RemainingOf("mend"), precision: 3);
    }

    [Fact]
    public void Cooldowns_count_play_time_down_and_end()
    {
        var cooldowns = new PowerCooldowns();
        cooldowns.Start(Mend(cooldown: 3));

        cooldowns.Advance(2);
        Assert.False(cooldowns.IsReady("mend"));
        cooldowns.Advance(1);

        Assert.True(cooldowns.IsReady("mend"));
        Assert.Empty(cooldowns.All);
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(-1, 0, false)]
    [InlineData(2, -1, false)]
    [InlineData(2, float.NaN, false)]
    public void Casting_time_and_cooldown_take_zero_or_more(float castingTime, float cooldown, bool valid)
    {
        var power = Mend(castingTime, 0) with { Cooldown = cooldown };

        if (valid)
        {
            Assert.True(new PowerCatalog([power]).Contains("mend"));
        }
        else
        {
            Assert.Throws<ArgumentException>(() => new PowerCatalog([power]));
        }
    }

    [Fact]
    public void Only_a_repeatable_power_can_be_known_by_several_heroes()
    {
        var catalog = new PowerCatalog([Mend(), Mend() with { Id = "shared", Repeatable = true }]);

        Assert.True(catalog.IsKnownByOneHero("mend"));
        Assert.False(catalog.IsKnownByOneHero("shared"));
    }
}
