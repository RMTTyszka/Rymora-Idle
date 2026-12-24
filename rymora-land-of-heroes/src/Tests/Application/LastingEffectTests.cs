using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Application;

/// <summary>The effects a hero carries beyond combat act outside combat as they act in a fight (Ramiro, 2026-12-24).</summary>
public sealed class LastingEffectTests
{
    private static readonly EffectDefinition Burn = new("burn", "Burn", 10,
        [new DamageOverTimePart(OverTimeMode.Fixed, 5, 2, DamageType.Fire)]);
    private static readonly EffectDefinition Regeneration = new("regeneration", "Regeneration", 10,
        [new HealOverTimePart(OverTimeMode.Fixed, 5, 2)]);
    private static readonly EffectDefinition AggravatedWound = new("wound", "Aggravated Wound", 10,
        [new RestrictionPart(CannotHealOverTime: true)]);

    [Fact]
    public void Damage_over_time_ticks_in_play_time_with_its_interval_and_amount()
    {
        var (application, hero) = Scenario();
        var life = hero.Life;
        hero.LastingEffects.Add(Burn, 60);

        application.Update(1);
        Assert.Equal(life, hero.Life, 3);

        application.Update(3);
        Assert.Equal(life - 10, hero.Life, 3);
    }

    [Fact]
    public void Damage_over_time_counts_the_weakness_to_its_type()
    {
        var (application, hero) = Scenario(new CreatureTraits { DamageReactions = [new DamageTakenReaction(DamageType.Fire, 100)] });
        var life = hero.Life;
        hero.LastingEffects.Add(Burn, 60);

        application.Update(2);

        Assert.Equal(life - 10, hero.Life, 3);
    }

    [Fact]
    public void Damage_of_a_type_the_hero_answers_with_an_effect_gives_that_effect()
    {
        var (application, hero) = Scenario(new CreatureTraits { DamageReactions = [new ApplyEffectReaction(DamageType.Fire, AggravatedWound)] });
        hero.LastingEffects.Add(Burn, 60);

        application.Update(2);

        Assert.Equal(AggravatedWound.MinimumDuration, hero.LastingEffects.All.Single(effect => effect.EffectId == AggravatedWound.Id).RemainingSeconds, 3);
    }

    [Fact]
    public void Healing_over_time_ticks_in_play_time_and_never_passes_the_maximum_life()
    {
        var (application, hero) = Scenario();
        hero.TakeDamage(12);
        hero.LastingEffects.Add(Regeneration, 60);

        application.Update(2);
        Assert.Equal(hero.MaxLife - 7, hero.Life, 3);

        application.Update(4);
        Assert.Equal(hero.MaxLife, hero.Life, 3);
    }

    [Fact]
    public void Cant_heal_over_time_stops_healing_over_time_and_passive_life_recovery()
    {
        var (application, hero) = Scenario();
        hero.TakeDamage(30);
        var life = hero.Life;
        hero.LastingEffects.Add(Regeneration, 60);
        hero.LastingEffects.Add(AggravatedWound, 60);

        application.Update(30);

        Assert.Equal(life, hero.Life, 3);
    }

    [Fact]
    public void A_hero_killed_by_damage_over_time_dies_and_the_history_says_so()
    {
        var (application, hero) = Scenario();
        hero.TakeDamage(hero.Life - 1);
        hero.LastingEffects.Add(Burn, 60);

        application.Update(2);

        Assert.False(hero.IsAlive);
        var death = Assert.Single(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.HeroKilledByEffect);
        Assert.Equal(Burn.Name, death.Subject);
    }

    [Fact]
    public void A_save_keeps_how_long_each_effect_has_lasted()
    {
        var (application, hero) = Scenario();
        hero.LastingEffects.Add(Burn, 60);
        application.Update(3);

        var restored = SaveRestorer.Restore(application.CreateSaveData(DateTimeOffset.UnixEpoch), application.World, application.Config,
            TestObjectMother.CreateMonster, effects: new EffectCatalog([Burn]));

        Assert.Equal(new LastingEffect(Burn, 57, 3), restored.Parties.Get("party").Members[0].LastingEffects.All.Single());
    }

    private static (GameApplication Application, Creature Hero) Scenario(CreatureTraits? traits = null)
    {
        var hero = TestObjectMother.CreateCreature("Hero", traits: traits);
        var party = new Core.Party.Party("party", new Core.Common.TilePosition(0, 0));
        party.AddMember(hero);
        var application = new GameApplication(TestObjectMother.CreateWorld(new SequenceRandomSource()), [party],
            TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster, effects: new EffectCatalog([Burn, Regeneration, AggravatedWound]));
        return (application, hero);
    }
}
