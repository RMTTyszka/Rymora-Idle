using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class RecoveryTests
{
    [Fact]
    public void Passive_spirit_recovery_uses_the_global_amount_and_interval()
    {
        var config = TestObjectMother.CreateGameConfig() with
        {
            Recovery = RecoveryConfig.Default with { PassiveSpirit = new RecoveryCycle(3, 2.5f) }
        };
        var application = CreateApplication(isSafe: false, config);

        application.Update(7.5f);

        Assert.Equal(9, application.Parties.Get("party").Leader!.SpiritPoints);
    }

    [Fact]
    public void A_saved_rest_uses_the_new_global_interval_after_loading()
    {
        var application = CreateApplication(isSafe: true);
        application.StartRestingActivity("party");
        application.Update(1);
        var config = application.Config with
        {
            Recovery = RecoveryConfig.Default with { RestSpirit = new RecoveryCycle(4, 2) }
        };
        var restored = SaveRestorer.Restore(application.CreateSaveData(DateTimeOffset.UnixEpoch), application.World,
            config, TestObjectMother.CreateMonster);

        restored.Update(1);

        Assert.Equal(4, restored.Parties.Get("party").Leader!.SpiritPoints);
    }

    [Fact]
    public void Passive_recovery_ticks_every_ten_seconds_and_retains_elapsed_time_in_the_save()
    {
        var application = CreateApplication(isSafe: false);
        application.Update(9.5f);
        Assert.Equal(0, application.Parties.Get("party").Leader!.SpiritPoints);

        application = Restore(application, application.CreateSaveData(DateTimeOffset.UnixEpoch));
        application.Update(0.5f);
        Assert.Equal(1, application.Parties.Get("party").Leader!.SpiritPoints);
        application.Update(25);
        Assert.Equal(3, application.Parties.Get("party").Leader!.SpiritPoints);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 20)]
    public void Resting_is_only_available_in_safe_places_and_recovers_ten_per_five_seconds(bool isSafe, int expected)
    {
        var application = CreateApplication(isSafe);
        Assert.Equal(isSafe, application.StartRestingActivity("party"));

        application.Update(4.5f);
        Assert.Equal(0, application.Parties.Get("party").Leader!.SpiritPoints);
        application = Restore(application, application.CreateSaveData(DateTimeOffset.UnixEpoch));
        application.Update(6);
        Assert.Equal(expected, application.Parties.Get("party").Leader!.SpiritPoints);
    }

    [Fact]
    public void Passive_life_recovery_restores_one_per_ten_seconds_and_preserves_partial_progress()
    {
        var application = CreateApplication(isSafe: false);
        var hero = application.Parties.Get("party").Leader!;
        hero.TakeDamage(10);
        var injuredLife = hero.Life;

        application.Update(9.5f);
        Assert.Equal(injuredLife, hero.Life);

        application = Restore(application, application.CreateSaveData(DateTimeOffset.UnixEpoch));
        hero = application.Parties.Get("party").Leader!;
        application.Update(0.5f);
        Assert.Equal(injuredLife + 1, hero.Life);
        application.Update(25);
        Assert.Equal(injuredLife + 3, hero.Life);
    }

    [Fact]
    public void Rest_recovers_life_every_ten_seconds_and_spirit_points_every_five_seconds()
    {
        var application = CreateApplication(isSafe: true);
        var hero = application.Parties.Get("party").Leader!;
        hero.TakeDamage(30);
        var injuredLife = hero.Life;
        Assert.True(application.StartRestingActivity("party"));

        application.Update(5);
        Assert.Equal(injuredLife, hero.Life);
        Assert.Equal(10, hero.SpiritPoints);
        application.Update(4.5f);

        application = Restore(application, application.CreateSaveData(DateTimeOffset.UnixEpoch));
        hero = application.Parties.Get("party").Leader!;
        application.Update(0.5f);
        Assert.Equal(injuredLife + 10, hero.Life);
        Assert.Equal(20, hero.SpiritPoints);
    }

    [Fact]
    public void Rest_is_healing_over_time_so_cant_heal_over_time_stops_its_life_but_not_its_spirit_points()
    {
        var application = CreateApplication(isSafe: true);
        var hero = application.Parties.Get("party").Leader!;
        hero.TakeDamage(30);
        var injuredLife = hero.Life;
        hero.LastingEffects.Add(new EffectDefinition("wound", "Aggravated Wound", 10, [new RestrictionPart(CannotHealOverTime: true)]), 60);
        Assert.True(application.StartRestingActivity("party"));

        application.Update(10);

        Assert.Equal(injuredLife, hero.Life);
        Assert.Equal(20, hero.SpiritPoints);
    }

    [Fact]
    public void Rest_caps_recovery_at_maximum_life_and_does_not_revive_fallen_heroes()
    {
        var application = CreateApplication(isSafe: true);
        var party = application.Parties.Get("party");
        var hero = party.Leader!;
        var fallen = TestObjectMother.CreateCreature("Fallen");
        party.AddMember(fallen);
        hero.TakeDamage(3);
        fallen.TakeDamage(fallen.Life);
        Assert.True(application.StartRestingActivity(party.Id));

        application.Update(10);

        Assert.Equal(hero.MaxLife, hero.Life);
        Assert.Equal(0, fallen.Life);
    }

    [Fact]
    public void Living_heroes_recover_life_passively_during_combat()
    {
        var application = CreateApplication(isSafe: false);
        var party = application.Parties.Get("party");
        var hero = party.Leader!;
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow sword", 100);
        hero.Properties[PropertyType.Evasion].AddPoints(1000);
        hero.TakeDamage(20);
        var injuredLife = hero.Life;
        application.StartCombat(party.Id, new EncounterTemplate("encounter", "Encounter", [new CreatureTemplate("Monster")]));

        application.Update(10);

        Assert.True(party.IsInCombat);
        Assert.Equal(injuredLife + 1, hero.Life);
    }

    [Fact]
    public void Each_life_regen_point_speeds_up_the_passive_life_cycle_by_two_percent()
    {
        var application = CreateApplication(isSafe: false, leader: HeroWith(PropertyType.LifeRegen, 50));
        var hero = application.Parties.Get("party").Leader!;
        hero.TakeDamage(10);
        var injuredLife = hero.Life;

        application.Update(4.5f);
        Assert.Equal(injuredLife, hero.Life);

        application.Update(0.5f);
        Assert.Equal(injuredLife + 1, hero.Life);
    }

    [Fact]
    public void Each_spirit_points_regen_point_speeds_up_the_passive_spirit_cycle_by_two_percent()
    {
        var application = CreateApplication(isSafe: false, leader: HeroWith(PropertyType.SpiritPointsRegen, 50));
        var hero = application.Parties.Get("party").Leader!;

        application.Update(4.5f);
        Assert.Equal(0, hero.SpiritPoints);

        application.Update(0.5f);
        Assert.Equal(1, hero.SpiritPoints);
    }

    [Fact]
    public void The_two_regen_properties_do_not_speed_up_each_others_cycle()
    {
        var application = CreateApplication(isSafe: false, leader: HeroWith(PropertyType.LifeRegen, 50));
        var hero = application.Parties.Get("party").Leader!;

        application.Update(5);

        Assert.Equal(0, hero.SpiritPoints);
    }

    [Fact]
    public void Negative_regen_points_slow_the_cycle_down_but_never_below_one_percent_of_its_speed()
    {
        var application = CreateApplication(isSafe: false, leader: HeroWith(PropertyType.SpiritPointsRegen, -10_000));
        var hero = application.Parties.Get("party").Leader!;

        application.Update(990);
        Assert.Equal(0, hero.SpiritPoints);

        application.Update(11);
        Assert.Equal(1, hero.SpiritPoints);
    }

    [Fact]
    public void Regen_points_follow_the_configured_percent_per_point()
    {
        var config = TestObjectMother.CreateGameConfig() with
        {
            Recovery = RecoveryConfig.Default with { SpiritPointsRegen = new RegenSpeedConfig(PercentPerPoint: 10) }
        };
        var application = CreateApplication(isSafe: false, config, HeroWith(PropertyType.SpiritPointsRegen, 10));
        var hero = application.Parties.Get("party").Leader!;

        application.Update(5);

        Assert.Equal(1, hero.SpiritPoints);
    }

    [Fact]
    public void Regen_points_speed_up_the_rest_recovery_as_they_speed_up_the_passive_one()
    {
        var application = CreateApplication(isSafe: true,
            leader: TestObjectMother.CreateCreature("Hero", innateBonuses: new Dictionary<PropertyType, float>
            {
                [PropertyType.LifeRegen] = 50, [PropertyType.SpiritPointsRegen] = 50
            }));
        var hero = application.Parties.Get("party").Leader!;
        hero.TakeDamage(30);
        var injuredLife = hero.Life;
        Assert.True(application.StartRestingActivity("party"));

        application.Update(2.5f);
        Assert.Equal(10, hero.SpiritPoints);
        Assert.Equal(injuredLife, hero.Life);

        application.Update(2.5f);
        Assert.Equal(20, hero.SpiritPoints);
        Assert.Equal(injuredLife + 10, hero.Life);
    }

    [Fact]
    public void An_effect_with_regen_points_speeds_up_the_passive_recovery_in_combat()
    {
        var (application, combat) = ApplicationInCombatWithInjuredHero();
        var hero = Assert.Single(combat.Heroes);
        hero.ApplyEffect(Active(PropertyEffect("vigor", PropertyType.LifeRegen, 50), 100, hero));
        var injuredLife = hero.Creature.Life;

        application.Update(5);

        Assert.Equal(injuredLife + 1, hero.Creature.Life);
    }

    [Fact]
    public void Monsters_recover_life_and_spirit_points_passively_during_combat()
    {
        var (application, combat) = ApplicationInCombatWithInjuredHero();
        var monster = Assert.Single(combat.Monsters).Creature;
        var injuredLife = monster.Life;
        var spentSpirit = monster.SpiritPoints;

        application.Update(10);

        Assert.Equal(injuredLife + 1, monster.Life);
        Assert.Equal(spentSpirit + 1, monster.SpiritPoints);
    }

    [Fact]
    public void Regen_points_speed_up_the_passive_recovery_of_monsters()
    {
        var (application, combat) = ApplicationInCombatWithInjuredHero(monsterBonuses: new Dictionary<PropertyType, float>
        {
            [PropertyType.LifeRegen] = 50, [PropertyType.SpiritPointsRegen] = 100
        });
        var monster = Assert.Single(combat.Monsters).Creature;
        var injuredLife = monster.Life;
        var spentSpirit = monster.SpiritPoints;

        application.Update(10);

        Assert.Equal(injuredLife + 2, monster.Life);
        Assert.Equal(spentSpirit + 3, monster.SpiritPoints);
    }

    [Fact]
    public void An_aggravated_wound_stops_the_passive_life_recovery_of_a_monster_but_not_its_spirit_points()
    {
        var (application, combat) = ApplicationInCombatWithInjuredHero();
        var monsterCombatant = Assert.Single(combat.Monsters);
        monsterCombatant.ApplyEffect(Active(AggravatedWound, 100, monsterCombatant));
        var injuredLife = monsterCombatant.Creature.Life;
        var spentSpirit = monsterCombatant.Creature.SpiritPoints;

        application.Update(10);

        Assert.Equal(injuredLife, monsterCombatant.Creature.Life);
        Assert.Equal(spentSpirit + 1, monsterCombatant.Creature.SpiritPoints);
    }

    [Fact]
    public void A_save_from_before_the_regen_properties_loads_with_no_regen_points()
    {
        var application = CreateApplication(isSafe: false);
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var party = Assert.Single(save.Parties);
        var hero = Assert.Single(party.Members);
        var oldProperties = hero.Properties
            .Where(pair => pair.Key is not (nameof(PropertyType.LifeRegen) or nameof(PropertyType.SpiritPointsRegen)))
            .ToDictionary();
        Assert.True(oldProperties.Count < hero.Properties.Count);

        var restored = Restore(application, save with { Parties = [party with { Members = [hero with { Properties = oldProperties }] }] });

        var leader = restored.Parties.Get("party").Leader!;
        Assert.Equal(0, leader.PropertyWithoutEffects(PropertyType.LifeRegen));
        Assert.Equal(0, leader.PropertyWithoutEffects(PropertyType.SpiritPointsRegen));
    }

    [Theory]
    [InlineData(2, 50, 1)]
    [InlineData(2, -12, -0.24f)]
    [InlineData(2, -1000, -0.99f)]
    [InlineData(5, 4, 0.2f)]
    public void Regen_speed_counts_the_percent_per_point_with_a_floor_of_minus_ninety_nine_percent(float percentPerPoint, float points, float expected)
    {
        Assert.Equal(expected, new RegenSpeedConfig(percentPerPoint).BonusOf(points), precision: 4);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(2, true)]
    [InlineData(-1, false)]
    [InlineData(float.NaN, false)]
    public void Regen_speed_percent_must_be_finite_and_not_negative(float percentPerPoint, bool valid)
    {
        Assert.Equal(valid, new RegenSpeedConfig(percentPerPoint).IsValid());
    }

    /// <summary>A monster that has lost 20 life, has no Spirit Points left and cannot be hit.</summary>
    private static Creature DrainedMonster(string name, IReadOnlyDictionary<PropertyType, float>? bonuses)
    {
        var lifeConfig = new LifeConfig(1000, 100);
        var healthy = TestObjectMother.CreateCreature(name, lifeConfig);
        healthy.Properties[PropertyType.Evasion].AddPoints(1000);
        return Creature.Restore(name, healthy.Attributes, healthy.Skills, healthy.Properties, healthy.Equipment,
            life: healthy.MaxLife - 20, lifeConfig, spiritPoints: 0, innateBonuses: bonuses);
    }

    private static (GameApplication Application, CombatInstance Combat) ApplicationInCombatWithInjuredHero(
        IReadOnlyDictionary<PropertyType, float>? monsterBonuses = null)
    {
        var hero = TestObjectMother.CreateCreature("Hero");
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow sword", 100);
        hero.Properties[PropertyType.Evasion].AddPoints(1000);
        hero.TakeDamage(20);
        var application = CreateApplication(isSafe: false, leader: hero,
            monsterFactory: (template, _) => DrainedMonster(template.CreatureName, monsterBonuses));
        var party = application.Parties.Get("party");
        var combat = application.StartCombat(party.Id,
            new EncounterTemplate("encounter", "Encounter", [new CreatureTemplate("Monster")]));
        return (application, combat);
    }

    private static GameApplication CreateApplication(bool isSafe, GameConfig? config = null, Creature? leader = null,
        Func<CreatureTemplate, int, Creature>? monsterFactory = null)
    {
        var position = new TilePosition(0, 0);
        var tile = new WorldTile(position, new TerrainData(TerrainType.Plain, true, 100, 1, 0, false, false, false), null,
            new ZoneData("zone", "Zone", 1, 0))
        {
            Place = new PlaceDefinition("place", "Place", position, IsSafe: isSafe)
        };
        var party = new GameParty("party", position);
        party.AddMember(leader ?? TestObjectMother.CreateCreature("Hero"));
        var application = new GameApplication(new WorldState([tile], new SequenceRandomSource(1)), [party],
            config ?? TestObjectMother.CreateGameConfig(), monsterFactory ?? TestObjectMother.CreateMonster);
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var savedParty = Assert.Single(save.Parties);
        var savedHero = Assert.Single(savedParty.Members);
        return Restore(application, save with { Parties = [savedParty with { Members = [savedHero with { SpiritPoints = 0 }] }] },
            monsterFactory);
    }

    private static Creature HeroWith(PropertyType property, float points) =>
        TestObjectMother.CreateCreature("Hero", innateBonuses: new Dictionary<PropertyType, float> { [property] = points });

    private static GameApplication Restore(GameApplication application, SaveData save,
        Func<CreatureTemplate, int, Creature>? monsterFactory = null) =>
        SaveRestorer.Restore(JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(save))!, application.World,
            application.Config, monsterFactory ?? TestObjectMother.CreateMonster);
}
