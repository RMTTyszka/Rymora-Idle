using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>Animal Taming: taming an animal, training it, letting it go, and what it does for the party it travels with.</summary>
public sealed partial class GameApplication
{
    /// <summary>The level of an animal tamed at <paramref name="position"/>: half of the place level, rounded down, never below 1.</summary>
    public int GetTamedAnimalLevel(TilePosition position) => Math.Max(1, World.GetLocationLevel(position) / 2);

    /// <summary>Whether hero <paramref name="heroId"/> can try to tame an animal where the party stands.</summary>
    public bool CanTame(string partyId, string heroId)
    {
        var party = Parties.Get(partyId);
        return CanStartLocalActivity(party) && FindLivingMember(party, heroId) is not null && !party.IsAnimalOwned
            && CanTameAt(party.Position);
    }

    /// <summary>Whether hero <paramref name="heroId"/> can train their animal where the party stands.</summary>
    public bool CanTrainAnimal(string partyId, string heroId)
    {
        var party = Parties.Get(partyId);
        return CanStartLocalActivity(party) && FindLivingMember(party, heroId) is { Companion: { } animal } && !IsAtHighestLevel(animal)
            && CanTrainAt(party.Position);
    }

    /// <summary>Whether the level of the animal has reached the highest an animal can have, where training stops.</summary>
    public bool IsAtHighestLevel(TamedAnimal animal) => animal.Level >= Config.Animals.MaxLevel;

    /// <summary>The level of the skill or attribute <paramref name="focus"/> of <paramref name="animal"/>, at least the first level.</summary>
    public int GetAnimalTrainingLevel(Creature animal, AnimalFocus focus) =>
        (int)Math.Max(SkillTestConfig.FirstLevel, MathF.Floor(focus.StatOf(animal).Points / Config.SkillTests.StatGain.PointsPerChallengeLevel));

    /// <summary>The progress the bar of <paramref name="focus"/> needs to give the animal a point: the configured amount for each level of that stat.</summary>
    public int GetAnimalTrainingGoal(Creature animal, AnimalFocus focus) => Config.Animals.ProgressPerLevel * GetAnimalTrainingLevel(animal, focus);

    /// <summary>The hero tries to tame an animal of the terrain until one is tamed or the action is stopped.</summary>
    public bool StartTamingActivity(string partyId, string heroId, bool cautious = false)
    {
        if (!CanTame(partyId, heroId))
        {
            return false;
        }

        ClearActionQueueForManualAction(partyId);
        var party = Parties.Get(partyId);
        party.ActionQueue.Enqueue(CreateAnimalRequest(party, PartyActionType.Tame, heroId, cautious));
        return true;
    }

    /// <summary>The hero trains the <paramref name="focus"/> of their animal until the action is stopped. Only a safe place allows it.</summary>
    public bool StartAnimalTrainingActivity(string partyId, string heroId, AnimalFocus focus)
    {
        if (!CanTrainAnimal(partyId, heroId))
        {
            return false;
        }

        ClearActionQueueForManualAction(partyId);
        var party = Parties.Get(partyId);
        party.ActionQueue.Enqueue(CreateAnimalRequest(party, PartyActionType.TrainAnimal, heroId, focusId: focus.Id));
        return true;
    }

    /// <summary>
    /// A request to tame (one animal) or to train the <paramref name="focusId"/> of the animal (<paramref name="points"/> points, or until
    /// stopped when 0). A macro names its action by <paramref name="automationActionId"/>; one started by hand while recording is recorded.
    /// </summary>
    private PartyActionRequest CreateAnimalRequest(GameParty party, PartyActionType action, string heroId, bool cautious = false, int points = 0,
        string? automationActionId = null, string? focusId = null)
    {
        var count = action == PartyActionType.Tame ? 1 : points;
        return new PartyActionRequest(action,
            count > 0 ? PartyActionEndType.ByCount : PartyActionEndType.UntilStopped,
            action == PartyActionType.Tame ? Config.Animals.TamingActionTime : Config.Animals.TrainingActionTime,
            LimitCount: count > 0 ? count : null, AutomationActionId: automationActionId,
            RecordingId: automationActionId is null ? party.Automation.Recording?.Id : null, Cautious: cautious, ItemId: focusId, HeroId: heroId);
    }

    /// <summary>The request a macro action to tame or train makes, or null when the program had to stop because it can't be done.</summary>
    private PartyActionRequest? CreateAnimalRequestForAutomationAction(GameParty party, GatherMacroAction action, string executionId)
    {
        var heroId = HeroIdOrLeader(party, action.HeroId);
        var type = AnimalAction.ActionOf(action.Kind);
        var possible = FindLivingMember(party, heroId) is { } hero
            && (type == PartyActionType.Tame
                ? !party.IsAnimalOwned && CanTameAt(party.Position)
                : hero.Companion is { } animal && !IsAtHighestLevel(animal) && AnimalFocus.TryParse(action.ItemId, out _) && CanTrainAt(party.Position));
        if (!possible)
        {
            party.Automation.Runner.Fail(type == PartyActionType.Tame
                ? "The party can't tame an animal here: it has one already, or the terrain has none to tame."
                : "The hero can't train an animal here: there is none, it is at the highest level, the skill or attribute to train is unknown, or the place is not safe.");
            return null;
        }

        return CreateAnimalRequest(party, type, heroId!, action.Cautious, points: 1, automationActionId: executionId, focusId: action.ItemId);
    }

    /// <summary>Lets the animal of hero <paramref name="heroId"/> go for good. The party must not be busy.</summary>
    public bool ReleaseAnimal(string partyId, string heroId)
    {
        var party = Parties.Get(partyId);
        if (!party.CanRunMapActions || party.IsTraveling || party.IsTraining
            || party.Members.FirstOrDefault(member => member.Id == heroId) is not { Companion: { } animal } hero)
        {
            return false;
        }

        ClearActionQueueForManualAction(partyId);
        hero.SetCompanion(null);
        RecordActivity(party, ActivityEventKind.AnimalReleased, subject: animal.Creature.Name, actor: hero);
        return true;
    }

    /// <summary>
    /// Why the animal of <paramref name="from"/> can't go to <paramref name="to"/>, who may be in another party: same rules as moving a hero
    /// (the parties must be at the same location and neither can be in combat, traveling or training), and the party that receives
    /// the animal can't already have one.
    /// </summary>
    public HeroMoveCheck CheckAnimalMove(string sourcePartyId, Creature from, string targetPartyId, Creature to)
    {
        if (from == to || from.Companion is null || to.Companion is not null || !Parties.TryGet(sourcePartyId, out var source)
            || !Parties.TryGet(targetPartyId, out var target) || !source.Members.Contains(from) || !target.Members.Contains(to))
        {
            return new HeroMoveCheck(HeroMoveRefusal.Invalid, null);
        }

        if (source != target && source.Position != target.Position)
        {
            return new HeroMoveCheck(HeroMoveRefusal.DifferentLocation, null);
        }

        return BusyRefusal(source) is { } sourceBusy ? new HeroMoveCheck(sourceBusy, source.Id)
            : BusyRefusal(target) is { } targetBusy ? new HeroMoveCheck(targetBusy, target.Id)
            : source != target && target.IsAnimalOwned ? new HeroMoveCheck(HeroMoveRefusal.AnimalLimit, target.Id)
            : new HeroMoveCheck(HeroMoveRefusal.None, null);
    }

    /// <summary>Hands the animal of <paramref name="from"/> to <paramref name="to"/>, in the same party or another, when <see cref="CheckAnimalMove"/> allows it.</summary>
    public bool GiveAnimal(string sourcePartyId, Creature from, string targetPartyId, Creature to)
    {
        if (CheckAnimalMove(sourcePartyId, from, targetPartyId, to).Refusal != HeroMoveRefusal.None)
        {
            return false;
        }

        var animal = from.Companion!;
        from.SetCompanion(null);
        to.SetCompanion(animal);
        return true;
    }

    /// <summary>Whether the terrain where <paramref name="position"/> lies has animals to tame and the place has a level to tame them at.</summary>
    public bool IsTamingAvailableAt(TilePosition position) => CanTameAt(position);

    /// <summary>Whether <paramref name="position"/> is a safe place, the only kind where an animal is trained.</summary>
    public bool CanTrainAt(TilePosition position) => World.IsSafe(position);

    private bool CanTameAt(TilePosition position) => World.GetTerrain(position).AllowsTaming && World.GetZone(position) is not null;

    /// <summary>
    /// Runs the cycles of a Tame or Train animal action: every cycle ends in a test of the hero's Animal Taming. A cycle that fails starts
    /// over; a cycle that passes counts, and the action ends when it has what it came for.
    /// </summary>
    private void AdvanceAnimalAction(GameParty party, PartyActionState state, float deltaTime)
    {
        var request = state.Request;
        var isTaming = request.ActionType == PartyActionType.Tame;
        AnimalFocus focus = default;
        if (ActingHero(party, request) is not { IsAlive: true } hero
            || (isTaming ? party.IsAnimalOwned || !CanTameAt(party.Position)
                : hero.Companion is null || !CanTrainAt(party.Position) || !AnimalFocus.TryParse(request.AnimalFocusId, out focus)))
        {
            FailAutomationIfCurrentActionIsAutomated(party, state, "The animal action can no longer be done.");
            party.ActionQueue.Clear();
            return;
        }

        while (true)
        {
            var speed = isTaming ? GetCautiousSpeed(party, state, party.Position) : 1;
            var elapsed = Math.Min(deltaTime, Math.Max(0, state.CurrentDuration - state.CurrentTime) / speed);
            state.AddProgress(elapsed, speed);
            deltaTime -= elapsed;
            if (!state.IsReadyToExecute)
            {
                return;
            }

            if (isTaming ? AttemptTaming(party, hero) : AttemptTraining(party, hero, focus))
            {
                GetRecordingForAction(party, request)?.RecordAnimalCycles(party.Position, AnimalAction.MacroKindOf(request.ActionType),
                    request.AnimalFocusId, 1, request.Cautious, hero.Id);
                state.MarkExecuted();
                if (isTaming || state.IsComplete() || IsAtHighestLevel(hero.Companion!))
                {
                    FinishCurrentAction(party);
                    return;
                }
            }
            else
            {
                state.RestartCycle();
            }

            if (isTaming && RollGatheringAmbush(party, state.CurrentDuration, request.Cautious) is { } ambush)
            {
                StartCombat(party.Id, DrawCreatures(party, ambush), EncounterContext.Travel);
                return;
            }
        }
    }

    /// <summary>Ends the current action and tells the plan and the program that run it.</summary>
    private void FinishCurrentAction(GameParty party)
    {
        var completed = party.ActionQueue.CompleteCurrent();
        CompletePlanStep(party);
        NotifyAutomationActionCompleted(party, completed);
    }

    /// <summary>One cycle of taming. Returns whether an animal was tamed.</summary>
    private bool AttemptTaming(GameParty party, Creature hero)
    {
        var level = GetTamedAnimalLevel(party.Position);
        if (!PassesAnimalTest(party, hero, level, Config.Animals.TamingActionTime))
        {
            RecordActivity(party, ActivityEventKind.AnimalTamingFailed, actor: hero);
            return false;
        }

        var terrain = World.GetTerrain(party.Position);
        var id = DrawTamableCreature(party, terrain);
        var animal = _monsterFactory(new CreatureTemplate(id, null, id), level);
        hero.SetCompanion(new TamedAnimal(animal, terrain.Type));
        RecordActivity(party, ActivityEventKind.AnimalTamed, subject: animal.Name, level: level, actor: hero);
        return true;
    }

    /// <summary>
    /// One cycle of training: Animal Taming against the level of the animal, as a lesson with a master tests Lore. What the total
    /// went past the difficulty fills the bar of <paramref name="focus"/>, and a full bar gives the animal a point in it and starts
    /// over. Returns whether the animal gained a point.
    /// </summary>
    private bool AttemptTraining(GameParty party, Creature hero, AnimalFocus focus)
    {
        var animal = hero.Companion!;
        var test = _skillTests.Roll(hero, SkillType.AnimalTaming, animal.Level, RollKind.Training, CreateRollRecorder(party), animal.Creature.Name);
        var progress = animal.ProgressOn(focus) + TrainingConfig.GetProgress(test);
        if (progress < GetAnimalTrainingGoal(animal.Creature, focus))
        {
            hero.SetCompanion(animal with { Focus = focus, TrainingProgress = progress });
            return false;
        }

        focus.StatOf(animal.Creature).AddPoints(1);
        hero.SetCompanion(animal with { Focus = focus, TrainingProgress = 0 });
        RecordActivity(party, ActivityEventKind.AnimalTrained, subject: $"{animal.Creature.Name}: {focus.Id}", actor: hero);
        return true;
    }

    /// <summary>The test of a taming or training cycle: gathering rules, a failed first try gets one more.</summary>
    private bool PassesAnimalTest(GameParty party, Creature hero, int animalLevel, float cycleSeconds)
    {
        var recordRoll = CreateRollRecorder(party);
        var chanceMultiplier = cycleSeconds / Config.Collection.ProgressionReferenceTime;
        bool Try() => _gatheringAndCraftingTests.Roll(hero, SkillType.AnimalTaming, animalLevel, RollKind.Collection, recordRoll,
            progressionChanceMultiplier: chanceMultiplier).Passed;
        return Try() || Try();
    }

    /// <summary>One animal of the terrain, by the chances the terrain gives them (evenly when it gives none), like an encounter of a list.</summary>
    private string DrawTamableCreature(GameParty party, TerrainData terrain)
    {
        var ids = terrain.TamableCreatures;
        return ids[EncounterWeights.SelectIndex(ids, terrain.TamableChances, _randomSource, RollKind.AnimalSelection,
            CreateRollRecorder(party), index => ids[index])];
    }

    /// <summary>Whether an animal of the party keeps random encounters away: it was tamed on this terrain and is at least the place's level.</summary>
    private bool IsProtectedByAnimal(GameParty party)
    {
        if (party.Animal is not { } animal || World.GetZone(party.Position) is null)
        {
            return false;
        }

        return animal.Protects(World.GetTerrain(party.Position).Type, World.GetLocationLevel(party.Position));
    }

    /// <summary>After a combat, the animals that fell are gone for good.</summary>
    private void RemoveFallenAnimals(GameParty party)
    {
        foreach (var hero in party.Members.Where(member => member.Companion is { Creature.IsAlive: false }))
        {
            RecordActivity(party, ActivityEventKind.AnimalDied, subject: hero.Companion!.Creature.Name, actor: hero);
            hero.SetCompanion(null);
        }
    }
}
