using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.Training;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class HeroTrainingTests
{
    private const string MasterId = "master-1";
    private static readonly TilePosition Origin = new(0, 0);
    private static readonly CombatValueCatalog Values = new(CombatStrategyConfig.Default.LifePercents, []);
    private static readonly TechniqueDefinition AlwaysTechnique =
        new("always", TechniqueKind.Condition, Price: 30, TrainingSeconds: 10, Condition: CombatRuleCondition.Always);
    private static readonly TechniqueDefinition HealTechnique =
        new("heal", TechniqueKind.Power, Price: 80, TrainingSeconds: 20, PowerId: "Heal");
    private static readonly TechniqueDefinition QuarterTechnique =
        new("quarter", TechniqueKind.Value, Price: 500, TrainingSeconds: 5, Value: CombatRuleValue.Life(25));
    private static readonly TrainingConfig TwoTests =
        new(TestsPerTraining: 2, RequiredProgress: 120, ProgressionLevel: 0);
    private const int Pass = 100;
    private const int Fail = 1;

    [Fact]
    public void Hero_pays_up_front_and_learns_the_technique_after_gathering_the_required_progress()
    {
        var (application, party, hero) = CreateApplication(coins: 100, rolls: [Pass, Fail, Pass]);

        Assert.True(application.StartTraining(party.Id, party.Leader!.Id, MasterId, AlwaysTechnique.Id));
        Assert.Equal(70, party.Coins);
        Assert.True(party.IsTraining);

        application.Update(5);
        Assert.Equal(60, party.ActionQueue.Current!.ExecutedCount);

        application.Update(5);
        Assert.Equal(60, party.ActionQueue.Current!.ExecutedCount);

        application.Update(4);
        Assert.False(hero.Knowledge.KnowsCondition(CombatRuleCondition.Always));

        application.Update(1);

        Assert.True(hero.Knowledge.KnowsCondition(CombatRuleCondition.Always));
        Assert.False(party.IsTraining);
        Assert.Contains(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.TrainingStarted && entry.Coins == 30);
        Assert.Contains(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.TrainingCompleted && entry.Subject == "Master Kaito");
    }

    [Fact]
    public void Only_the_picked_hero_learns_when_the_whole_group_trains()
    {
        var (application, party, leader) = CreateApplication(coins: 100);
        var companion = TestObjectMother.CreateCreature("Bram");
        party.AddMember(companion);

        Assert.True(application.StartTraining(party.Id, companion.Id, MasterId, HealTechnique.Id));
        application.Update(20);

        Assert.True(companion.Knowledge.KnowsPower("Heal"));
        Assert.False(leader.Knowledge.KnowsPower("Heal"));
    }

    [Fact]
    public void Training_reports_why_a_technique_cannot_be_learned()
    {
        var (application, party, hero) = CreateApplication(coins: 100);
        hero.Knowledge.LearnCondition(CombatRuleCondition.Always);

        Assert.Equal(TrainingAvailability.AlreadyKnown, application.GetTrainingAvailability(party.Id, party.Leader!.Id, MasterId, AlwaysTechnique.Id));
        Assert.Equal(TrainingAvailability.NotEnoughCoins, application.GetTrainingAvailability(party.Id, party.Leader!.Id, MasterId, QuarterTechnique.Id));
        Assert.Equal(TrainingAvailability.Unavailable, application.GetTrainingAvailability(party.Id, party.Leader!.Id, MasterId, "missing"));
        Assert.Equal(TrainingAvailability.Unavailable, application.GetTrainingAvailability(party.Id, party.Leader!.Id, "missing", AlwaysTechnique.Id));
        Assert.False(application.StartTraining(party.Id, party.Leader!.Id, MasterId, QuarterTechnique.Id));
        Assert.Equal(100, party.Coins);
    }

    [Fact]
    public void A_hero_outside_the_group_cannot_train()
    {
        var (application, party, hero) = CreateApplication(coins: 100);
        party.AddMember(TestObjectMother.CreateCreature("Bram"));
        party.RemoveMember(hero);

        Assert.Equal(TrainingAvailability.HeroUnavailable, application.GetTrainingAvailability(party.Id, hero.Id, MasterId, AlwaysTechnique.Id));
        Assert.False(application.StartTraining(party.Id, hero.Id, MasterId, AlwaysTechnique.Id));
    }

    [Fact]
    public void Training_cannot_be_stopped_or_replaced_by_another_activity()
    {
        var otherParty = new GameParty("party-2", Origin);
        otherParty.AddMember(TestObjectMother.CreateCreature("Bram"));
        var (application, party, hero) = CreateApplication(coins: 100, otherParties: otherParty);
        application.StartTraining(party.Id, party.Leader!.Id, MasterId, AlwaysTechnique.Id);

        application.StopActivity(party.Id);
        Assert.False(application.StartTravelActivity(party.Id, new TilePosition(1, 0)));
        Assert.False(application.StartExplorationActivity(party.Id));
        Assert.False(application.StartTraining(party.Id, party.Leader!.Id, MasterId, HealTechnique.Id));
        Assert.False(application.MoveHero(party.Id, hero, otherParty.Id));

        Assert.True(party.IsTraining);
        Assert.Equal(70, party.Coins);
    }

    [Fact]
    public void Group_is_safe_from_encounters_while_training()
    {
        var (application, party, _) = CreateApplication(coins: 100, encounterProbability: 100);

        application.StartTraining(party.Id, party.Leader!.Id, MasterId, HealTechnique.Id);
        for (var second = 0; second < 20; second++)
        {
            application.Update(1);
        }

        Assert.False(party.IsInCombat);
        Assert.Empty(application.ActiveCombats);
    }

    [Fact]
    public void Training_in_progress_survives_a_save_and_finishes_after_loading()
    {
        var (application, party, _) = CreateApplication(coins: 100, rolls: [Pass]);
        application.StartTraining(party.Id, party.Leader!.Id, MasterId, AlwaysTechnique.Id);
        application.Update(7);

        var json = JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch));
        var restored = SaveRestorer.Restore(JsonSerializer.Deserialize<SaveData>(json)!, application.World, application.Config,
            TestObjectMother.CreateMonster, new SequenceRandomSource(Pass));
        var restoredParty = restored.Parties.Get(party.Id);
        Assert.True(restoredParty.IsTraining);
        Assert.Equal(60, restoredParty.ActionQueue.Current!.ExecutedCount);

        restored.Update(3);

        Assert.True(restoredParty.Leader!.Knowledge.KnowsCondition(CombatRuleCondition.Always));
        Assert.Equal(70, restoredParty.Coins);
    }

    [Fact]
    public void Each_test_lasts_the_training_time_split_into_its_tests()
    {
        var (application, party, _) = CreateApplication(coins: 100);

        application.StartTraining(party.Id, party.Leader!.Id, MasterId, HealTechnique.Id);

        var lesson = party.ActionQueue.CurrentOrNextRequest!;
        Assert.Equal(10, lesson.TimeToExecute);
        Assert.Equal(TwoTests.RequiredProgress, lesson.LimitCount);
    }

    [Theory]
    [InlineData(40, 0)]
    [InlineData(41, 1)]
    [InlineData(100, 60)]
    public void Each_test_adds_how_far_the_roll_plus_lore_and_wisdom_exceeded_fifty(int roll, int progress)
    {
        var (application, party, _) = CreateApplication(coins: 100, rolls: [roll]);

        application.StartTraining(party.Id, party.Leader!.Id, MasterId, AlwaysTechnique.Id);
        application.Update(5);

        Assert.Equal(progress, party.ActionQueue.Current!.ExecutedCount);
    }

    [Fact]
    public void Higher_lore_raises_the_average_progress_of_each_test()
    {
        var (application, party, hero) = CreateApplication(coins: 100);
        Assert.Equal(18.3f, application.GetTrainingAverageProgress(party.Id, party.Leader!.Id), 3);

        hero.Skills[SkillType.Lore].AddPoints(20);

        Assert.Equal(32.4f, application.GetTrainingAverageProgress(party.Id, party.Leader!.Id), 3);
    }

    [Fact]
    public void Wisdom_raises_the_average_progress_of_each_test()
    {
        var (application, party, hero) = CreateApplication(coins: 100);

        hero.Attributes[AttributeType.Wisdom].AddPoints(20);

        Assert.Equal(32.4f, application.GetTrainingAverageProgress(party.Id, party.Leader!.Id), 3);
    }

    [Fact]
    public void Training_tests_can_raise_lore()
    {
        var config = TwoTests with { ProgressionLevel = 20 };
        var (application, party, hero) = CreateApplication(coins: 100, rolls: [Pass], training: config, progressionRolls: [1, 10_000]);

        application.StartTraining(party.Id, party.Leader!.Id, MasterId, AlwaysTechnique.Id);
        application.Update(5);

        Assert.Equal(6, hero.Skills[SkillType.Lore].Points);
    }

    [Fact]
    public void Failed_training_test_does_not_try_to_raise_lore()
    {
        var config = TwoTests with { ProgressionLevel = 20 };
        var (application, party, hero) = CreateApplication(coins: 100, rolls: [Fail], training: config, progressionRolls: []);

        application.StartTraining(party.Id, party.Leader!.Id, MasterId, AlwaysTechnique.Id);
        application.Update(5);

        Assert.Equal(5, hero.Skills[SkillType.Lore].Points);
    }

    [Fact]
    public void A_hero_outside_the_group_has_no_chance_to_pass_tests()
    {
        var (application, party, hero) = CreateApplication(coins: 100);
        party.AddMember(TestObjectMother.CreateCreature("Bram"));
        party.RemoveMember(hero);

        Assert.Equal(0, application.GetTrainingAverageProgress(party.Id, hero.Id));
    }

    [Fact]
    public void Training_needs_at_least_one_test_and_finite_values()
    {
        Assert.True(TwoTests.IsValid());
        Assert.False((TwoTests with { TestsPerTraining = 0 }).IsValid());
        Assert.False((TwoTests with { RequiredProgress = 0 }).IsValid());
        Assert.False((TwoTests with { ProgressionLevel = float.NaN }).IsValid());
        Assert.False((TwoTests with { ProgressionLevel = -1 }).IsValid());
        var config = TestObjectMother.CreateGameConfig() with { Training = TwoTests with { TestsPerTraining = 0 } };
        Assert.Throws<ArgumentOutOfRangeException>(config.Validate);
    }

    [Fact]
    public void Master_teaching_an_unknown_power_is_rejected()
    {
        var master = new MasterDefinition(MasterId, "Master Kaito", [HealTechnique with { PowerId = "missing" }]);

        Assert.Throws<InvalidOperationException>(() => master.Validate(PowerCatalog.Default, Values));
    }

    [Fact]
    public void Technique_must_describe_exactly_what_it_teaches()
    {
        Assert.True(AlwaysTechnique.IsValid());
        Assert.False((AlwaysTechnique with { PowerId = "Heal" }).IsValid());
        Assert.False((QuarterTechnique with { Value = CombatRuleValue.Life(120) }).IsValid());
        Assert.False((HealTechnique with { TrainingSeconds = 0 }).IsValid());
        Assert.False((HealTechnique with { Price = -1 }).IsValid());
    }

    private static (GameApplication Application, GameParty Party, Creature Hero) CreateApplication(
        long coins, float encounterProbability = 0, int[]? rolls = null, TrainingConfig? training = null,
        int[]? progressionRolls = null, params GameParty[] otherParties)
    {
        var master = new MasterDefinition(MasterId, "Master Kaito", [AlwaysTechnique, HealTechnique, QuarterTechnique]);
        var tiles = TestObjectMother.CreateWorld(new SequenceRandomSource()).Tiles
            .Select(tile => tile.Position == Origin
                ? tile with { Place = new PlaceDefinition("dojo", "Dojo", Origin, Masters: [master]) }
                : tile);
        var world = new WorldState(tiles, new SequenceRandomSource());
        var party = new GameParty("party-1", Origin, coins: coins);
        var hero = TestObjectMother.CreateCreature("Ayla");
        party.AddMember(hero);
        var application = new GameApplication(world, [party, .. otherParties],
            TestObjectMother.CreateGameConfig(encounterProbability: encounterProbability)
                with { SkillTests = SkillTestConfig.Default, Training = training ?? TwoTests },
            (template, _) => TestObjectMother.CreateMonster(template),
            new SequenceRandomSource(rolls ?? Enumerable.Repeat(Pass, 20).ToArray()),
            progressionRandomSource: new SequenceRandomSource(progressionRolls ?? []));
        return (application, party, hero);
    }
}
