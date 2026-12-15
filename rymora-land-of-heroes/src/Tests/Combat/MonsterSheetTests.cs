using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Discovery;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Loot;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class MonsterSheetTests
{
    private static readonly MonsterSheetBuilder Builder = new(BestiaryConfig.Default, PowerCatalog.Default);

    private static Creature CreateTroll() => TestObjectMother.CreateCreature("Troll", traits: new CreatureTraits
    {
        DamageReactions = [new DamageTakenReaction(DamageType.Fire, 50)]
    });

    [Fact]
    public void An_unstudied_monster_shows_only_its_name()
    {
        var sheet = Builder.Build(CreateTroll(), progress: 0, drops: []);

        Assert.Equal("Troll", sheet.Name);
        Assert.False(sheet.Attributes.IsRevealed);
        Assert.False(sheet.Skills.IsRevealed);
        Assert.False(sheet.Weaknesses.IsRevealed);
        Assert.False(sheet.Details.IsRevealed);
        Assert.Equal(150, sheet.NextThreshold);
    }

    [Theory]
    [InlineData(149, false, false, false, false, 150)]
    [InlineData(150, true, false, false, false, 300)]
    [InlineData(300, true, true, false, false, 500)]
    [InlineData(500, true, true, true, false, 800)]
    [InlineData(800, true, true, true, true, null)]
    public void Each_part_appears_at_the_threshold_of_its_tier(int progress, bool attributes, bool skills, bool weaknesses, bool details, int? next)
    {
        var sheet = Builder.Build(CreateTroll(), progress, drops: []);

        Assert.Equal(attributes, sheet.Attributes.IsRevealed);
        Assert.Equal(skills, sheet.Skills.IsRevealed);
        Assert.Equal(weaknesses, sheet.Weaknesses.IsRevealed);
        Assert.Equal(details, sheet.Details.IsRevealed);
        Assert.Equal(next, sheet.NextThreshold);
    }

    [Fact]
    public void Weaknesses_list_the_damage_reactions_and_the_rest_waits_for_the_last_tier()
    {
        var troll = CreateTroll();

        var weaknesses = Builder.Build(troll, 500, []);
        var everything = Builder.Build(troll, 800, [new ItemDrop(new ItemTemplate("bone", "Bone", 1, 1, ItemUses.Sellable), 50)]);

        Assert.Equal(new DamageTakenReaction(DamageType.Fire, 50), Assert.Single(weaknesses.Weaknesses.Value!));
        Assert.Null(weaknesses.Details.Value);
        Assert.Equal(troll.Level, everything.Details.Value!.Level);
        Assert.Equal("Bone", Assert.Single(everything.Details.Value.Drops).Item.Name);
    }
}
