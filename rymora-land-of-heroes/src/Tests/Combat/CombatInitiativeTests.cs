using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class CombatInitiativeTests
{
    [Fact]
    public void New_combat_starts_one_bar_half_full_and_one_bar_empty_in_a_duel()
    {
        var hero = TestObjectMother.CreateCreature("Hero", agilitySpeedsWeapons: false).WithoutAgility();
        var monster = TestObjectMother.CreateCreature("Monster", agilitySpeedsWeapons: false).WithoutAgility();
        var combat = new CombatInstance([hero], [monster], TestObjectMother.CreateGameConfig().Combat);

        var remaining = combat.Heroes.Concat(combat.Monsters)
            .Select(combatant => combatant.MainHandCooldown.CurrentCooldown).Order().ToArray();

        Assert.Equal(new[] { 0.5f, 1f }, remaining);
    }

    [Fact]
    public void Agility_and_roll_rank_living_heroes_and_enemies_evenly()
    {
        var hero = TestObjectMother.CreateCreature("Hero", agilitySpeedsWeapons: false).WithoutAgility();
        var agileHero = TestObjectMother.CreateCreature("Agile hero", agilitySpeedsWeapons: false).WithoutAgility();
        var fallenHero = TestObjectMother.CreateCreature("Fallen hero", agilitySpeedsWeapons: false).WithoutAgility();
        var monster = TestObjectMother.CreateCreature("Monster", agilitySpeedsWeapons: false).WithoutAgility();
        var lastMonster = TestObjectMother.CreateCreature("Last monster", agilitySpeedsWeapons: false).WithoutAgility();
        agileHero.Attributes[AttributeType.Agility].AddPoints(500);
        agileHero.Equipment.Offhand = TestObjectMother.CreateWeapon("Dagger", attackSpeed: 2);
        fallenHero.TakeDamage(fallenHero.MaxLife);
        var combat = new CombatInstance([hero, agileHero, fallenHero], [monster, lastMonster], TestObjectMother.CreateGameConfig().Combat,
            initiativeRandomSource: new SequenceRandomSource(60, 25, 100, 45));

        Assert.Equal(1f / 6, combat.Heroes[0].MainHandCooldown.Progress, 5);
        Assert.Equal(0.5f, combat.Heroes[1].MainHandCooldown.Progress);
        Assert.Equal(0.5f, combat.Heroes[1].OffhandCooldown!.Progress);
        Assert.Equal(0, combat.Heroes[2].MainHandCooldown.Progress);
        Assert.Equal(1f / 3, combat.Monsters[0].MainHandCooldown.Progress, 5);
        Assert.Equal(0, combat.Monsters[1].MainHandCooldown.Progress);
    }

    [Fact]
    public void Earlier_auto_attack_wins_even_when_both_bars_fill_during_one_update()
    {
        var hero = TestObjectMother.CreateCreature("Hero", new(1, 0), agilitySpeedsWeapons: false).WithoutAgility();
        var monster = TestObjectMother.CreateCreature("Monster", new(1, 0), agilitySpeedsWeapons: false).WithoutAgility();
        var weapon = TestObjectMother.CreateWeapon("Sword", attackSpeed: 5, baseDamage: 100);
        hero.Equipment.MainHand = weapon;
        monster.Equipment.MainHand = weapon;
        var combat = new CombatInstance([hero], [monster], TestObjectMother.CreateGameConfig().Combat, new SequenceRandomSource(1, 1),
            initiativeRandomSource: new SequenceRandomSource(1, 100));

        combat.RunTurn(2);

        Assert.Empty(combat.RecentEvents);
        Assert.Equal(0.9f, combat.Monsters[0].MainHandCooldown.Progress, 5);
        Assert.Equal(0.4f, combat.Heroes[0].MainHandCooldown.Progress, 5);

        combat.RunTurn(3);

        var hit = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.Hit);
        Assert.Same(monster, hit.Source.Creature);
        Assert.Equal(0, combat.Monsters[0].MainHandCooldown.Progress);
        Assert.Equal(CombatState.MonstersVictory, combat.State);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void The_bar_counts_time_since_the_attack_across_update_sizes(int updates)
    {
        var hero = TestObjectMother.CreateCreature("Hero", agilitySpeedsWeapons: false).WithoutAgility();
        var monster = TestObjectMother.CreateCreature("Monster", agilitySpeedsWeapons: false).WithoutAgility();
        var weapon = TestObjectMother.CreateWeapon("Sword", attackSpeed: 5);
        hero.Equipment.MainHand = weapon;
        monster.Equipment.MainHand = weapon;
        var combat = new CombatInstance([hero], [monster], TestObjectMother.CreateGameConfig().Combat,
            initiativeRandomSource: new SequenceRandomSource(100, 1));

        for (var update = 0; update < updates; update++)
        {
            combat.RunTurn(5f / updates);
        }

        Assert.Equal(0.5f, combat.Heroes[0].MainHandCooldown.Progress, 5);
        Assert.Equal(0, combat.Monsters[0].MainHandCooldown.Progress);
    }

    [Fact]
    public void Tactics_points_count_in_the_initiative_total_like_Agility_points()
    {
        var hero = TestObjectMother.CreateCreature("Hero", agilitySpeedsWeapons: false).WithoutAgility();
        var tactician = TestObjectMother.CreateCreature("Tactician", agilitySpeedsWeapons: false).WithoutAgility();
        tactician.Skills[SkillType.Tactics].AddPoints(50);
        var monster = TestObjectMother.CreateCreature("Monster", agilitySpeedsWeapons: false).WithoutAgility();
        var combat = new CombatInstance([hero, tactician], [monster], TestObjectMother.CreateGameConfig().Combat,
            initiativeRandomSource: new SequenceRandomSource(60, 20, 1));

        Assert.Equal(0.25f, combat.Heroes[0].MainHandCooldown.Progress);
        Assert.Equal(0.5f, combat.Heroes[1].MainHandCooldown.Progress);
    }
}
