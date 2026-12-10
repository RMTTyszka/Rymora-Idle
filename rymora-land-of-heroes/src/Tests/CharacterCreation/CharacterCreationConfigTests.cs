using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.CharacterCreation;

public sealed class CharacterCreationConfigTests
{
    [Fact]
    public void The_default_config_is_valid()
    {
        Assert.True(CharacterCreationConfig.Default.IsValid());
    }

    [Fact]
    public void A_hero_count_that_is_not_positive_is_invalid()
    {
        Assert.False((CharacterCreationConfig.Default with { HeroCount = 0 }).IsValid());
    }

    [Fact]
    public void A_name_length_that_is_not_positive_is_invalid()
    {
        Assert.False((CharacterCreationConfig.Default with { NameMaxLength = 0 }).IsValid());
    }

    [Fact]
    public void A_cap_above_the_budget_is_invalid()
    {
        Assert.False((CharacterCreationConfig.Default with { MaxDistributedPointsPerAttribute = 21 }).IsValid());
        Assert.False((CharacterCreationConfig.Default with { MaxDistributedPointsPerSkill = 51 }).IsValid());
    }

    [Fact]
    public void A_budget_that_the_stats_cannot_take_in_full_is_invalid()
    {
        Assert.False((CharacterCreationConfig.Default with { AttributePointsToDistribute = 91 }).IsValid());
    }

    [Fact]
    public void A_budget_or_cap_that_is_not_positive_is_invalid()
    {
        Assert.False((CharacterCreationConfig.Default with { SkillPointsToDistribute = 0 }).IsValid());
        Assert.False((CharacterCreationConfig.Default with { MaxDistributedPointsPerSkill = 0 }).IsValid());
    }

    [Fact]
    public void An_invalid_character_creation_config_fails_the_game_config_validation()
    {
        var config = TestObjectMother.CreateGameConfig() with { CharacterCreation = CharacterCreationConfig.Default with { HeroCount = 0 } };

        Assert.Throws<ArgumentOutOfRangeException>(config.Validate);
    }
}
