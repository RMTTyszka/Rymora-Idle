using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;

using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Data;

public sealed class InnateBonusSaveTests
{
    private static GameApplication ApplicationWith(Creature hero)
    {
        var party = new GameParty("party-1", new TilePosition(0, 0));
        party.AddMember(hero);
        return new GameApplication(TestObjectMother.CreateWorld(random: new SequenceRandomSource(1)), new[] { party },
            TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster, new SequenceRandomSource(1));
    }

    private static Creature RoundTrip(GameApplication application)
    {
        var json = JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch));
        var restored = SaveRestorer.Restore(JsonSerializer.Deserialize<SaveData>(json)!, application.World, application.Config,
            TestObjectMother.CreateMonster, new SequenceRandomSource(1));
        return restored.Parties.Get("party-1").Members[0];
    }

    [Fact]
    public void The_race_bonuses_of_a_hero_survive_a_save()
    {
        var hero = TestObjectMother.CreateCreature("Ayla", innateBonuses: new Dictionary<PropertyType, float>
        {
            [PropertyType.Protection] = 3, [PropertyType.Evasion] = -2
        });

        var restored = RoundTrip(ApplicationWith(hero));

        Assert.Equal(3, restored.InnateBonus(PropertyType.Protection));
        Assert.Equal(-2, restored.InnateBonus(PropertyType.Evasion));
    }

    [Fact]
    public void A_hero_without_bonuses_writes_none_and_an_older_save_loads_with_none()
    {
        var application = ApplicationWith(TestObjectMother.CreateCreature("Ayla"));

        var saved = application.CreateSaveData(DateTimeOffset.UnixEpoch).Parties.Single().Members.Single();

        Assert.Null(saved.InnateBonuses);
        Assert.Empty(RoundTrip(application).InnateBonuses);
    }
}
