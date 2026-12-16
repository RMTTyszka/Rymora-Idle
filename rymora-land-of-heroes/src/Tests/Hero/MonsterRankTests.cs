using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Hero;

public sealed class MonsterRankTests
{
    private static readonly MonsterArchetype Fighter = new("fighter-id", "Fighter");

    private static EquipmentPool ArmedPool() => new(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
    {
        [EquipmentSlot.MainHand] = [TestObjectMother.CreateWeapon("Club", 3)]
    });

    private static MonsterTemplate Template(MonsterRankProfile rank, IReadOnlyList<EquipmentPool>? extraWeapons = null) =>
        new("Ogre", Fighter, new LifeConfig(100, 10), default, ArmedPool(), rank: rank, extraWeapons: extraWeapons);

    private static MonsterFactory Factory() => new(TestObjectMother.CreateGameConfig().Progression, new FixedRandomSource(10_000));

    [Theory]
    [InlineData(MonsterRank.Normal, 1)]
    [InlineData(MonsterRank.Superior, 2)]
    [InlineData(MonsterRank.Elite, 3)]
    public void The_maximum_life_is_multiplied_by_the_multiplier_of_the_rank(MonsterRank rank, int multiplier)
    {
        var normal = Factory().Create(Template(default), 1, new RollRange(5, 5));

        var monster = Factory().Create(Template(new(rank)), 1, new RollRange(5, 5));

        Assert.Equal(normal.MaxLife * multiplier, monster.MaxLife);
        Assert.Equal(monster.MaxLife, monster.Life);
    }

    [Fact]
    public void The_rank_multiplier_decides_what_each_ability_gives()
    {
        var elite = new MonsterRankProfile(MonsterRank.Elite, MonsterRankAbilities.Area | MonsterRankAbilities.Fast | MonsterRankAbilities.ExtraWeapons);
        var superior = new MonsterRankProfile(MonsterRank.Superior, MonsterRankAbilities.ExtraWeapons);

        Assert.Equal((3, 3, 2), (elite.AreaTargets, elite.AttackSpeedMultiplier, elite.ExtraWeaponCount));
        Assert.Equal((1, 1, 1), (superior.AreaTargets, superior.AttackSpeedMultiplier, superior.ExtraWeaponCount));
    }

    [Fact]
    public void A_normal_monster_cannot_have_abilities()
    {
        Assert.Throws<ArgumentException>(() => Template(new(MonsterRank.Normal, MonsterRankAbilities.Area)));
    }

    [Fact]
    public void A_monster_needs_one_extra_weapon_for_each_slot_beyond_the_first()
    {
        var rank = new MonsterRankProfile(MonsterRank.Elite, MonsterRankAbilities.ExtraWeapons);

        Assert.Throws<ArgumentException>(() => Template(rank, [ArmedPool()]));
        Assert.Throws<ArgumentException>(() => Template(new(MonsterRank.Elite), [ArmedPool()]));
        Assert.Equal(2, Template(rank, [ArmedPool(), ArmedPool()]).ExtraWeapons.Count);
    }

    [Fact]
    public void A_monster_is_made_with_its_extra_weapons()
    {
        var rank = new MonsterRankProfile(MonsterRank.Superior, MonsterRankAbilities.ExtraWeapons);

        var monster = Factory().Create(Template(rank, [ArmedPool()]), 1, new RollRange(5, 5));

        Assert.Single(monster.Equipment.ExtraMainHands);
        Assert.Equal(rank, monster.Rank);
    }
}
