using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.CharacterCreation;

public sealed class CharacterCreationConfigTests
{
    private static readonly ProgressionConfig Progression = new(5, 5, 5, 5);

    [Fact]
    public void The_default_config_is_valid()
    {
        Assert.True(CharacterCreationConfig.Default.IsValid(Progression));
    }

    [Fact]
    public void A_hero_count_that_is_not_positive_is_invalid()
    {
        Assert.False((CharacterCreationConfig.Default with { HeroCount = 0 }).IsValid(Progression));
    }

    [Fact]
    public void A_name_length_that_is_not_positive_is_invalid()
    {
        Assert.False((CharacterCreationConfig.Default with { NameMaxLength = 0 }).IsValid(Progression));
    }

    [Fact]
    public void A_maximum_value_that_lets_a_stat_take_more_than_the_budget_is_invalid()
    {
        Assert.False((CharacterCreationConfig.Default with { MaxAttributeValue = 26 }).IsValid(Progression));
        Assert.False((CharacterCreationConfig.Default with { MaxSkillValue = 56 }).IsValid(Progression));
    }

    [Fact]
    public void A_maximum_value_not_above_the_initial_points_is_invalid()
    {
        Assert.False((CharacterCreationConfig.Default with { MaxAttributeValue = 5 }).IsValid(Progression));
        Assert.False((CharacterCreationConfig.Default with { MaxSkillValue = 4 }).IsValid(Progression));
    }

    [Fact]
    public void The_points_one_stat_can_take_are_its_maximum_value_minus_the_initial_points()
    {
        Assert.Equal(10, CharacterCreationConfig.Default.MaxDistributedPointsPerAttribute(Progression));
        Assert.Equal(25, CharacterCreationConfig.Default.MaxDistributedPointsPerSkill(Progression));
    }

    [Fact]
    public void A_budget_that_the_stats_cannot_take_in_full_is_invalid()
    {
        Assert.False((CharacterCreationConfig.Default with { AttributePointsToDistribute = 91 }).IsValid(Progression));
    }

    [Fact]
    public void A_budget_that_is_not_positive_is_invalid()
    {
        Assert.False((CharacterCreationConfig.Default with { SkillPointsToDistribute = 0 }).IsValid(Progression));
    }

    [Fact]
    public void An_invalid_character_creation_config_fails_the_game_config_validation()
    {
        var config = TestObjectMother.CreateGameConfig() with { CharacterCreation = CharacterCreationConfig.Default with { HeroCount = 0 } };

        Assert.Throws<ArgumentOutOfRangeException>(config.Validate);
    }
}
