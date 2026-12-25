using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class AnimalTamingTests
{
    private const string Wolf = "wolf";
    private static readonly TilePosition Grove = new(0, 0);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 1)]
    [InlineData(4, 2)]
    [InlineData(7, 3)]
    [InlineData(20, 10)]
    public void A_tamed_animal_has_half_of_the_place_level_rounded_down_and_never_less_than_one(int placeLevel, int animalLevel)
    {
        var (app, _) = CreateApplication(placeLevel: placeLevel);

        Assert.Equal(animalLevel, app.GetTamedAnimalLevel(Grove));
    }

    [Fact]
    public void Taming_tests_animal_taming_with_charisma()
    {
        Assert.Equal(AttributeType.Charisma, SkillTestConfig.Default.GetAttribute(SkillType.AnimalTaming));
    }

    [Fact]
    public void A_passed_taming_test_gives_the_hero_an_animal_of_the_terrain_and_ends_the_action()
    {
        var (app, party) = CreateApplication(placeLevel: 6);

        Assert.True(app.StartTamingActivity(party.Id, party.Leader!.Id));
        app.Update(30);

        var animal = party.Leader!.Companion;
        Assert.NotNull(animal);
        Assert.Equal((3, TerrainType.Plain, Wolf), (animal.Level, animal.Terrain, animal.Creature.TemplateId));
        Assert.True(party.ActionQueue.IsIdle);
    }

    [Fact]
    public void Taming_is_unavailable_without_tamable_creatures_on_the_terrain_and_while_the_party_has_an_animal()
    {
        var (app, party) = CreateApplication(tamable: []);
        Assert.False(app.CanTame(party.Id, party.Leader!.Id));

        (app, party) = CreateApplication();
        Assert.True(app.CanTame(party.Id, party.Leader!.Id));
        party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 1);

        Assert.False(app.CanTame(party.Id, party.Leader!.Id));
        Assert.False(app.StartTamingActivity(party.Id, party.Leader!.Id));
    }

    [Fact]
    public void Releasing_the_animal_frees_the_party_to_tame_another()
    {
        var (app, party) = CreateApplication();
        party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 1);

        Assert.True(app.ReleaseAnimal(party.Id, party.Leader!.Id));

        Assert.Null(party.Leader!.Companion);
        Assert.True(app.CanTame(party.Id, party.Leader!.Id));
    }

    [Fact]
    public void A_party_holds_one_animal_even_when_the_animal_is_in_the_hands_of_another_hero()
    {
        var (app, party) = CreateApplication();
        var second = TestObjectMother.CreateCreature("Second");
        party.AddMember(second);
        party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 1);

        Assert.False(app.CanTame(party.Id, second.Id));
        Assert.True(app.GiveAnimal(party.Id, party.Leader!, party.Id, second));
        Assert.Null(party.Leader!.Companion);
        Assert.NotNull(second.Companion);
    }

    [Fact]
    public void An_animal_can_be_given_to_a_hero_of_another_party_at_the_same_place_that_has_none()
    {
        var other = new GameParty("other", Grove);
        var (app, party) = CreateApplication(otherParty: other);
        var receiver = TestObjectMother.CreateCreature("Receiver");
        other.AddMember(receiver);
        party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 1);

        Assert.True(app.GiveAnimal(party.Id, party.Leader!, other.Id, receiver));

        Assert.Null(party.Leader!.Companion);
        Assert.Equal(Wolf, receiver.Companion!.Creature.TemplateId);
    }

    [Fact]
    public void An_animal_is_refused_by_a_party_that_has_one_and_by_a_party_at_another_place()
    {
        var other = new GameParty("other", Grove);
        var far = new GameParty("far", new TilePosition(1, 0));
        var (app, party) = CreateApplication(otherParty: other, thirdParty: far);
        var keeper = TestObjectMother.CreateCreature("Keeper");
        var stranger = TestObjectMother.CreateCreature("Stranger");
        other.AddMember(keeper);
        far.AddMember(stranger);
        keeper.SetCompanionForTest(Wolf, TerrainType.Plain, 1);
        party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 1);
        var second = TestObjectMother.CreateCreature("Second");
        other.AddMember(second);

        Assert.Equal((HeroMoveRefusal.AnimalLimit, other.Id), Describe(app.CheckAnimalMove(party.Id, party.Leader!, other.Id, second)));
        Assert.Equal(HeroMoveRefusal.DifferentLocation, app.CheckAnimalMove(party.Id, party.Leader!, far.Id, stranger).Refusal);
        Assert.False(app.GiveAnimal(party.Id, party.Leader!, far.Id, stranger));
    }

    [Fact]
    public void A_failed_taming_cycle_starts_over_and_the_action_goes_on()
    {
        var (app, party) = CreateApplication(hardTests: true);

        Assert.True(app.StartTamingActivity(party.Id, party.Leader!.Id));
        app.Update(65);

        Assert.Null(party.Leader!.Companion);
        Assert.False(party.ActionQueue.IsIdle);
    }

    [Fact]
    public void A_plan_step_to_tame_ends_with_the_animal_and_lets_the_next_step_run()
    {
        var (app, party) = CreateApplication();
        var hero = party.Leader!;

        Assert.True(app.BeginPlan(party.Id));
        Assert.True(app.AddPlanStep(party.Id, new PartyPlanStep(PartyPlanAction.Tame, HeroId: hero.Id)));
        Assert.True(app.AddPlanStep(party.Id, new PartyPlanStep(PartyPlanAction.TrainAnimal, Amount: 2, HeroId: hero.Id)));
        Assert.True(app.ExecutePlan(party.Id));
        for (var second = 0; second < 80; second++)
            app.Update(1);

        Assert.Equal(PartyPlanStatus.Completed, party.Plan!.Status);
        Assert.Equal(3, hero.Companion!.Level);
    }

    [Fact]
    public void A_recorded_tame_replays_as_a_macro_action()
    {
        var (app, party) = CreateApplication();
        app.StartRecordingMacro(party.Id);
        app.StartTamingActivity(party.Id, party.Leader!.Id);
        app.Update(30);

        var macro = app.SaveRecordingMacro(party.Id, "Tame");
        var tame = Assert.IsType<GatherMacroAction>(macro.Actions.Last());
        Assert.Equal((MacroActionKind.Tame, party.Leader!.Id), (tame.Kind, tame.HeroId));

        app.ReleaseAnimal(party.Id, party.Leader!.Id);
        app.AddMacroToProgram(party.Id, macro.Id, RepeatPolicy.Once);
        app.PlayProgram(party.Id);
        for (var second = 0; second < 40; second++)
            app.Update(1);

        Assert.NotNull(party.Leader!.Companion);
    }

    private static (HeroMoveRefusal, string?) Describe(HeroMoveCheck check) => (check.Refusal, check.BlockingPartyId);

    [Fact]
    public void Training_raises_the_animal_one_level_for_each_passed_test_up_to_the_highest_level()
    {
        var (app, party) = CreateApplication(maxLevel: 3);
        party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 1);

        Assert.True(app.StartAnimalTrainingActivity(party.Id, party.Leader!.Id));
        app.Update(10);
        Assert.Equal(2, party.Leader!.Companion!.Level);
        app.Update(10);

        Assert.Equal(3, party.Leader!.Companion!.Level);
        Assert.True(party.ActionQueue.IsIdle);
        Assert.False(app.CanTrainAnimal(party.Id, party.Leader!.Id));
    }

    [Fact]
    public void The_animal_fights_beside_the_heroes_without_taking_a_hero_seat()
    {
        var (app, party) = CreateApplication();
        party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 1);

        var combat = app.StartCombat(party.Id, new EncounterTemplate("e", "E", [new CreatureTemplate("Goblin")]));

        Assert.Equal(new[] { false, true }, combat.Heroes.Select(combatant => combatant.IsCompanion));
        Assert.Single(party.Members);
    }

    [Theory]
    [InlineData(TerrainType.Plain, 1, 1, true)]
    [InlineData(TerrainType.Plain, 2, 1, true)]
    [InlineData(TerrainType.Plain, 1, 2, false)]
    [InlineData(TerrainType.Forest, 5, 1, false)]
    public void An_animal_blocks_the_encounters_of_its_terrain_only_when_it_is_at_least_the_place_level(
        TerrainType animalTerrain, int animalLevel, int placeLevel, bool blocks)
    {
        var (app, party) = CreateApplication(placeLevel: placeLevel, encounterProbability: 100);
        party.Leader!.SetCompanionForTest(Wolf, animalTerrain, animalLevel);

        app.StartGatheringActivity(party.Id, party.Leader!.Id, PartyActionType.Hunt, null);
        app.Update(5);

        Assert.Equal(!blocks, party.IsInCombat);
    }

    [Fact]
    public void Without_an_animal_the_same_gathering_meets_encounters()
    {
        var (app, party) = CreateApplication(encounterProbability: 100);

        app.StartGatheringActivity(party.Id, party.Leader!.Id, PartyActionType.Hunt, null);
        app.Update(5);

        Assert.True(party.IsInCombat);
    }

    [Fact]
    public void A_hero_takes_the_animal_along_to_another_party_that_has_none()
    {
        var other = new GameParty("other", Grove);
        var (app, party) = CreateApplication(otherParty: other);
        var traveler = TestObjectMother.CreateCreature("Traveler");
        party.AddMember(traveler);
        traveler.SetCompanionForTest(Wolf, TerrainType.Plain, 1);

        Assert.True(app.MoveHero(party.Id, traveler, other.Id));

        Assert.Same(traveler, other.AnimalOwner);
    }

    [Fact]
    public void A_hero_with_an_animal_cannot_join_a_party_that_already_has_one()
    {
        var other = new GameParty("other", Grove);
        var (app, party) = CreateApplication(otherParty: other);
        var traveler = TestObjectMother.CreateCreature("Traveler");
        party.AddMember(traveler);
        traveler.SetCompanionForTest(Wolf, TerrainType.Plain, 1);
        var keeper = TestObjectMother.CreateCreature("Keeper");
        other.AddMember(keeper);
        keeper.SetCompanionForTest(Wolf, TerrainType.Forest, 1);

        var check = app.CheckHeroMove(party.Id, traveler, other.Id);

        Assert.Equal((HeroMoveRefusal.AnimalLimit, other.Id), (check.Refusal, check.BlockingPartyId));
        Assert.False(app.MoveHero(party.Id, traveler, other.Id));
    }

    [Fact]
    public void The_animal_survives_a_save_with_its_level_and_terrain()
    {
        var (app, party) = CreateApplication();
        party.Leader!.SetCompanionForTest(Wolf, TerrainType.Forest, 4);

        var save = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(app.CreateSaveData(DateTimeOffset.UnixEpoch)))!;
        var restored = SaveRestorer.Restore(save, CreateWorld(6, [Wolf]), TestObjectMother.CreateGameConfig(), TestObjectMother.CreateLeveledMonster);

        var animal = restored.Parties.Get(party.Id).Leader!.Companion;
        Assert.NotNull(animal);
        Assert.Equal((4, TerrainType.Forest), (animal.Level, animal.Terrain));
    }

    private static WorldState CreateWorld(int placeLevel, IReadOnlyList<string> tamable)
    {
        var source = TestObjectMother.CreateWorld(new SequenceRandomSource(), huntingPositions: [Grove],
            hazardMaterials: new Dictionary<PartyActionType, HazardMaterials>
            {
                [PartyActionType.Hunt] = HazardMaterials.Everywhere([new MaterialItem("Leather I", 1, 1, "leather", MaterialKind.RawLeather)],
                    GatheringChances.Default)
            });
        return new WorldState(source.Tiles.Select(tile => tile.Position == Grove
            ? tile with { Terrain = tile.Terrain with { TamableCreatureIds = tamable }, Zone = tile.Zone! with { Level = placeLevel } }
            : tile), new FixedRandomSource(100), hazardMaterials: new Dictionary<PartyActionType, HazardMaterials>
            {
                [PartyActionType.Hunt] = HazardMaterials.Everywhere([new MaterialItem("Leather I", 1, 1, "leather", MaterialKind.RawLeather)],
                    GatheringChances.Default)
            });
    }

    private static (GameApplication App, GameParty Party) CreateApplication(
        int placeLevel = 1, IReadOnlyList<string>? tamable = null, int maxLevel = 20, float encounterProbability = 0, GameParty? otherParty = null, GameParty? thirdParty = null, bool hardTests = false)
    {
        var party = new GameParty("tamer", Grove);
        party.AddMember(TestObjectMother.CreateCreature("Tamer"));
        var config = TestObjectMother.CreateGameConfig(encounterProbability) with { Animals = new AnimalConfig(30, 10, maxLevel) };
        if (hardTests)
        {
            config = config with { SkillTests = SkillTestConfig.Default };
        }

        var app = new GameApplication(CreateWorld(placeLevel, tamable ?? [Wolf]), new[] { party, otherParty, thirdParty }.OfType<GameParty>(), config, TestObjectMother.CreateLeveledMonster,
            new FixedRandomSource(hardTests ? 1 : 100));
        return (app, party);
    }
}

internal static class AnimalTestExtensions
{
    public static void SetCompanionForTest(this Creature hero, string creatureId, TerrainType terrain, int level) =>
        hero.SetCompanion(new TamedAnimal(
            TestObjectMother.CreateLeveledMonster(new CreatureTemplate(creatureId, null, creatureId), level), terrain));
}
