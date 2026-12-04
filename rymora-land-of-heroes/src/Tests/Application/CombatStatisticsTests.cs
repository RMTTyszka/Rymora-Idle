using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class CombatStatisticsTests
{
    private static readonly CreatureTemplate Goblin = new("Goblin", default);
    private static readonly EncounterTemplate Patrol = new("patrol", "Patrulha", [Goblin, Goblin]);
    private static readonly EncounterTemplate Solo = new("solo", "Solitário", [Goblin]);

    [Fact]
    public void Counts_survive_loading_during_combat_and_retreat_keeps_the_encounter()
    {
        var world = TestObjectMother.CreateWorld(new SequenceRandomSource());
        var party = new GameParty("group", new TilePosition(0, 0));
        var hero = TestObjectMother.CreateCreature("Herói");
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Sword", 1, baseDamage: 20);
        party.AddMember(hero);
        var app = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster);

        app.StartCombat(party.Id, Patrol);
        app.Update(1);
        var saved = JsonSerializer.Deserialize<SaveData>(SaveJson(app))!;
        var restored = SaveRestorer.Restore(saved, world, app.Config, TestObjectMother.CreateMonster);
        Assert.Equal(1, Counts(restored, "EncountersFaced")["patrol"]);
        Assert.Equal(1, Counts(restored, "MonstersKilled")["Goblin"]);

        restored.Update(1);
        Assert.Equal(2, Counts(restored, "MonstersKilled")["Goblin"]);
        restored.StartCombat(party.Id, Solo);
        restored.StopActivity(party.Id);
        restored.StartCombat(party.Id, Patrol);
        restored.StopActivity(party.Id);

        Assert.Equal(1, Counts(restored, "EncountersFaced")["solo"]);
        Assert.Equal(2, Counts(restored, "EncountersFaced")["patrol"]);
        Assert.Equal(2, Counts(restored, "MonstersKilled")["Goblin"]);
    }

    private static string SaveJson(GameApplication app) => JsonSerializer.Serialize(app.CreateSaveData(DateTimeOffset.UnixEpoch));

    private static Dictionary<string, long> Counts(GameApplication app, string category)
    {
        using var json = JsonDocument.Parse(SaveJson(app));
        Assert.True(json.RootElement.TryGetProperty("CombatStatistics", out var statistics), "The save must contain combat statistics.");
        return statistics.GetProperty(category).EnumerateArray()
            .ToDictionary(entry => entry.GetProperty("Id").GetString()!, entry => entry.GetProperty("Count").GetInt64());
    }
}
