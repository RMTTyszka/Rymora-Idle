using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Common;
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
        Assert.Equal(troll.MaxLife, everything.Details.Value!.Instance!.MaxLife);
        Assert.Equal("Bone", Assert.Single(everything.Details.Value.Drops).Item.Name);
    }

    [Fact]
    public void A_kind_of_monster_shows_its_bonuses_and_never_what_depends_on_its_level()
    {
        var template = new MonsterTemplate("Troll", new MonsterArchetype("fighter-id", "Fighter"), new LifeConfig(100, 10), default,
            new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
            {
                [EquipmentSlot.MainHand] = [TestObjectMother.CreateWeapon("Club", 1)]
            }), attributeBonuses: new Dictionary<AttributeType, float> { [AttributeType.Strength] = 3 },
            skillBonuses: new Dictionary<SkillType, float> { [SkillType.Wrestling] = 2 },
            traits: new CreatureTraits { DamageReactions = [new DamageTakenReaction(DamageType.Fire, 50)] });

        var sheet = Builder.BuildKind(template, progress: 800);

        Assert.True(sheet.IsKind);
        Assert.Equal(3, sheet.Attributes.Value![AttributeType.Strength]);
        Assert.Equal(2, sheet.Skills.Value![SkillType.Wrestling]);
        Assert.Null(Builder.BuildKind(template, progress: 149).Attributes.Value);
        Assert.Null(Builder.BuildKind(template, progress: 299).Skills.Value);
        Assert.Equal(new DamageTakenReaction(DamageType.Fire, 50), Assert.Single(sheet.Weaknesses.Value!));
        Assert.Null(sheet.Details.Value!.Instance);
        Assert.Null(Builder.BuildKind(template, progress: 499).Weaknesses.Value);
        Assert.Equal(150, Builder.BuildKind(template, progress: 0).NextThreshold);
    }
}
