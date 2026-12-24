using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class CombatInstanceTests
{
    [Fact]
    public void RunTurn_sets_heroes_victory_when_monster_dies()
    {
        var scenario = CombatObjectMother.HeroAgainstWeakMonster();

        scenario.InputCombat.RunTurn(scenario.InputDeltaTime);

        Assert.Equal(scenario.ExpectedState, scenario.InputCombat.State);
    }

    [Fact]
    public void Combat_log_keeps_the_published_events_after_victory()
    {
        var scenario = CombatObjectMother.HeroAgainstWeakMonster();
        var combat = scenario.InputCombat;
        var published = new List<CombatEvent>();
        combat.OnEvent += published.Add;

        combat.RunTurn(scenario.InputDeltaTime);

        Assert.Equal(new[] { CombatEventType.Hit, CombatEventType.Kill, CombatEventType.Death },
            combat.RecentEvents.Select(combatEvent => combatEvent.Type));
        Assert.Equal(published, combat.RecentEvents);
        Assert.Equal(3L, combat.EventRevision);
        Assert.Empty(CombatObjectMother.HeroAgainstWeakMonster().InputCombat.RecentEvents);
    }

    [Theory]
    [InlineData(49, CombatEventType.Miss)]
    [InlineData(50, CombatEventType.Hit)]
    public void The_target_does_not_roll_to_evade_and_defends_with_the_defense_base_plus_its_points(int hitRoll, CombatEventType expected)
    {
        var hero = TestObjectMother.CreateCreature("Hero", new(1000, 0));
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Sword", attackSpeed: 1);
        var monster = TestObjectMother.CreateCreature("Goblin", new(1000, 0));
        monster.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow weapon", attackSpeed: 100);
        var combatConfig = TestObjectMother.CreateGameConfig().Combat with { HitRollRange = new RollRange(1, 100), DefenseBase = 50 };
        var combat = new CombatInstance([hero], [monster], combatConfig, new SequenceRandomSource(hitRoll),
            initiativeRandomSource: new SequenceRandomSource(100, 1), progressionRandomSource: new FixedRandomSource(10_000));

        combat.RunTurn(1);

        Assert.Equal(expected, combat.RecentEvents.First().Type);
    }

    [Fact]
    public void Combat_log_keeps_only_the_latest_events_in_chronological_order()
    {
        const int turns = 80;
        var hero = TestObjectMother.CreateCreature("Hero", new(10_000, 0));
        var monster = TestObjectMother.CreateCreature("Goblin", new(10_000, 0));
        var combat = new CombatInstance([hero], [monster], TestObjectMother.CreateGameConfig().Combat,
            new SequenceRandomSource(Enumerable.Repeat(1, 4 * turns).ToArray()));
        var published = new List<CombatEvent>();
        combat.OnEvent += published.Add;

        for (var turn = 0; turn < turns; turn++)
        {
            combat.RunTurn(1);
        }

        Assert.Equal(2 * turns, published.Count(combatEvent =>
            combatEvent.Type is not (CombatEventType.SkillIncreased or CombatEventType.AttributeIncreased)));
        Assert.Equal(published.TakeLast(100), combat.RecentEvents);
        Assert.Equal((long)published.Count, combat.EventRevision);
    }
}
