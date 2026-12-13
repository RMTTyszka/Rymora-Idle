using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Hero;

public sealed class SkillTesterTests
{
    private const int NoGain = 10_000;
    private const int Gain = 1;
    private static readonly SkillTestConfig Config = SkillTestConfig.Default;

    [Fact]
    public void A_passed_test_uses_the_global_progression_chance()
    {
        var hero = CreateHero();
        var config = Config with { StatGain = StatGainConfig.Default with { BaseChancePercent = 0 } };
        var tester = new SkillTester(config, new SequenceRandomSource(100), new SequenceRandomSource(Gain, Gain));

        tester.Roll(hero, SkillType.Mining, targetLevel: 1, RollKind.Collection);

        Assert.Equal(5, hero.Skills[SkillType.Mining].Points);
    }

    [Fact]
    public void Total_adds_the_points_of_the_skill_and_of_its_attribute_to_the_die()
    {
        var hero = CreateHero(mining: 20, strength: 15);

        var result = CreateTester([40]).Roll(hero, SkillType.Mining, targetLevel: 0, RollKind.Collection);

        Assert.Equal(40, result.Roll);
        Assert.Equal(40 + 20 + 15, result.Total);
    }

    [Theory]
    [InlineData(1, 50)]
    [InlineData(10, 140)]
    [InlineData(20, 240)]
    public void Difficulty_grows_ten_points_per_target_level_above_the_first(int level, float difficulty)
    {
        var result = CreateTester([50]).Roll(CreateHero(), SkillType.Mining, level, RollKind.Collection);

        Assert.Equal(difficulty, result.Difficulty);
    }

    [Theory]
    [InlineData(40, false)]
    [InlineData(41, true)]
    public void Hero_of_the_target_level_needs_more_than_forty_on_the_die(int roll, bool passed)
    {
        var hero = CreateHero(mining: 50, strength: 50);

        var result = CreateTester([roll]).Roll(hero, SkillType.Mining, targetLevel: 10, RollKind.Collection);

        Assert.Equal(passed, result.Passed);
        Assert.Equal(roll - 40, result.Margin);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(20)]
    public void Hero_of_the_target_level_always_has_sixty_percent_chance(int level)
    {
        var points = level * 5;
        var hero = CreateHero(lore: points, wisdom: points);

        Assert.Equal(0.6f, CreateTester([]).GetSuccessChance(hero, SkillType.Lore, level), 3);
    }

    [Theory]
    [InlineData(1, 1f)]
    [InlineData(100, 0f)]
    public void Success_chance_stays_between_zero_and_one(int level, float expected)
    {
        var hero = CreateHero(stealth: 100, agility: 100);

        Assert.Equal(expected, CreateTester([]).GetSuccessChance(hero, SkillType.Stealth, level), 3);
    }

    [Fact]
    public void Passed_test_may_raise_both_the_skill_and_its_attribute()
    {
        var hero = CreateHero();

        CreateTester([51], progression: [Gain, Gain]).Roll(hero, SkillType.Stealth, targetLevel: 1, RollKind.Cautious);

        Assert.Equal(6, hero.Skills[SkillType.Stealth].Points);
        Assert.Equal(6, hero.Attributes[AttributeType.Agility].Points);
    }

    [Fact]
    public void Failed_test_does_not_try_to_raise_anything()
    {
        var hero = CreateHero();
        var rolls = new List<RollResult>();

        CreateTester([40], progression: []).Roll(hero, SkillType.Stealth, targetLevel: 1, RollKind.Cautious, rolls.Add);

        Assert.Equal(RollKind.Cautious, Assert.Single(rolls).Kind);
        Assert.Equal(5, hero.Skills[SkillType.Stealth].Points);
    }

    [Fact]
    public void Progression_level_can_differ_from_the_target_level()
    {
        var hero = CreateHero(lore: 50);

        CreateTester([100], progression: [Gain, Gain]).Roll(hero, SkillType.Lore, TrainingConfig.TestLevel, RollKind.Training,
            progressionLevel: 20);

        Assert.Equal(51, hero.Skills[SkillType.Lore].Points);
    }

    [Theory]
    [InlineData(5, 18.3f)]
    [InlineData(25, 50.5f)]
    [InlineData(50, 100.5f)]
    public void Average_margin_counts_misses_as_zero(float points, float expected)
    {
        var hero = CreateHero(lore: points, wisdom: points);

        Assert.Equal(expected, CreateTester([]).GetAverageMargin(hero, SkillType.Lore, TrainingConfig.TestLevel), 3);
    }

    [Fact]
    public void Test_is_recorded_before_the_progression_it_causes()
    {
        var hero = CreateHero();
        var rolls = new List<RollResult>();

        CreateTester([70], progression: [NoGain, NoGain])
            .Roll(hero, SkillType.Mining, targetLevel: 1, RollKind.Collection, rolls.Add, subject: "Iron");

        Assert.Collection(rolls,
            test =>
            {
                Assert.Equal(RollKind.Collection, test.Kind);
                Assert.Equal(80, test.Total);
                Assert.Equal(50, test.Threshold);
                Assert.True(test.Success);
                Assert.Equal("Ayla", test.Actor);
                Assert.Equal("Iron", test.Subject);
            },
            skill => Assert.Equal((RollKind.SkillProgression, nameof(SkillType.Mining)), (skill.Kind, skill.Subject)),
            attribute => Assert.Equal((RollKind.AttributeProgression, nameof(AttributeType.Strength)), (attribute.Kind, attribute.Subject)));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(5, true)]
    public void Progression_chance_grows_with_its_multiplier(float multiplier, bool gained)
    {
        var hero = CreateHero();
        const int progressionRoll = 600;

        CreateTester([100], progression: [progressionRoll, NoGain])
            .Roll(hero, SkillType.Mining, targetLevel: 1, RollKind.Collection, progressionChanceMultiplier: multiplier);

        Assert.Equal(gained ? 6 : 5, hero.Skills[SkillType.Mining].Points);
    }

    [Fact]
    public void Skill_without_an_attribute_cannot_be_tested()
    {
        Assert.Throws<InvalidOperationException>(() =>
            CreateTester([50]).Roll(CreateHero(), SkillType.Tailoring, targetLevel: 1, RollKind.Crafting));
    }

    [Theory]
    [InlineData(10, 1, 0.2f)]
    [InlineData(12, 1, 0.28f)]
    [InlineData(15, 1, 0.4f)]
    [InlineData(20, 1, 0.6f)]
    [InlineData(30, 1, 1f)]
    [InlineData(20, 2, 0.2f)]
    public void Gathering_and_crafting_tests_give_four_percent_per_point_above_twenty_percent_at_the_target_level(float points, int level, float expected)
    {
        var hero = CreateHero(mining: points / 2, strength: points / 2);

        Assert.Equal(expected, CreateGatheringTester([]).GetSuccessChance(hero, SkillType.Mining, level), 3);
    }

    [Fact]
    public void Gathering_and_crafting_tests_count_each_point_four_times_and_show_it_in_the_total()
    {
        var hero = CreateHero(mining: 20, strength: 15);

        var result = CreateGatheringTester([40]).Roll(hero, SkillType.Mining, targetLevel: 2, RollKind.Collection);

        Assert.Equal(40 + 4 * (20 + 15), result.Total);
        Assert.Equal(160, result.Difficulty);
        Assert.Equal(result.Total > 160, result.Passed);
    }

    [Theory]
    [InlineData(40, false)]
    [InlineData(41, true)]
    public void Gathering_and_crafting_test_passes_only_above_the_difficulty(int roll, bool passed)
    {
        var hero = CreateHero(mining: 10, strength: 10);

        Assert.Equal(passed, CreateGatheringTester([roll]).Roll(hero, SkillType.Mining, targetLevel: 1, RollKind.Collection).Passed);
    }

    [Fact]
    public void Gathering_and_crafting_average_margin_follows_the_roll()
    {
        var hero = CreateHero(mining: 30, strength: 30);

        Assert.Equal(CreateGatheringTester([]).GetAverageMargin(hero, SkillType.Mining, 1), AverageMarginByRolling(hero), 3);
    }

    [Fact]
    public void General_tests_keep_counting_each_point_once_for_the_hero_of_the_target_level()
    {
        var hero = CreateHero(mining: 10, strength: 10);

        Assert.Equal(0.6f, CreateTester([]).GetSuccessChance(hero, SkillType.Mining, 2), 3);
    }

    private static float AverageMarginByRolling(Creature hero)
    {
        var profile = Config.GatheringAndCrafting;
        var difficulty = profile.GetDifficulty(1);
        return Enumerable.Range(SkillTester.RollMinimum, SkillTester.RollMaximum)
            .Average(roll => Math.Max(0, profile.GetTotal(roll, hero.Skills[SkillType.Mining].Points + hero.Attributes[AttributeType.Strength].Points) - difficulty));
    }

    private static SkillTester CreateGatheringTester(int[] rolls) =>
        new(Config, new SequenceRandomSource(rolls), new SequenceRandomSource([NoGain, NoGain]), Config.GatheringAndCrafting);

    private static SkillTester CreateTester(int[] rolls, int[]? progression = null) =>
        new(Config, new SequenceRandomSource(rolls), new SequenceRandomSource(progression ?? [NoGain, NoGain]));

    private static Creature CreateHero(float mining = 5, float strength = 5, float lore = 5, float wisdom = 5,
        float stealth = 5, float agility = 5)
    {
        var hero = TestObjectMother.CreateCreature("Ayla");
        AddPoints(hero.Skills[SkillType.Mining], mining);
        AddPoints(hero.Skills[SkillType.Lore], lore);
        AddPoints(hero.Skills[SkillType.Stealth], stealth);
        AddPoints(hero.Attributes[AttributeType.Strength], strength);
        AddPoints(hero.Attributes[AttributeType.Wisdom], wisdom);
        AddPoints(hero.Attributes[AttributeType.Agility], agility);
        return hero;
    }

    private static void AddPoints(StatInstance stat, float target) => stat.AddPoints(target - stat.Points);
}
