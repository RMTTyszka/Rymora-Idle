using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.Training;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class HeroTrainingTests
{
    private const string MasterId = "master-1";
    private static readonly TilePosition Origin = new(0, 0);
    private static readonly TechniqueDefinition AlwaysTechnique =
        new("always", TechniqueKind.Condition, Price: 30, TrainingSeconds: 10, Condition: CombatRuleCondition.Always);
    private static readonly TechniqueDefinition HealTechnique =
        new("heal", TechniqueKind.Power, Price: 80, TrainingSeconds: 20, PowerId: "Heal");
    private static readonly TechniqueDefinition QuarterTechnique =
        new("quarter", TechniqueKind.LifePercent, Price: 500, TrainingSeconds: 5, LifePercent: 25);

    [Fact]
    public void Owner_pays_up_front_and_learns_the_technique_when_the_training_time_ends()
    {
        var (application, party, owner) = CreateApplication(coins: 100);

        Assert.True(application.StartTraining(party.Id, MasterId, AlwaysTechnique.Id));
        Assert.Equal(70, party.Coins);
        Assert.True(party.IsTraining);

        application.Update(9);
        Assert.False(owner.Knowledge.KnowsCondition(CombatRuleCondition.Always));

        application.Update(1);
        application.Update(0);

        Assert.True(owner.Knowledge.KnowsCondition(CombatRuleCondition.Always));
        Assert.False(party.IsTraining);
        Assert.Contains(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.TrainingStarted && entry.Coins == 30);
        Assert.Contains(application.ActivityHistory.Entries, entry => entry.Kind == ActivityEventKind.TrainingCompleted && entry.Subject == "Mestre Kaito");
    }

    [Fact]
    public void Only_the_owner_learns_when_the_whole_group_trains()
    {
        var (application, party, owner) = CreateApplication(coins: 100);
        var companion = TestObjectMother.CreateCreature("Bram");
        party.AddMember(companion);

        application.StartTraining(party.Id, MasterId, HealTechnique.Id);
        application.Update(20);
        application.Update(0);

        Assert.True(owner.Knowledge.KnowsPower("Heal"));
        Assert.False(companion.Knowledge.KnowsPower("Heal"));
    }

    [Fact]
    public void Training_reports_why_a_technique_cannot_be_learned()
    {
        var (application, party, owner) = CreateApplication(coins: 100);
        owner.Knowledge.LearnCondition(CombatRuleCondition.Always);

        Assert.Equal(TrainingAvailability.AlreadyKnown, application.GetTrainingAvailability(party.Id, MasterId, AlwaysTechnique.Id));
        Assert.Equal(TrainingAvailability.NotEnoughCoins, application.GetTrainingAvailability(party.Id, MasterId, QuarterTechnique.Id));
        Assert.Equal(TrainingAvailability.Unavailable, application.GetTrainingAvailability(party.Id, MasterId, "missing"));
        Assert.Equal(TrainingAvailability.Unavailable, application.GetTrainingAvailability(party.Id, "missing", AlwaysTechnique.Id));
        Assert.False(application.StartTraining(party.Id, MasterId, QuarterTechnique.Id));
        Assert.Equal(100, party.Coins);
    }

    [Fact]
    public void Group_without_its_owner_cannot_train()
    {
        var (application, party, owner) = CreateApplication(coins: 100);
        party.AddMember(TestObjectMother.CreateCreature("Bram"));
        party.RemoveMember(owner);

        Assert.Equal(TrainingAvailability.OwnerAbsent, application.GetTrainingAvailability(party.Id, MasterId, AlwaysTechnique.Id));
    }

    [Fact]
    public void Training_cannot_be_stopped_or_replaced_by_another_activity()
    {
        var otherParty = new GameParty("party-2", Origin);
        otherParty.AddMember(TestObjectMother.CreateCreature("Bram"));
        var (application, party, owner) = CreateApplication(coins: 100, otherParties: otherParty);
        application.StartTraining(party.Id, MasterId, AlwaysTechnique.Id);

        application.StopActivity(party.Id);
        Assert.False(application.StartTravelActivity(party.Id, new TilePosition(1, 0)));
        Assert.False(application.StartExplorationActivity(party.Id));
        Assert.False(application.StartTraining(party.Id, MasterId, HealTechnique.Id));
        Assert.False(application.MoveHero(party.Id, owner, otherParty.Id));

        Assert.True(party.IsTraining);
        Assert.Equal(70, party.Coins);
    }

    [Fact]
    public void Group_is_safe_from_encounters_while_training()
    {
        var (application, party, _) = CreateApplication(coins: 100, encounterProbability: 100);

        application.StartTraining(party.Id, MasterId, HealTechnique.Id);
        for (var second = 0; second < 20; second++)
        {
            application.Update(1);
        }

        Assert.False(party.IsInCombat);
        Assert.Empty(application.ActiveCombats);
    }

    [Fact]
    public void Training_in_progress_survives_a_save_and_finishes_after_loading()
    {
        var (application, party, _) = CreateApplication(coins: 100);
        application.StartTraining(party.Id, MasterId, AlwaysTechnique.Id);
        application.Update(4);

        var json = JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch));
        var restored = SaveRestorer.Restore(JsonSerializer.Deserialize<SaveData>(json)!, application.World, application.Config,
            TestObjectMother.CreateMonster);
        var restoredParty = restored.Parties.Get(party.Id);
        Assert.True(restoredParty.IsTraining);

        restored.Update(6);
        restored.Update(0);

        Assert.True(restoredParty.Owner!.Knowledge.KnowsCondition(CombatRuleCondition.Always));
        Assert.Equal(70, restoredParty.Coins);
    }

    [Fact]
    public void Higher_lore_makes_the_owner_learn_faster()
    {
        var (application, party, owner) = CreateApplication(coins: 100, speedPerLoreLevel: 0.25f);
        owner.Skills[SkillType.Lore].AddPoints(15);

        Assert.Equal(2, application.GetTrainingSpeed(party.Id));
        Assert.Equal(5, application.GetTrainingSeconds(party.Id, AlwaysTechnique));

        application.StartTraining(party.Id, MasterId, AlwaysTechnique.Id);
        application.Update(4.9f);
        Assert.False(owner.Knowledge.KnowsCondition(CombatRuleCondition.Always));

        application.Update(0.1f);
        application.Update(0);
        Assert.True(owner.Knowledge.KnowsCondition(CombatRuleCondition.Always));
    }

    [Fact]
    public void Training_takes_the_full_time_when_lore_has_no_effect()
    {
        var (application, party, _) = CreateApplication(coins: 100, speedPerLoreLevel: 0);

        Assert.Equal(1, application.GetTrainingSpeed(party.Id));
        Assert.Equal(HealTechnique.TrainingSeconds, application.GetTrainingSeconds(party.Id, HealTechnique));
    }

    [Fact]
    public void Group_without_its_owner_trains_at_normal_speed()
    {
        var (application, party, owner) = CreateApplication(coins: 100, speedPerLoreLevel: 0.25f);
        party.AddMember(TestObjectMother.CreateCreature("Bram"));
        party.RemoveMember(owner);

        Assert.Equal(1, application.GetTrainingSpeed(party.Id));
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    public void Training_speed_per_lore_level_must_be_non_negative(float speedPerLoreLevel)
    {
        var config = TestObjectMother.CreateGameConfig() with { Training = new TrainingConfig(speedPerLoreLevel) };

        Assert.Throws<ArgumentOutOfRangeException>(config.Validate);
    }

    [Fact]
    public void Master_teaching_an_unknown_power_is_rejected()
    {
        var master = new MasterDefinition(MasterId, "Mestre Kaito", [HealTechnique with { PowerId = "missing" }]);

        Assert.Throws<InvalidOperationException>(() => master.Validate(PowerCatalog.Default));
    }

    [Fact]
    public void Technique_must_describe_exactly_what_it_teaches()
    {
        Assert.True(AlwaysTechnique.IsValid());
        Assert.False((AlwaysTechnique with { PowerId = "Heal" }).IsValid());
        Assert.False((QuarterTechnique with { LifePercent = 120 }).IsValid());
        Assert.False((HealTechnique with { TrainingSeconds = 0 }).IsValid());
        Assert.False((HealTechnique with { Price = -1 }).IsValid());
    }

    private static (GameApplication Application, GameParty Party, Creature Owner) CreateApplication(
        long coins, float encounterProbability = 0, float speedPerLoreLevel = 0, params GameParty[] otherParties)
    {
        var master = new MasterDefinition(MasterId, "Mestre Kaito", [AlwaysTechnique, HealTechnique, QuarterTechnique]);
        var tiles = TestObjectMother.CreateWorld(new SequenceRandomSource()).Tiles
            .Select(tile => tile.Position == Origin
                ? tile with { Place = new PlaceDefinition("dojo", "Dojo", Origin, Masters: [master]) }
                : tile);
        var world = new WorldState(tiles, new SequenceRandomSource());
        var party = new GameParty("party-1", Origin, coins: coins);
        var owner = TestObjectMother.CreateCreature("Ayla");
        party.AddMember(owner);
        var application = new GameApplication(world, [party, .. otherParties],
            TestObjectMother.CreateGameConfig(encounterProbability: encounterProbability)
                with { Training = new TrainingConfig(speedPerLoreLevel) },
            (template, _) => TestObjectMother.CreateMonster(template));
        return (application, party, owner);
    }
}
