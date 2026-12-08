using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class ActiveEffectTests
{
    private static bool Apply(Combatant bearer, EffectDefinition effect, int tier = 1, float seconds = 10) =>
        bearer.TryApplyEffect(Active(effect, tier, seconds, bearer));

    [Fact]
    public void A_higher_tier_replaces_the_current_one_with_its_own_duration()
    {
        var bearer = QuietFighter("Bearer");
        Apply(bearer, Slow);

        var applied = Apply(bearer, Slow, tier: 2, seconds: 20);

        var effect = Assert.Single(bearer.ActiveEffects);
        Assert.True(applied);
        Assert.Equal((2, 20f), (effect.Tier, effect.RemainingSeconds));
    }

    [Fact]
    public void The_same_tier_refreshes_the_duration_to_the_new_one_even_when_shorter()
    {
        var bearer = QuietFighter("Bearer");
        Apply(bearer, Slow);

        var applied = Apply(bearer, Slow, seconds: 4);

        var effect = Assert.Single(bearer.ActiveEffects);
        Assert.True(applied);
        Assert.Equal((1, 4f), (effect.Tier, effect.RemainingSeconds));
    }

    [Fact]
    public void A_lower_tier_does_nothing()
    {
        var bearer = QuietFighter("Bearer");
        Apply(bearer, Slow, tier: 2, seconds: 20);

        var applied = Apply(bearer, Slow, seconds: 30);

        var effect = Assert.Single(bearer.ActiveEffects);
        Assert.False(applied);
        Assert.Equal((2, 20f), (effect.Tier, effect.RemainingSeconds));
    }

    [Fact]
    public void Different_effects_stay_active_together()
    {
        var bearer = QuietFighter("Bearer");

        Apply(bearer, Slow);
        Apply(bearer, Poison);

        Assert.Equal([SlowId, PoisonId], bearer.ActiveEffects.Select(effect => effect.Definition.Id));
        Assert.True(bearer.HasEffect(SlowId));
        Assert.False(bearer.HasEffect(BurnId));
    }

    [Fact]
    public void An_effective_property_adds_the_effect_to_the_creatures_own_value()
    {
        var bearer = QuietFighter("Bearer");
        bearer.Creature.Properties[PropertyType.Hit].AddPoints(7);

        Apply(bearer, Focus);

        Assert.Equal(17, bearer.GetProperty(PropertyType.Hit));
        Assert.Equal(7, bearer.Creature.Properties[PropertyType.Hit].GetValue());
    }

    [Fact]
    public void Of_several_bonuses_only_the_highest_counts()
    {
        var bearer = QuietFighter("Bearer");

        Apply(bearer, Blessing);
        Apply(bearer, Focus);

        Assert.Equal(10, bearer.GetProperty(PropertyType.Hit));
    }

    [Fact]
    public void Of_several_penalties_only_the_worst_counts()
    {
        var bearer = QuietFighter("Bearer");

        Apply(bearer, Curse);
        Apply(bearer, Dread);

        Assert.Equal(-8, bearer.GetProperty(PropertyType.Hit));
    }

    [Fact]
    public void The_best_bonus_and_the_worst_penalty_both_apply()
    {
        var bearer = QuietFighter("Bearer");

        foreach (var effect in new[] { Focus, Blessing, Curse, Dread })
        {
            Apply(bearer, effect);
        }

        Assert.Equal(2, bearer.GetProperty(PropertyType.Hit));
    }

    [Fact]
    public void An_effect_leaves_the_other_properties_alone()
    {
        var bearer = QuietFighter("Bearer");

        Apply(bearer, Focus);

        Assert.Equal(0, bearer.GetProperty(PropertyType.Evasion));
    }

    [Fact]
    public void Removing_an_effect_removes_what_it_added()
    {
        var bearer = QuietFighter("Bearer");
        var focus = Active(Focus, 1, 10, bearer);
        bearer.TryApplyEffect(focus);

        bearer.RemoveEffect(focus);

        Assert.Equal(0, bearer.GetProperty(PropertyType.Hit));
    }

    [Fact]
    public void Attack_speed_follows_the_effects_and_keeps_the_progress_of_the_cooldown()
    {
        var creature = TestObjectMother.CreateCreature("Bearer");
        creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Sword", attackSpeed: 4);
        var bearer = new Combatant(creature);
        bearer.MainHandCooldown.Tick(2);
        var slow = Active(Slow, 1, 10, bearer);

        bearer.TryApplyEffect(slow);

        Assert.Equal((8f, 4f), (bearer.MainHandCooldown.TotalCooldown, bearer.MainHandCooldown.CurrentCooldown));
        bearer.RemoveEffect(slow);
        Assert.Equal((4f, 2f), (bearer.MainHandCooldown.TotalCooldown, bearer.MainHandCooldown.CurrentCooldown));
    }

    [Fact]
    public void Attack_speed_cannot_slow_a_combatant_to_a_standstill()
    {
        var creature = TestObjectMother.CreateCreature("Bearer");
        creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Sword", attackSpeed: 4);
        var bearer = new Combatant(creature);

        bearer.TryApplyEffect(Active(PropertyEffect("crippling", PropertyType.AttackSpeed, -5), 1, 10, bearer));

        Assert.Equal(400, bearer.MainHandCooldown.TotalCooldown, 2);
    }

    [Fact]
    public void Attack_speed_applies_to_the_offhand_weapon_too()
    {
        var creature = TestObjectMother.CreateCreature("Bearer");
        creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Sword", attackSpeed: 2);
        creature.Equipment.Offhand = TestObjectMother.CreateWeapon("Dagger", attackSpeed: 1);
        var bearer = new Combatant(creature);

        bearer.TryApplyEffect(Active(Haste, 1, 10, bearer));

        Assert.Equal(0.5f, bearer.OffhandCooldown!.TotalCooldown);
    }

    [Fact]
    public void Clearing_the_effects_removes_them_all()
    {
        var bearer = QuietFighter("Bearer");
        Apply(bearer, Slow);
        Apply(bearer, Focus);

        bearer.ClearEffects();

        Assert.Empty(bearer.ActiveEffects);
    }
}
