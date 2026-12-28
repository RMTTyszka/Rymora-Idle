using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Discovery;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class BestiaryTests
{
    private const int Roll = 60;
    private static readonly GameConfig Config = TestObjectMother.CreateGameConfig();
    private static readonly CreatureTemplate Goblin = new("Goblin", default);
    private static readonly EncounterTemplate Patrol = new("patrol", "Patrol", [Goblin, Goblin]);
    private static readonly EncounterTemplate Solo = new("solo", "Lone", [Goblin]);

    [Fact]
    public void Every_living_hero_tests_Lore_once_for_each_monster_killed_and_the_margins_add_up()
    {
        var (application, party) = CreateApplication(Roll);
        var sharp = AddHero(party, "Aria", extraLore: 20);
        var plain = AddHero(party, "Bram");
        application.StartCombat(party.Id, Patrol);

        application.Update(1);

        Assert.Equal(2 * (Margin(sharp) + Margin(plain)), application.Bestiary.GetProgress("Goblin"));
        Assert.True(Margin(sharp) > Margin(plain));
    }

    [Fact]
    public void A_dead_hero_does_not_test()
    {
        var (application, party) = CreateApplication(Roll);
        var alive = AddHero(party, "Aria");
        var fallen = AddHero(party, "Bram");
        application.StartCombat(party.Id, Solo);
        fallen.TakeDamage(fallen.Life);

        application.Update(1);

        Assert.Equal(Margin(alive), application.Bestiary.GetProgress("Goblin"));
    }

    [Fact]
    public void The_tamed_animal_does_not_test()
    {
        var (application, party) = CreateApplication(Roll);
        var hero = AddHero(party, "Aria");
        hero.SetCompanion(new TamedAnimal(TestObjectMother.CreateCreature("Wolf"), TerrainType.Plain));
        application.StartCombat(party.Id, Solo);

        application.Update(1);

        Assert.Equal(Margin(hero), application.Bestiary.GetProgress("Goblin"));
    }

    [Fact]
    public void A_failed_test_adds_nothing_but_the_monster_is_registered()
    {
        var (application, party) = CreateApplication(roll: 10);
        AddHero(party, "Aria", extraLore: -55);
        application.StartCombat(party.Id, Solo);

        application.Update(1);

        var entry = Assert.Single(application.Bestiary.Entries);
        Assert.Equal(new BestiaryEntry("Goblin", "Goblin", 0), entry);
    }

    [Theory]
    [InlineData(149, false, false, false, false)]
    [InlineData(150, true, false, false, false)]
    [InlineData(300, true, true, false, false)]
    [InlineData(500, true, true, true, false)]
    [InlineData(800, true, true, true, true)]
    [InlineData(5000, true, true, true, true)]
    public void Each_tier_is_revealed_once_the_progress_reaches_its_threshold(int progress, bool attributes, bool skills, bool weaknesses, bool everything)
    {
        var bestiary = RestoreWith(new BestiaryEntry("goblin", "Goblin", progress)).Bestiary;
        var config = BestiaryConfig.Default;

        Assert.Equal(attributes, bestiary.IsRevealed("goblin", BestiaryTier.Attributes, config));
        Assert.Equal(skills, bestiary.IsRevealed("goblin", BestiaryTier.Skills, config));
        Assert.Equal(weaknesses, bestiary.IsRevealed("goblin", BestiaryTier.Weaknesses, config));
        Assert.Equal(everything, bestiary.IsRevealed("goblin", BestiaryTier.Everything, config));
    }

    [Fact]
    public void Progress_is_kept_per_monster_and_survives_a_save()
    {
        var (application, party) = CreateApplication(Roll);
        var hero = AddHero(party, "Aria");
        application.StartCombat(party.Id, Solo);
        application.Update(1);

        var saved = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch)))!;
        var restored = SaveRestorer.Restore(saved with { Bestiary = [.. saved.Bestiary!, new BestiaryEntry("Orc", "Orc", 7)] },
            application.World, application.Config, TestObjectMother.CreateMonster);

        Assert.Equal(Margin(hero), restored.Bestiary.GetProgress("Goblin"));
        Assert.Equal(7, restored.Bestiary.GetProgress("Orc"));
    }

    [Fact]
    public void A_save_with_a_repeated_monster_is_refused()
    {
        var (application, _) = CreateApplication(Roll);
        var saved = application.CreateSaveData(DateTimeOffset.UnixEpoch) with
        {
            Bestiary = [new BestiaryEntry("Goblin", "Goblin", 1), new BestiaryEntry("goblin", "Goblin", 2)]
        };

        Assert.Throws<InvalidOperationException>(() => SaveValidation.Validate(saved));
    }

    /// <summary>What a Lore test on the fixed roll adds against the difficulty of 50 for this hero.</summary>
    private static int Margin(Creature hero)
    {
        var points = hero.Skills[SkillType.Lore].Points + hero.Attributes[AttributeType.Wisdom].Points;
        return (int)MathF.Floor(Config.SkillTests.General.GetTotal(Roll, points) - Config.SkillTests.General.GetDifficulty(BestiaryConfig.TestLevel));
    }

    private static GameApplication RestoreWith(params BestiaryEntry[] entries)
    {
        var (application, _) = CreateApplication(Roll);
        var saved = application.CreateSaveData(DateTimeOffset.UnixEpoch) with { Bestiary = entries };
        return SaveRestorer.Restore(saved, application.World, application.Config, TestObjectMother.CreateMonster);
    }

    private static (GameApplication Application, GameParty Party) CreateApplication(int roll)
    {
        var world = TestObjectMother.CreateWorld(new SequenceRandomSource());
        var party = new GameParty("group", new TilePosition(0, 0));
        var application = new GameApplication(world, [party], TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster,
            new FixedRandomSource(roll), progressionRandomSource: new FixedRandomSource(10_000));
        return (application, party);
    }

    private static Creature AddHero(GameParty party, string name, int extraLore = 0)
    {
        var hero = TestObjectMother.CreateCreature(name);
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Sword", 1, baseDamage: 20);
        hero.Skills[SkillType.Lore].AddPoints(extraLore);
        party.AddMember(hero);
        return hero;
    }
}
