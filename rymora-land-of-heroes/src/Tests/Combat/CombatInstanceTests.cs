using RymoraLandOfHeroes.Core.Combat;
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

        Assert.Equal(2 * turns, published.Count);
        Assert.Equal(published.TakeLast(100), combat.RecentEvents);
        Assert.Equal((long)published.Count, combat.EventRevision);
    }
}
