using System.Text.Json;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

/// <summary>Effects a creature has through the whole combat, and the Aggravated Wound that stops regeneration.</summary>
public sealed class InnateEffectTests
{
    private static readonly CombatConfig PowerRules = TestObjectMother.CreateGameConfig().Combat with { DefenseBase = 50 };

    private static readonly EffectDefinition TrollRegeneration = new("inline:troll:innate:0", "Troll Regeneration", EffectDefinition.UnusedMinimumDuration,
        [new HealOverTimePart(OverTimeMode.Fixed, 20, 2)]);

    private static Combatant Troll(params EffectDefinition[] innate)
    {
        var creature = TestObjectMother.CreateCreature("Troll", new LifeConfig(1000, 0), traits: new CreatureTraits { InnateEffects = innate }, agilitySpeedsWeapons: false).WithoutAgility();
        creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow weapon", 100);
        return new Combatant(creature);
    }

    private static IEnumerable<CombatEvent> Of(CombatInstance combat, CombatEventType type) =>
        combat.RecentEvents.Where(entry => entry.Type == type);

    private static CombatInstance Fight(Combatant hero, Combatant monster, PowerCatalog? powers = null) =>
        CombatInstance.Restore([hero], [monster], PowerRules, new FixedRandomSource(100), NoProgress, powers,
            effects: new EffectCatalog([.. Catalog.All, TrollRegeneration]));

    [Fact]
    public void An_innate_effect_is_on_the_creature_from_the_start_and_never_expires()
    {
        var troll = Troll(TrollRegeneration);
        troll.Creature.TakeDamage(500);

        var combat = Fight(Fighter(), troll);
        combat.RunTurn(100);

        var innate = Assert.Single(troll.ActiveEffects);
        Assert.True(innate.IsInnate);
        Assert.Equal(1000, troll.Creature.Life);
        Assert.Empty(Of(combat, CombatEventType.EffectExpired));
    }

    [Fact]
    public void An_innate_heal_over_time_recovers_life_every_interval()
    {
        var troll = Troll(TrollRegeneration);
        troll.Creature.TakeDamage(500);

        Fight(Fighter(), troll).RunTurn(6);

        Assert.Equal(560, troll.Creature.Life);
    }

    [Fact]
    public void Clearing_the_effects_leaves_the_innate_ones()
    {
        var troll = Troll(TrollRegeneration);
        troll.ApplyEffect(Active(Slow, 10, troll));

        troll.ClearEffects();

        Assert.Equal([TrollRegeneration.Id], troll.ActiveEffects.Select(effect => effect.Definition.Id));
    }

    [Fact]
    public void A_power_can_apply_an_effect_the_target_has_as_innate_and_both_stay()
    {
        var troll = Troll(Slow);
        var power = Hex("hex", Slow.Id);
        var hero = Fighter();
        hero.Creature.SetCombatStrategy([new(power.Behavior, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: power.Id)]);

        var combat = Fight(hero, troll, new PowerCatalog([power]));
        combat.RunTurn(power.CastingTime);

        Assert.Equal([true, false], troll.ActiveEffects.Select(effect => effect.IsInnate));
        Assert.Single(Of(combat, CombatEventType.EffectApplied));
    }

    [Fact]
    public void An_effect_the_creature_does_not_have_as_innate_is_applied_as_always()
    {
        var troll = Troll(TrollRegeneration);
        var power = Hex("hex", Slow.Id);
        var hero = Fighter();
        hero.Creature.SetCombatStrategy([new(power.Behavior, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: power.Id)]);

        var combat = Fight(hero, troll, new PowerCatalog([power]));
        combat.RunTurn(power.CastingTime);

        Assert.Equal(2, troll.ActiveEffects.Count);
        Assert.Single(Of(combat, CombatEventType.EffectApplied));
    }

    [Fact]
    public void An_innate_modifier_counts_like_any_other_effect()
    {
        var troll = Troll(PropertyEffect("tough", PropertyType.Protection, 7));

        Assert.Equal(7, troll.GetProperty(PropertyType.Protection));
    }

    [Fact]
    public void Aggravated_wound_stops_heal_over_time_but_not_a_direct_heal()
    {
        var troll = Troll(TrollRegeneration);
        troll.Creature.TakeDamage(500);
        troll.ApplyEffect(Active(AggravatedWound, 10, Fighter()));
        troll.Creature.SetCombatStrategy([new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.Always)]);

        var combat = Fight(Fighter(), troll);
        combat.RunTurn(4);
        Assert.Equal(500, troll.Creature.Life);
        Assert.True(troll.Restrictions.BlocksHealOverTime);

        combat.RunTurn(2);
        Assert.Single(Of(combat, CombatEventType.Healed));
        Assert.True(troll.Creature.Life > 500);
    }

    [Fact]
    public void A_heal_does_not_heal_a_bearer_that_cannot_be_directly_healed()
    {
        var troll = Troll();
        troll.Creature.TakeDamage(500);
        troll.ApplyEffect(Active(Unhealable, 10, Fighter()));
        troll.Creature.SetCombatStrategy([new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.Always)]);

        var combat = Fight(Fighter(), troll);
        combat.RunTurn(6);

        Assert.Equal(0, Of(combat, CombatEventType.Healed).Single().HealedAmount);
        Assert.Equal(500, troll.Creature.Life);
        Assert.False(troll.Restrictions.BlocksHealOverTime);
    }

    [Fact]
    public void Regeneration_goes_on_when_the_aggravated_wound_ends()
    {
        var troll = Troll(TrollRegeneration);
        troll.Creature.TakeDamage(500);
        troll.ApplyEffect(Active(AggravatedWound, 3, Fighter()));

        Fight(Fighter(), troll).RunTurn(6);

        Assert.False(troll.Restrictions.BlocksHealOverTime);
        Assert.Equal(540, troll.Creature.Life);
    }

    [Fact]
    public void Innate_effects_are_not_saved_as_timed_effects_and_come_back_with_the_creature()
    {
        var troll = Troll(TrollRegeneration);
        troll.ApplyEffect(Active(Slow, 5, troll));
        var json = JsonSerializer.Serialize(troll.Creature.Traits);

        var restored = new Combatant(TestObjectMother.CreateCreature("Troll", traits: JsonSerializer.Deserialize<CreatureTraits>(json)));

        Assert.Equal([TrollRegeneration.Id], restored.ActiveEffects.Select(effect => effect.Definition.Id));
        Assert.True(restored.ActiveEffects.Single().IsInnate);
        Assert.Equal(TrollRegeneration.Parts, restored.ActiveEffects.Single().Definition.Parts);
    }

    [Fact]
    public void Traits_of_a_race_and_of_a_kind_add_up_without_repeating_an_innate_effect()
    {
        var race = new CreatureTraits { InnateEffects = [Slow], DamageReactions = [new DamageTakenReaction(DamageType.Fire, 50)] };
        var kind = new CreatureTraits { InnateEffects = [Slow, Regeneration], DamageReactions = [new DamageTakenReaction(DamageType.Fire, 25)] };

        var combined = CreatureTraits.Combine(race, kind);

        Assert.Equal([SlowId, RegenerationId], combined.InnateEffects.Select(effect => effect.Id));
        Assert.Equal(75, 100 * (combined.DamageReactions.DamageTakenMultiplier(DamageType.Fire) - 1), precision: 3);
    }

    [Fact]
    public void Damage_on_attack_and_damage_over_time_need_a_damage_type_in_the_catalog_file()
    {
        var withoutType = """{"kind":"DamageOverTime","mode":"Fixed","amount":5,"intervalSeconds":2}""";

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<EffectPart>(withoutType));
    }

    [Fact]
    public void Aggravated_wound_stops_the_passive_life_recovery_of_a_hero_in_combat()
    {
        var application = ApplicationInCombat();
        var combat = application.ActiveCombats.Values.Single();
        var hero = combat.Heroes[0];
        combat.Monsters[0].ApplyEffect(Active(Stun, 1000, hero));
        hero.Creature.TakeDamage(10);
        var injured = hero.Creature.Life;

        application.Update(10);
        Assert.Equal(injured + 1, hero.Creature.Life);

        hero.ApplyEffect(Active(AggravatedWound, 100, combat.Monsters[0]));
        application.Update(30);
        Assert.Equal(injured + 1, hero.Creature.Life);
    }

    private static Combatant Fighter() => QuietFighter("Hero");
}
