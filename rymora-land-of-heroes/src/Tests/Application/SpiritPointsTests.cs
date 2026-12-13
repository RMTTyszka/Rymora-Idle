using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class SpiritPointsTests
{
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

    private static GameApplication CreateApplication(bool isSafe)
    {
        var position = new TilePosition(0, 0);
        var tile = new WorldTile(position, new TerrainData(TerrainType.Plain, true, 100, 1, 0, false, false, false), null, null)
        {
            Place = new PlaceDefinition("place", "Place", position, IsSafe: isSafe)
        };
        var party = new GameParty("party", position);
        party.AddMember(TestObjectMother.CreateCreature("Hero"));
        var application = new GameApplication(new WorldState([tile], new SequenceRandomSource(1)), [party],
            TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster);
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var savedParty = Assert.Single(save.Parties);
        var savedHero = Assert.Single(savedParty.Members);
        return Restore(application, save with { Parties = [savedParty with { Members = [savedHero with { SpiritPoints = 0 }] }] });
    }

    private static GameApplication Restore(GameApplication application, SaveData save) =>
        SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster);
}
