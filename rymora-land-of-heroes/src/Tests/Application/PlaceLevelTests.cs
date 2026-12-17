using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Loot;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class PlaceLevelTests
{
    private const int HazardLevel = 3;
    private const int NoProgressionRoll = 10_000;

    /// <summary>A roll of 1 draws the smallest count of the default weights.</summary>
    private const int VictoriesBeforeBoss = 4;

    private static readonly TilePosition Origin = new(0, 0);
    private static readonly ItemTemplate Trophy = new("trophy-id", "Trophy", 1, 0.1f, ItemUses.Sellable);
    private static readonly EncounterTemplate Goblin = Encounter("goblin", "Goblin");
    private static readonly EncounterTemplate Chief = Encounter("chief", "Goblin Chief");
    private static readonly EncounterTemplate Wolf = Encounter("wolf", "Wolf");
    private static readonly EncounterTemplate Alpha = Encounter("alpha", "Alpha Wolf");

    [Fact]
    public void The_boss_replaces_the_encounter_after_the_drawn_count_of_victories()
    {
        var (application, party, _) = CreateApplication(
            new PlaceLevel([Goblin], boss: Chief, loot: [new ItemDrop(Trophy, 100, 2)]),
            new PlaceLevel([Wolf], boss: Alpha));
        Assert.True(application.StartExplorationActivity(party.Id));

        for (var victory = 0; victory < VictoriesBeforeBoss; victory++)
        {
            Assert.Equal(Goblin.Name, WinNextFight(application, party));
        }

        Assert.Equal(1, application.GetExplorationLevel(party.Id));
        Assert.Equal(Chief.Name, WinNextFight(application, party));
        Assert.Contains(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.BossAppeared && entry.Subject == Chief.Name);
        Assert.Equal(2, party.Leader!.Inventory.GetQuantity(Trophy.Id, Trophy.Level));
        Assert.Equal(2, application.GetExplorationLevel(party.Id));
        Assert.Contains(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.PlaceLevelReached && entry.Level == 2);
        Assert.Equal(Wolf.Name, WinNextFight(application, party));
    }

    [Fact]
    public void Beating_the_last_boss_keeps_the_level_and_starts_counting_again()
    {
        var (application, party, _) = CreateApplication(new PlaceLevel([Goblin], boss: Chief, loot: [new ItemDrop(Trophy, 100)]));
        Assert.True(application.StartExplorationActivity(party.Id));

        for (var round = 0; round < 2; round++)
        {
            for (var victory = 0; victory < VictoriesBeforeBoss; victory++)
            {
                Assert.Equal(Goblin.Name, WinNextFight(application, party));
            }

            Assert.Equal(Chief.Name, WinNextFight(application, party));
            Assert.Equal(1, application.GetExplorationLevel(party.Id));
        }

        Assert.Equal(2, party.Leader!.Inventory.GetQuantity(Trophy.Id, Trophy.Level));
        Assert.DoesNotContain(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.PlaceLevelReached);
    }

    [Fact]
    public void Monsters_of_a_level_add_its_modifier_to_the_place_level()
    {
        var (application, party, monsterLevels) = CreateApplication(new PlaceLevel([Goblin], levelModifier: 2));
        Assert.True(application.StartExplorationActivity(party.Id));

        WinNextFight(application, party);

        Assert.Equal(HazardLevel + 2, Assert.Single(monsterLevels));
    }

    [Fact]
    public void Stopping_the_exploration_starts_the_next_one_at_the_first_level_with_no_victories()
    {
        var (application, party, _) = CreateApplication(new PlaceLevel([Goblin], boss: Chief), new PlaceLevel([Wolf], boss: Alpha));
        Assert.True(application.StartExplorationActivity(party.Id));
        for (var victory = 0; victory <= VictoriesBeforeBoss; victory++)
        {
            WinNextFight(application, party);
        }
        Assert.Equal(2, application.GetExplorationLevel(party.Id));

        application.StopActivity(party.Id);
        Assert.True(application.StartExplorationActivity(party.Id));
        application.Update(0.1f);

        Assert.Equal(1, application.GetExplorationLevel(party.Id));
        for (var victory = 0; victory < VictoriesBeforeBoss; victory++)
        {
            Assert.Equal(Goblin.Name, WinNextFight(application, party));
        }
    }

    [Fact]
    public void A_saved_exploration_keeps_its_level_and_countdown()
    {
        var (application, party, _) = CreateApplication(new PlaceLevel([Goblin], boss: Chief), new PlaceLevel([Wolf], boss: Alpha));
        Assert.True(application.StartExplorationActivity(party.Id));
        for (var victory = 0; victory <= VictoriesBeforeBoss + 1; victory++)
        {
            WinNextFight(application, party);
        }

        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster);
        var progress = restored.Parties.Get(party.Id).ActionQueue.Current!.Exploration!;

        Assert.Equal(2, restored.GetExplorationLevel(party.Id));
        Assert.Equal(1, progress.Victories);
        Assert.Equal(VictoriesBeforeBoss, progress.VictoriesBeforeBoss);
    }

    [Fact]
    public void A_place_without_a_boss_or_more_levels_shows_no_level()
    {
        var (application, party, _) = CreateApplication(new PlaceLevel([Goblin]));
        Assert.True(application.StartExplorationActivity(party.Id));
        application.Update(0.1f);

        Assert.Null(application.GetExplorationLevel(party.Id));
    }

    private static EncounterTemplate Encounter(string id, string name) =>
        new(id, name, [new CreatureTemplate("Goblin", new SpriteReference("goblin"))]);

    /// <summary>Explores until a fight starts and wins it, returning the name of the encounter fought.</summary>
    private static string WinNextFight(GameApplication application, GameParty party)
    {
        for (var second = 0; second < 30 && !application.ActiveCombats.ContainsKey(party.Id); second++)
        {
            application.Update(1);
        }

        var combat = application.ActiveCombats[party.Id];
        var encounter = application.ActivityHistory.Entries.Last(entry => entry.Kind == ActivityEventKind.CombatStarted).Subject!;
        for (var second = 0; second < 60 && application.ActiveCombats.ContainsKey(party.Id); second++)
        {
            application.Update(1);
        }

        Assert.Equal(CombatState.HeroesVictory, combat.State);
        party.Leader!.Heal(party.Leader.MaxLife);
        return encounter;
    }

    private static (GameApplication Application, GameParty Party, List<int> MonsterLevels) CreateApplication(params PlaceLevel[] levels)
    {
        var source = TestObjectMother.CreateWorld(new SequenceRandomSource());
        var place = new PlaceDefinition("den", "Den", Origin, levels, IsStart: true);
        var world = new WorldState(source.Tiles.Select(tile => tile.Position == Origin
            ? tile with { Region = null, TerrainEncounters = [], Zone = tile.Zone! with { Level = HazardLevel }, Place = place }
            : tile), new FixedRandomSource(1));
        var party = new GameParty("party", Origin);
        var hero = TestObjectMother.CreateCreature("Hero");
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Greatsword", attackSpeed: 1, baseDamage: 100);
        party.AddMember(hero);
        var monsterLevels = new List<int>();
        var application = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(encounterProbability: 100),
            (template, level) =>
            {
                monsterLevels.Add(level);
                return TestObjectMother.CreateMonster(template);
            },
            randomSource: new FixedRandomSource(1), progressionRandomSource: new FixedRandomSource(NoProgressionRoll),
            initiativeRandomSource: new FixedRandomSource(1), items: new ItemCatalog([Trophy]));
        return (application, party, monsterLevels);
    }
}
