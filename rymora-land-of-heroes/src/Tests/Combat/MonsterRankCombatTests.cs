using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class MonsterRankCombatTests
{
    private const float BaseCooldown = 10;

    private static MonsterRankProfile Elite(MonsterRankAbilities abilities) => new(MonsterRank.Elite, abilities);

    private static Creature Monster(MonsterRankProfile rank)
    {
        var monster = TestObjectMother.CreateCreature("Ogre", new(100_000, 0), rank: rank, agilitySpeedsWeapons: false).WithoutAgility();
        monster.Equipment.MainHand = TestObjectMother.CreateWeapon("Club", BaseCooldown);
        return monster;
    }

    private static Creature SlowHero(string name)
    {
        var hero = TestObjectMother.CreateCreature(name, new(100_000, 0), agilitySpeedsWeapons: false).WithoutAgility();
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Stick", attackSpeed: 1_000_000);
        return hero;
    }

    private static IReadOnlyList<CombatEvent> Hits(CombatInstance combat) =>
        combat.RecentEvents.Where(combatEvent => combatEvent.Type is CombatEventType.Hit or CombatEventType.Crit).ToList();

    private static CombatInstance Fight(Creature monster, params Creature[] heroes) =>
        new(heroes, [monster], TestObjectMother.CreateGameConfig().Combat, new FixedRandomSource(1), initiativeRandomSource: new FixedRandomSource(1));

    [Theory]
    [InlineData(MonsterRank.Normal, 1)]
    [InlineData(MonsterRank.Superior, 2)]
    [InlineData(MonsterRank.Elite, 3)]
    public void An_area_attack_hits_as_many_targets_as_the_multiplier_of_the_rank(MonsterRank rank, int expectedTargets)
    {
        var abilities = rank == MonsterRank.Normal ? MonsterRankAbilities.None : MonsterRankAbilities.Area;
        var combat = Fight(Monster(new(rank, abilities)), SlowHero("A"), SlowHero("B"), SlowHero("C"));

        combat.RunTurn(BaseCooldown);

        Assert.Equal(expectedTargets, Hits(combat).Count);
        Assert.Equal(expectedTargets, Hits(combat).Select(hit => hit.Target.Creature.Name).Distinct().Count());
    }

    [Fact]
    public void Without_the_area_ability_an_elite_hits_one_target_per_attack()
    {
        var combat = Fight(Monster(Elite(MonsterRankAbilities.None)), SlowHero("A"), SlowHero("B"), SlowHero("C"));

        combat.RunTurn(BaseCooldown);

        Assert.Single(Hits(combat));
    }

    [Fact]
    public void An_area_attack_goes_down_the_aggro_order_so_the_most_wounded_hero_is_always_hit()
    {
        var wounded = SlowHero("C");
        wounded.TakeDamage(50_000);
        var combat = Fight(Monster(new(MonsterRank.Superior, MonsterRankAbilities.Area)), SlowHero("A"), SlowHero("B"), wounded);

        combat.RunTurn(BaseCooldown);

        Assert.Equal(["C", "A"], Hits(combat).Select(hit => hit.Target.Creature.Name));
    }

    [Theory]
    [InlineData(MonsterRank.Superior, 2)]
    [InlineData(MonsterRank.Elite, 3)]
    public void A_fast_monster_divides_the_time_of_its_attacks_by_the_multiplier(MonsterRank rank, int multiplier)
    {
        var fighter = new Combatant(Monster(new(rank, MonsterRankAbilities.Fast)));

        Assert.Equal(BaseCooldown / multiplier, fighter.MainHandCooldown.TotalCooldown, 3);
    }

    [Fact]
    public void A_monster_without_the_fast_ability_keeps_the_time_of_its_attacks()
    {
        var fighter = new Combatant(Monster(Elite(MonsterRankAbilities.Area)));

        Assert.Equal(BaseCooldown, fighter.MainHandCooldown.TotalCooldown, 3);
    }

    [Fact]
    public void Fast_multiplies_the_speed_after_the_attack_speed_bonuses_are_added_up()
    {
        var monster = Monster(Elite(MonsterRankAbilities.Fast));
        monster.Properties[PropertyType.AttackSpeed].AddPoints(25);

        var fighter = new Combatant(monster);

        Assert.Equal(BaseCooldown / (1.5f * 3), fighter.MainHandCooldown.TotalCooldown, 3);
    }

    [Fact]
    public void Each_extra_weapon_has_its_own_cooldown_and_attacks_on_its_own()
    {
        var monster = Monster(Elite(MonsterRankAbilities.ExtraWeapons));
        monster.Equipment.AddExtraMainHand(TestObjectMother.CreateWeapon("Left claw", 4));
        monster.Equipment.AddExtraMainHand(TestObjectMother.CreateWeapon("Right claw", 5));
        var combat = Fight(monster, SlowHero("A"));

        combat.RunTurn(5);

        var fighter = combat.Monsters[0];
        Assert.Equal([4f, 5f], fighter.ExtraCooldowns.Select(cooldown => cooldown.TotalCooldown));
        Assert.Equal(2, Hits(combat).Count);
    }

    [Fact]
    public void Extra_weapons_attack_with_the_speed_of_the_fast_ability_too()
    {
        var monster = Monster(Elite(MonsterRankAbilities.Fast | MonsterRankAbilities.ExtraWeapons));
        monster.Equipment.AddExtraMainHand(TestObjectMother.CreateWeapon("Left claw", 6));

        var fighter = new Combatant(monster);

        Assert.Equal(2f, fighter.ExtraCooldowns.Single().TotalCooldown, 3);
    }
}
