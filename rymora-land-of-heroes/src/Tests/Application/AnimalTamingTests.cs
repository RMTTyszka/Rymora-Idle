using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class AnimalTamingTests
{
    private const string Wolf = "wolf";
    private const string Bear = "bear";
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

    [Theory]
    [InlineData(100, Sex.Female)]
    [InlineData(0, Sex.Male)]
    public void A_tamed_animal_is_female_with_the_chance_of_the_config_and_male_otherwise(int femaleChancePercent, Sex expected)
    {
        var (app, party) = CreateApplication(femaleChancePercent: femaleChancePercent);

        app.StartTamingActivity(party.Id, party.Leader!.Id);
        app.Update(30);

        Assert.Equal(expected, party.Leader!.Companion!.Creature.Sex);
    }

    [Fact]
    public void An_animal_from_a_save_without_sex_gets_one_drawn_once_and_keeps_it()
    {
        var (app, party) = CreateApplication(femaleChancePercent: 100);
        party.Leader!.SetCompanion(new TamedAnimal(TestObjectMother.CreateLeveledMonster(new CreatureTemplate(Wolf, null, Wolf), 1), TerrainType.Plain));
        var withoutSex = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(app.CreateSaveData(DateTimeOffset.UnixEpoch)))!;

        var loaded = SaveRestorer.Restore(withoutSex, CreateWorld(1, [Wolf], null, false), app.Config, TestObjectMother.CreateLeveledMonster);
        Assert.Equal(Sex.Female, loaded.Parties.Get(party.Id).Leader!.Companion!.Creature.Sex);

        var saved = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(loaded.CreateSaveData(DateTimeOffset.UnixEpoch)))!;
        var never = app.Config with { Animals = app.Config.Animals with { FemaleChancePercent = 0 } };
        var reloaded = SaveRestorer.Restore(saved, CreateWorld(1, [Wolf], null, false), never, TestObjectMother.CreateLeveledMonster);

        Assert.Equal(Sex.Female, reloaded.Parties.Get(party.Id).Leader!.Companion!.Creature.Sex);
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
    public void Taming_is_unavailable_only_without_tamable_creatures_and_never_because_the_party_has_an_animal()
    {
        var (app, party) = CreateApplication(tamable: []);
        Assert.False(app.CanTame(party.Id, party.Leader!.Id));

        (app, party) = CreateApplication();
        party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 1);

        Assert.True(app.CanTame(party.Id, party.Leader!.Id));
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
        var (app, party) = CreateApplication(stable: true, progressPerLevel: 1);
        var hero = party.Leader!;

        Assert.True(app.BeginPlan(party.Id));
        Assert.True(app.AddPlanStep(party.Id, new PartyPlanStep(PartyPlanAction.Tame, HeroId: hero.Id)));
        Assert.True(app.AddPlanStep(party.Id, new PartyPlanStep(PartyPlanAction.TrainAnimal, Amount: 2, TargetId: nameof(SkillType.Parry), HeroId: hero.Id)));
        Assert.True(app.ExecutePlan(party.Id));
        for (var second = 0; second < 80; second++)
            app.Update(1);

        Assert.Equal(PartyPlanStatus.Completed, party.Plan!.Status);
        Assert.Equal(1, hero.Companion!.Level);
        Assert.True(hero.Companion.Creature.Skills[SkillType.Parry].Points >= 2);
    }

    [Fact]
    public void A_recorded_tame_replays_as_a_macro_action()
    {
        var (app, party) = CreateApplication();
        app.StartRecordingMacro(party.Id);
        app.StartTamingActivity(party.Id, party.Leader!.Id);
        app.Update(30);

        var macro = app.SaveRecordingMacro(party.Id, "Tame");
        var tame = macro.Actions.Last().Step;
        Assert.Equal((PartyPlanAction.Tame, party.Leader!.Id), (tame.Action, tame.HeroId));

        app.ReleaseAnimal(party.Id, party.Leader!.Id);
        app.AddMacroToProgram(party.Id, macro.Id, RepeatPolicy.Once);
        app.PlayProgram(party.Id);
        for (var second = 0; second < 40; second++)
            app.Update(1);

        Assert.NotNull(party.Leader!.Companion);
    }

    private static (HeroMoveRefusal, string?) Describe(HeroMoveCheck check) => (check.Refusal, check.BlockingPartyId);

    [Fact]
    public void A_full_training_bar_gives_the_animal_a_point_in_the_skill_or_attribute_trained_and_not_a_level()
    {
        var (app, party) = CreateApplication(stable: true, progressPerLevel: 1);
        var animal = party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 3);
        var strength = animal.Creature.Attributes[AttributeType.Strength].Points;

        Assert.True(app.StartAnimalTrainingActivity(party.Id, party.Leader!.Id, AnimalFocus.Of(AttributeType.Strength)));
        app.Update(10);

        var trained = party.Leader!.Companion!;
        Assert.Equal(strength + 1, trained.Creature.Attributes[AttributeType.Strength].Points);
        Assert.Equal((3, 0), (trained.Level, trained.TrainingProgress));
    }

    [Fact]
    public void Passed_tests_fill_the_bar_before_the_point_comes_and_the_bar_belongs_to_what_is_trained()
    {
        var (app, party) = CreateApplication(stable: true, progressPerLevel: 100_000);
        var animal = party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 1);
        var agility = animal.Creature.Attributes[AttributeType.Agility].Points;

        Assert.True(app.StartAnimalTrainingActivity(party.Id, party.Leader!.Id, AnimalFocus.Of(AttributeType.Agility)));
        app.Update(10);
        Assert.Equal(AnimalFocus.Of(AttributeType.Agility), party.Leader!.Companion!.Focus);
        Assert.True(party.Leader!.Companion!.TrainingProgress > 0);
        Assert.Equal(agility, party.Leader!.Companion!.Creature.Attributes[AttributeType.Agility].Points);

        var bar = party.Leader!.Companion!;
        Assert.Equal(bar.TrainingProgress, bar.ProgressOn(AnimalFocus.Of(AttributeType.Agility)));
        Assert.Equal(0, bar.ProgressOn(AnimalFocus.Of(SkillType.Parry)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(4, 1)]
    [InlineData(5, 1)]
    [InlineData(10, 2)]
    [InlineData(24, 4)]
    public void The_bar_needs_the_configured_progress_for_each_level_of_what_is_trained_and_at_least_one(int points, int level)
    {
        var (app, party) = CreateApplication(progressPerLevel: 500);
        var animal = party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 1);
        animal.Creature.Attributes[AttributeType.Strength].AddPoints(points - animal.Creature.Attributes[AttributeType.Strength].Points);

        Assert.Equal(500 * level, app.GetAnimalTrainingGoal(animal.Creature, AnimalFocus.Of(AttributeType.Strength)));
    }

    [Fact]
    public void Training_stops_when_the_animal_reaches_the_highest_level_and_is_unavailable_from_then()
    {
        var (app, party) = CreateApplication(stable: true, maxLevel: 3);
        var animal = party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 3);

        Assert.True(app.IsAtHighestLevel(animal));
        Assert.False(app.CanTrainAnimal(party.Id, party.Leader!.Id));
        Assert.False(app.StartAnimalTrainingActivity(party.Id, party.Leader!.Id, AnimalFocus.Of(SkillType.Parry)));
    }

    [Fact]
    public void An_animal_is_trained_only_at_a_house_with_a_stable_and_not_at_any_safe_place()
    {
        var (app, party) = CreateApplication();
        party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 1);

        Assert.False(app.CanTrainAnimal(party.Id, party.Leader!.Id));
        Assert.False(app.StartAnimalTrainingActivity(party.Id, party.Leader!.Id, AnimalFocus.Of(SkillType.Parry)));

        (app, party) = CreateApplication(safePlace: true);
        party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 1);
        Assert.False(app.CanTrainAnimal(party.Id, party.Leader!.Id));

        (app, party) = CreateApplication(stable: true);
        party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 1);
        Assert.True(app.CanTrainAnimal(party.Id, party.Leader!.Id));
    }

    [Fact]
    public void The_animal_drawn_follows_the_chances_the_terrain_gives_them()
    {
        var (app, party) = CreateApplication(tamable: [Wolf, Bear], tamableChances: new Dictionary<string, double> { [Wolf] = 0, [Bear] = 100 });

        Assert.True(app.StartTamingActivity(party.Id, party.Leader!.Id));
        app.Update(30);

        Assert.Equal(Bear, party.Leader!.Companion!.Creature.TemplateId);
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

    [Fact]
    public void The_combat_goes_on_while_the_animal_stands_even_with_every_hero_fallen()
    {
        var (app, party) = CreateApplication();
        party.Leader!.SetCompanionForTest(Wolf, TerrainType.Plain, 1);
        var combat = app.StartCombat(party.Id, new EncounterTemplate("e", "E", [new CreatureTemplate("Goblin")]));

        party.Leader!.TakeDamage(party.Leader!.MaxLife);
        combat.RunTurn(0.1f);
        Assert.Equal(CombatState.Ongoing, combat.State);

        party.Leader!.Companion!.Creature.TakeDamage(party.Leader!.Companion.Creature.MaxLife);
        combat.RunTurn(0.1f);
        Assert.Equal(CombatState.MonstersVictory, combat.State);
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
        var tamed = party.Leader!.SetCompanionForTest(Wolf, TerrainType.Forest, 4);
        party.Leader!.SetCompanion(tamed with { Focus = AnimalFocus.Of(SkillType.Parry), TrainingProgress = 40 });

        var save = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(app.CreateSaveData(DateTimeOffset.UnixEpoch)))!;
        var restored = SaveRestorer.Restore(save, CreateWorld(6, [Wolf], null, false), TestObjectMother.CreateGameConfig(), TestObjectMother.CreateLeveledMonster);

        var animal = restored.Parties.Get(party.Id).Leader!.Companion;
        Assert.NotNull(animal);
        Assert.Equal((4, TerrainType.Forest, AnimalFocus.Of(SkillType.Parry), 40), (animal.Level, animal.Terrain, animal.Focus, animal.TrainingProgress));
    }

    private static WorldState CreateWorld(int placeLevel, IReadOnlyList<string> tamable, IReadOnlyDictionary<string, double>? chances, bool safePlace)
    {
        var source = TestObjectMother.CreateWorld(new SequenceRandomSource(), huntingPositions: [Grove],
            hazardMaterials: new Dictionary<PartyActionType, HazardMaterials>
            {
                [PartyActionType.Hunt] = HazardMaterials.Everywhere([new MaterialItem("Leather I", 1, 1, "leather", MaterialKind.RawLeather)],
                    GatheringChances.Default)
            });
        return new WorldState(source.Tiles.Select(tile => tile.Position == Grove
            ? tile with
            {
                Terrain = tile.Terrain with { TamableCreatureIds = tamable, TamableChances = chances }, Zone = tile.Zone! with { Level = placeLevel },
                Place = safePlace ? new PlaceDefinition("grove", "Grove", Grove, IsSafe: true) : null
            }
            : tile), new FixedRandomSource(100), hazardMaterials: new Dictionary<PartyActionType, HazardMaterials>
            {
                [PartyActionType.Hunt] = HazardMaterials.Everywhere([new MaterialItem("Leather I", 1, 1, "leather", MaterialKind.RawLeather)],
                    GatheringChances.Default)
            });
    }

    private static (GameApplication App, GameParty Party) CreateApplication(
        int placeLevel = 1, IReadOnlyList<string>? tamable = null, int maxLevel = 20, float encounterProbability = 0, GameParty? otherParty = null, GameParty? thirdParty = null, bool hardTests = false,
        bool safePlace = false, int progressPerLevel = 500, IReadOnlyDictionary<string, double>? tamableChances = null, bool stable = false,
        int femaleChancePercent = 50)
    {
        var party = new GameParty("tamer", Grove);
        party.AddMember(TestObjectMother.CreateCreature("Tamer"));
        var config = TestObjectMother.CreateGameConfig(encounterProbability) with { Animals = new AnimalConfig(30, 10, maxLevel, progressPerLevel, femaleChancePercent) };
        if (hardTests)
        {
            config = config with { SkillTests = SkillTestConfig.Default };
        }

        var app = new GameApplication(CreateWorld(placeLevel, tamable ?? [Wolf], tamableChances, safePlace), new[] { party, otherParty, thirdParty }.OfType<GameParty>(), config, TestObjectMother.CreateLeveledMonster,
            new FixedRandomSource(hardTests ? 1 : 100), houseTypes: [new HouseType("villa", "Villa", 1, 1, [HousePart.Carpentry], 0, 0, false, true, 0)]);
        if (stable)
        {
            app.World.RestoreHouse(new PlayerHouse(Grove, null, "villa"));
        }

        return (app, party);
    }
}

internal static class AnimalTestExtensions
{
    public static TamedAnimal SetCompanionForTest(this Creature hero, string creatureId, TerrainType terrain, int level)
    {
        var animal = new TamedAnimal(TestObjectMother.CreateLeveledMonster(new CreatureTemplate(creatureId, null, creatureId), level), terrain);
        hero.SetCompanion(animal);
        return animal;
    }
}
