using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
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
        application.StartCombat(party.Id, new EncounterTemplate("encounter", "Encounter", [new CreatureTemplate("Monster", default)]));

        application.Update(10);

        Assert.True(party.IsInCombat);
        Assert.Equal(injuredLife + 1, hero.Life);
    }

    private static GameApplication CreateApplication(bool isSafe, GameConfig? config = null)
    {
        var position = new TilePosition(0, 0);
        var tile = new WorldTile(position, new TerrainData(TerrainType.Plain, true, 100, 1, 0, false, false, false), null, null)
        {
            Place = new PlaceDefinition("place", "Place", position, Level: 1, IsSafe: isSafe)
        };
        var party = new GameParty("party", position);
        party.AddMember(TestObjectMother.CreateCreature("Hero"));
        var application = new GameApplication(new WorldState([tile], new SequenceRandomSource(1)), [party],
            config ?? TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster);
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var savedParty = Assert.Single(save.Parties);
        var savedHero = Assert.Single(savedParty.Members);
        return Restore(application, save with { Parties = [savedParty with { Members = [savedHero with { SpiritPoints = 0 }] }] });
    }

    private static GameApplication Restore(GameApplication application, SaveData save) =>
        SaveRestorer.Restore(JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(save))!, application.World,
            application.Config, TestObjectMother.CreateMonster);
}
