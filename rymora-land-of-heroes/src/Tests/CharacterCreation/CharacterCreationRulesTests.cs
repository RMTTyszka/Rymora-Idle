using RymoraLandOfHeroes.Core.CharacterCreation;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Tests.CharacterCreation;

public sealed class CharacterCreationRulesTests
{
    private static readonly Race Human = new("human", "Human", isHeroRace: true);
    private static readonly WeaponTemplate Longsword = new("Longsword", WeaponSize.Medium, WeaponDamageCategory.Cutting);

    private static readonly ProgressionConfig Progression = new(5, 5, 5, 5);

    private readonly CharacterCreationConfig _config = CharacterCreationConfig.Default;
    private readonly CharacterCreationRules _rules = new(CharacterCreationConfig.Default, Progression, new HeroFactory(Progression));
    private readonly HeroFactory _heroFactory = new(Progression);

    [Fact]
    public void A_draft_with_everything_chosen_and_all_points_spent_has_no_issues()
    {
        var draft = ValidDraft("Ayla");

        Assert.Empty(_rules.Validate(draft, [draft]));
    }

    [Fact]
    public void A_new_draft_lacks_a_name_a_race_a_weapon_and_the_points()
    {
        var draft = _rules.CreateDraft();

        Assert.Equal(
            [HeroDraftIssue.NameMissing, HeroDraftIssue.RaceMissing, HeroDraftIssue.WeaponMissing,
                HeroDraftIssue.AttributePointsUnspent, HeroDraftIssue.SkillPointsUnspent],
            _rules.Validate(draft, [draft]));
    }

    [Fact]
    public void A_draft_takes_its_distribution_limits_from_the_config()
    {
        var draft = _rules.CreateDraft();

        Assert.Equal(20, draft.Attributes.Budget);
        Assert.Equal(10, draft.Attributes.MaxPerStat);
        Assert.Equal(50, draft.Skills.Budget);
        Assert.Equal(25, draft.Skills.MaxPerStat);
    }

    [Fact]
    public void An_attribute_can_take_ten_points_to_reach_fifteen_before_the_race_and_not_an_eleventh()
    {
        var draft = _rules.CreateDraft();

        for (var point = 0; point < 10; point++)
        {
            Assert.True(draft.Attributes.TryAdd(AttributeType.Strength));
        }

        Assert.False(draft.Attributes.CanAdd(AttributeType.Strength));
        Assert.False(draft.Attributes.TryAdd(AttributeType.Strength));
        Assert.Equal(15, _heroFactory.CreateAttributes(null, draft.Attributes)[AttributeType.Strength].Points);
    }

    [Fact]
    public void A_skill_can_take_twenty_five_points_to_reach_thirty_and_not_a_twenty_sixth()
    {
        var draft = _rules.CreateDraft();

        for (var point = 0; point < 25; point++)
        {
            Assert.True(draft.Skills.TryAdd(SkillType.Alchemy));
        }

        Assert.False(draft.Skills.CanAdd(SkillType.Alchemy));
        Assert.False(draft.Skills.TryAdd(SkillType.Alchemy));
        Assert.Equal(30, _heroFactory.CreateSkills(draft.Skills)[SkillType.Alchemy].Points);
    }

    [Fact]
    public void A_race_bonus_goes_on_top_of_an_attribute_at_its_maximum_value()
    {
        var draft = _rules.CreateDraft();
        draft.Race = new Race("strong", "Strong", new Dictionary<AttributeType, float> { [AttributeType.Strength] = 2 }, isHeroRace: true);
        for (var point = 0; point < 10; point++)
        {
            draft.Attributes.TryAdd(AttributeType.Strength);
        }

        Assert.Equal(17, _heroFactory.CreateAttributes(draft.Race, draft.Attributes)[AttributeType.Strength].Points);
    }

    [Fact]
    public void A_draft_with_unspent_attribute_points_is_not_valid()
    {
        var draft = ValidDraft("Ayla");
        draft.Attributes.TryRemove(AttributeType.Strength);

        Assert.Equal([HeroDraftIssue.AttributePointsUnspent], _rules.Validate(draft, [draft]));
    }

    [Fact]
    public void A_draft_with_unspent_skill_points_is_not_valid()
    {
        var draft = ValidDraft("Ayla");
        draft.Skills.TryRemove(SkillType.Alchemy);

        Assert.Equal([HeroDraftIssue.SkillPointsUnspent], _rules.Validate(draft, [draft]));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_name_is_required(string name)
    {
        var draft = ValidDraft(name);

        Assert.Equal([HeroDraftIssue.NameMissing], _rules.Validate(draft, [draft]));
    }

    [Fact]
    public void A_name_of_the_maximum_length_is_valid_and_one_character_more_is_too_long()
    {
        var longest = ValidDraft(new string('a', _config.NameMaxLength));
        var tooLong = ValidDraft(new string('a', _config.NameMaxLength + 1));

        Assert.Empty(_rules.Validate(longest, [longest]));
        Assert.Equal([HeroDraftIssue.NameTooLong], _rules.Validate(tooLong, [tooLong]));
    }

    [Fact]
    public void Whitespace_around_a_name_does_not_count_towards_its_length_and_is_trimmed()
    {
        var draft = ValidDraft($"  {new string('a', _config.NameMaxLength)}  ");

        Assert.Empty(_rules.Validate(draft, [draft]));
        Assert.Equal(new string('a', _config.NameMaxLength), draft.TrimmedName);
    }

    [Theory]
    [InlineData("Bram")]
    [InlineData("bram")]
    [InlineData("  BRAM ")]
    public void A_name_already_used_by_another_hero_is_taken_ignoring_case_and_surrounding_whitespace(string name)
    {
        var first = ValidDraft("Bram");
        var second = ValidDraft(name);
        var party = new[] { first, second };

        Assert.Equal([HeroDraftIssue.NameTaken], _rules.Validate(first, party));
        Assert.Equal([HeroDraftIssue.NameTaken], _rules.Validate(second, party));
    }

    [Fact]
    public void A_race_that_is_not_for_heroes_is_rejected()
    {
        var draft = ValidDraft("Ayla");
        draft.Race = new Race("orc", "Orc");

        Assert.Equal([HeroDraftIssue.RaceNotForHeroes], _rules.Validate(draft, [draft]));
    }

    [Fact]
    public void A_hero_with_an_attribute_at_zero_is_not_valid()
    {
        var draft = ValidDraft("Ayla");
        draft.Race = new Race("frail", "Frail", new Dictionary<AttributeType, float> { [AttributeType.Wisdom] = -5 }, isHeroRace: true);

        Assert.Equal([HeroDraftIssue.AttributeAtZero], _rules.Validate(draft, [draft]));
    }

    [Fact]
    public void A_hero_whose_penalized_attribute_got_points_is_valid()
    {
        var draft = ValidDraft("Ayla");
        draft.Race = new Race("frail", "Frail", new Dictionary<AttributeType, float> { [AttributeType.Wisdom] = -5 }, isHeroRace: true);
        for (var point = 0; point < 3; point++)
        {
            draft.Attributes.TryRemove(AttributeType.Agility);
            draft.Attributes.TryAdd(AttributeType.Wisdom);
        }

        Assert.Empty(_rules.Validate(draft, [draft]));
    }

    [Fact]
    public void A_weapon_that_cannot_be_held_in_the_main_hand_is_rejected()
    {
        var draft = ValidDraft("Ayla");
        draft.Weapon = new WeaponTemplate("Buckler", WeaponSize.Light, WeaponDamageCategory.Smashing, EquipmentSlot.Offhand);

        Assert.Equal([HeroDraftIssue.WeaponNotForMainHand], _rules.Validate(draft, [draft]));
    }

    [Fact]
    public void The_game_starts_only_with_the_required_number_of_valid_heroes()
    {
        var party = new List<HeroDraft> { ValidDraft("Ayla"), ValidDraft("Bram") };
        Assert.False(_rules.CanStart(party));

        party.Add(ValidDraft("Nara"));
        Assert.True(_rules.CanStart(party));

        party.Add(ValidDraft("Orin"));
        Assert.False(_rules.CanStart(party));
    }

    [Fact]
    public void The_game_cannot_start_while_one_hero_is_invalid()
    {
        var invalid = ValidDraft("Nara");
        invalid.Weapon = null;

        Assert.False(_rules.CanStart([ValidDraft("Ayla"), ValidDraft("Bram"), invalid]));
    }

    [Fact]
    public void The_hero_count_and_name_length_come_from_the_config()
    {
        Assert.Equal(3, _rules.HeroCount);
        Assert.Equal(50, _rules.NameMaxLength);
    }

    private HeroDraft ValidDraft(string name)
    {
        var draft = _rules.CreateDraft();
        draft.Name = name;
        draft.Race = Human;
        draft.Weapon = Longsword;
        Spend(draft.Attributes);
        Spend(draft.Skills);
        return draft;
    }

    private static void Spend<TStat>(PointAllocation<TStat> allocation)
        where TStat : struct, Enum
    {
        foreach (var stat in Enum.GetValues<TStat>())
        {
            while (allocation.TryAdd(stat))
            {
            }
        }
    }
}
