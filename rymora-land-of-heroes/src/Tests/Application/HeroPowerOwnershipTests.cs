using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.Training;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

/// <summary>A power can be learned by one hero at a time, and a master trains one hero at a time.</summary>
public sealed class HeroPowerOwnershipTests
{
    private const string MasterId = "master-1";
    private static readonly TilePosition Origin = new(0, 0);
    private static readonly TechniqueDefinition HealTechnique =
        new("heal", TechniqueKind.Power, Price: 80, TrainingSeconds: 20, PowerId: "Heal");
    private static readonly TechniqueDefinition AlwaysTechnique =
        new("always", TechniqueKind.Condition, Price: 30, TrainingSeconds: 10, Condition: CombatRuleCondition.Always);
    private static readonly TrainingConfig TwoTests = new(TestsPerTraining: 2, RequiredProgress: 120, ProgressionLevel: 0);
    private static readonly CombatStrategyRule HealRule =
        new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.Always);

    [Fact]
    public void A_power_known_by_another_hero_cannot_be_trained_and_names_its_holder()
    {
        var (application, party, other) = CreateApplication();
        other.Owner.Knowledge.LearnPower("Heal");

        Assert.Equal(TrainingAvailability.PowerKnownByOtherHero, application.GetTrainingAvailability(party.Id, party.Leader!.Id, MasterId, HealTechnique.Id));
        Assert.False(application.StartTraining(party.Id, party.Leader!.Id, MasterId, HealTechnique.Id));
        Assert.Same(other.Owner, application.FindPowerHolder("Heal"));
        Assert.Equal(100, party.Coins);
    }

    [Fact]
    public void A_hero_who_knows_the_power_sees_it_as_learned_not_as_taken()
    {
        var (application, party, _) = CreateApplication();
        party.Owner!.Knowledge.LearnPower("Heal");

        Assert.Equal(TrainingAvailability.AlreadyKnown, application.GetTrainingAvailability(party.Id, party.Leader!.Id, MasterId, HealTechnique.Id));
    }

    [Fact]
    public void Conditions_and_values_are_not_limited_to_one_hero()
    {
        var (application, party, other) = CreateApplication();
        other.Owner.Knowledge.LearnCondition(CombatRuleCondition.Always);

        Assert.Equal(TrainingAvailability.Available, application.GetTrainingAvailability(party.Id, party.Leader!.Id, MasterId, AlwaysTechnique.Id));
    }

    [Fact]
    public void A_master_trains_one_hero_at_a_time_even_for_another_party()
    {
        var (application, party, other) = CreateApplication();
        Assert.True(application.StartTraining(party.Id, party.Leader!.Id, MasterId, AlwaysTechnique.Id));

        Assert.Equal(TrainingAvailability.MasterBusy, application.GetTrainingAvailability(other.Party.Id, other.Owner.Id, MasterId, HealTechnique.Id));
        Assert.False(application.StartTraining(other.Party.Id, other.Owner.Id, MasterId, HealTechnique.Id));
        Assert.Equal(100, other.Party.Coins);
    }

    [Fact]
    public void The_master_trains_again_once_the_lesson_ends()
    {
        var (application, party, other) = CreateApplication();
        application.StartTraining(party.Id, party.Leader!.Id, MasterId, AlwaysTechnique.Id);
        application.Update(10);

        Assert.Equal(TrainingAvailability.Available, application.GetTrainingAvailability(other.Party.Id, other.Owner.Id, MasterId, HealTechnique.Id));
    }

    [Fact]
    public void Unlearning_a_power_is_free_removes_its_strategy_rules_and_frees_it_for_others()
    {
        var (application, party, other) = CreateApplication();
        var hero = party.Owner!;
        hero.Knowledge.LearnPower("Heal");
        hero.Knowledge.LearnPower("GoblinPunch");
        hero.Knowledge.LearnCondition(CombatRuleCondition.Always);
        var keptRule = new CombatStrategyRule(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.Always);
        hero.SetCombatStrategy([HealRule, keptRule]);

        Assert.True(application.UnlearnPower(hero, "Heal"));

        Assert.False(hero.Knowledge.KnowsPower("Heal"));
        Assert.Equal(keptRule, Assert.Single(hero.CombatStrategy));
        Assert.Equal(100, party.Coins);
        Assert.Null(application.FindPowerHolder("Heal"));
        Assert.Equal(TrainingAvailability.Available, application.GetTrainingAvailability(other.Party.Id, other.Owner.Id, MasterId, HealTechnique.Id));
    }

    [Fact]
    public void Unlearning_a_power_the_hero_does_not_know_changes_nothing()
    {
        var (application, party, _) = CreateApplication();
        var hero = party.Owner!;
        hero.Knowledge.LearnPower("Heal");

        Assert.False(application.UnlearnPower(hero, "GoblinPunch"));
        Assert.True(hero.Knowledge.KnowsPower("Heal"));
    }

    [Fact]
    public void Unlearning_is_blocked_only_while_the_heros_party_is_in_combat()
    {
        var (application, party, other) = CreateApplication();
        var hero = party.Owner!;
        hero.Knowledge.LearnPower("Heal");
        hero.Knowledge.LearnCondition(CombatRuleCondition.Always);
        hero.SetCombatStrategy([HealRule]);
        other.Owner.Knowledge.LearnPower("GoblinPunch");
        party.Position = new TilePosition(1, 0);
        application.StartCombat(party.Id, new EncounterTemplate("goblin", "Goblin", [new CreatureTemplate("Goblin")]));

        Assert.False(application.UnlearnPower(hero, "Heal"));
        Assert.True(hero.Knowledge.KnowsPower("Heal"));
        Assert.Equal(HealRule, Assert.Single(hero.CombatStrategy));
        Assert.True(application.UnlearnPower(other.Owner, "GoblinPunch"));

        application.StopActivity(party.Id);

        Assert.True(application.UnlearnPower(hero, "Heal"));
        Assert.False(hero.Knowledge.KnowsPower("Heal"));
        Assert.Empty(hero.CombatStrategy);
    }

    [Fact]
    public void Unlearning_needs_a_hero_of_a_party()
    {
        var (application, _, _) = CreateApplication();

        Assert.Throws<ArgumentException>(() => application.UnlearnPower(TestObjectMother.CreateCreature("Stranger"), "Heal"));
    }

    [Fact]
    public void A_save_with_a_power_on_two_heroes_keeps_it_with_the_first_one()
    {
        var (application, party, other) = CreateApplication();
        foreach (var hero in new[] { party.Owner!, other.Owner })
        {
            hero.Knowledge.LearnPower("Heal");
            hero.Knowledge.LearnCondition(CombatRuleCondition.Always);
            hero.SetCombatStrategy([HealRule]);
        }

        var json = JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch));
        var restored = SaveRestorer.Restore(JsonSerializer.Deserialize<SaveData>(json)!, application.World, application.Config,
            TestObjectMother.CreateMonster, new SequenceRandomSource());

        var first = restored.Parties.Get(party.Id).Owner!;
        var second = restored.Parties.Get(other.Party.Id).Owner!;
        Assert.True(first.Knowledge.KnowsPower("Heal"));
        Assert.Single(first.CombatStrategy);
        Assert.False(second.Knowledge.KnowsPower("Heal"));
        Assert.Empty(second.CombatStrategy);
    }

    [Fact]
    public void Meditate_must_be_learned_from_a_master_and_keeps_its_normal_power_ownership()
    {
        var lesson = new TechniqueDefinition("meditate", TechniqueKind.Power, Price: 0, TrainingSeconds: 20, PowerId: "Meditate");
        var (application, party, other) = CreateApplication([lesson]);
        var power = application.Powers.Find("Meditate");
        Assert.NotNull(power);
        Assert.False(party.Owner!.Knowledge.KnowsPower(power.Id));
        Assert.False(other.Owner.Knowledge.KnowsPower(power.Id));
        var rule = new CombatStrategyRule(power.Behavior, CombatRuleTarget.Self, CombatRuleCondition.Always);
        party.Owner.Knowledge.LearnCondition(CombatRuleCondition.Always);
        Assert.Throws<InvalidOperationException>(() => application.SetCombatStrategy(party.Owner, [rule]));

        Assert.True(application.StartTraining(party.Id, party.Leader!.Id, MasterId, lesson.Id));
        application.Update(20);
        application.SetCombatStrategy(party.Owner, [rule]);
        Assert.Equal(TrainingAvailability.PowerKnownByOtherHero, application.GetTrainingAvailability(other.Party.Id, other.Owner.Id, MasterId, lesson.Id));

        var json = JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch));
        var restored = SaveRestorer.Restore(JsonSerializer.Deserialize<SaveData>(json)!, application.World, application.Config,
            TestObjectMother.CreateMonster);
        var restoredOwner = restored.Parties.Get(party.Id).Owner!;
        Assert.Equal(rule, Assert.Single(restoredOwner.CombatStrategy));
        Assert.False(restored.Parties.Get(other.Party.Id).Owner!.Knowledge.KnowsPower(power.Id));
        Assert.True(restored.UnlearnPower(restoredOwner, power.Id));
    }

    [Fact]
    public void A_power_taught_by_two_masters_is_rejected()
    {
        var first = new MasterDefinition("m1", "Kaito", [HealTechnique]);
        var second = new MasterDefinition("m2", "Mira", [AlwaysTechnique, HealTechnique with { Id = "heal-2" }]);

        Assert.Throws<InvalidOperationException>(() => MasterRules.ValidateDistinctPowers([first, second]));
    }

    [Fact]
    public void Masters_may_teach_different_powers_and_share_conditions()
    {
        var first = new MasterDefinition("m1", "Kaito", [HealTechnique, AlwaysTechnique]);
        var second = new MasterDefinition("m2", "Mira", [AlwaysTechnique with { Id = "always-2" },
            new TechniqueDefinition("punch", TechniqueKind.Power, 10, 5, PowerId: "GoblinPunch")]);

        MasterRules.ValidateDistinctPowers([first, second]);
    }

    private sealed record Other(GameParty Party, Creature Owner);

    private static (GameApplication Application, GameParty Party, Other Other) CreateApplication(
        IReadOnlyList<TechniqueDefinition>? extraTechniques = null)
    {
        var master = new MasterDefinition(MasterId, "Master Kaito", [AlwaysTechnique, HealTechnique, .. extraTechniques ?? []]);
        var tiles = TestObjectMother.CreateWorld(new SequenceRandomSource()).Tiles
            .Select(tile => tile.Position == Origin
                ? tile with { Place = new PlaceDefinition("dojo", "Dojo", Origin, Masters: [master]) }
                : tile);
        var world = new WorldState(tiles, new SequenceRandomSource());
        var party = new GameParty("party-1", Origin, coins: 100);
        party.AddMember(TestObjectMother.CreateCreature("Ayla"));
        var otherParty = new GameParty("party-2", Origin, coins: 100);
        var otherOwner = TestObjectMother.CreateCreature("Bram");
        otherParty.AddMember(otherOwner);
        var application = new GameApplication(world, [party, otherParty],
            TestObjectMother.CreateGameConfig(encounterProbability: 0)
                with { SkillTests = SkillTestConfig.Default, Training = TwoTests },
            (template, _) => TestObjectMother.CreateMonster(template),
            new SequenceRandomSource(Enumerable.Repeat(100, 20).ToArray()),
            progressionRandomSource: new SequenceRandomSource());
        return (application, party, new Other(otherParty, otherOwner));
    }
}
