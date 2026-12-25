using RymoraLandOfHeroes.Core.Common;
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

    /// <summary>Whether hero <paramref name="heroId"/> can train their animal.</summary>
    public bool CanTrainAnimal(string partyId, string heroId)
    {
        var party = Parties.Get(partyId);
        return CanStartLocalActivity(party) && FindLivingMember(party, heroId) is { Companion: { } animal }
            && animal.Level < Config.Animals.MaxLevel;
    }

    /// <summary>The hero tries to tame an animal of the terrain until one is tamed or the action is stopped.</summary>
    public bool StartTamingActivity(string partyId, string heroId, bool cautious = false)
    {
        if (!CanTame(partyId, heroId))
        {
            return false;
        }

        ClearActionQueueForManualAction(partyId);
        Parties.Get(partyId).ActionQueue.Enqueue(new PartyActionRequest(
            PartyActionType.Tame, PartyActionEndType.UntilStopped, Config.Animals.TamingActionTime, Cautious: cautious, HeroId: heroId));
        return true;
    }

    /// <summary>The hero trains their animal until it reaches the highest level or the action is stopped.</summary>
    public bool StartAnimalTrainingActivity(string partyId, string heroId)
    {
        if (!CanTrainAnimal(partyId, heroId))
        {
            return false;
        }

        ClearActionQueueForManualAction(partyId);
        Parties.Get(partyId).ActionQueue.Enqueue(new PartyActionRequest(
            PartyActionType.TrainAnimal, PartyActionEndType.UntilStopped, Config.Animals.TrainingActionTime, HeroId: heroId));
        return true;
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

    private bool CanTameAt(TilePosition position) => World.GetTerrain(position).AllowsTaming && World.GetZone(position) is not null;

    /// <summary>Runs the cycles of a Tame or Train animal action: every cycle ends in a test of the hero's Animal Taming.</summary>
    private void AdvanceAnimalAction(GameParty party, PartyActionState state, float deltaTime)
    {
        var request = state.Request;
        var isTaming = request.ActionType == PartyActionType.Tame;
        if (ActingHero(party, request) is not { IsAlive: true } hero
            || (isTaming ? party.IsAnimalOwned || !CanTameAt(party.Position) : hero.Companion is null))
        {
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

            var finished = isTaming ? AttemptTaming(party, hero, state) : AttemptTraining(party, hero);
            state.MarkExecuted();
            if (finished)
            {
                party.ActionQueue.Clear();
                return;
            }

            if (isTaming && RollGatheringAmbush(party, state.CurrentDuration, request.Cautious) is { } ambush)
            {
                StartCombat(party.Id, DrawCreatures(party, ambush), EncounterContext.Travel);
                return;
            }
        }
    }

    /// <summary>One cycle of taming. Returns whether an animal was tamed.</summary>
    private bool AttemptTaming(GameParty party, Creature hero, PartyActionState state)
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

    /// <summary>One cycle of training. Returns whether the animal can't go further.</summary>
    private bool AttemptTraining(GameParty party, Creature hero)
    {
        var animal = hero.Companion!;
        if (!PassesAnimalTest(party, hero, animal.Level, Config.Animals.TrainingActionTime))
        {
            return false;
        }

        var trained = animal.Creature.TemplateId is { } id
            ? _monsterFactory(new CreatureTemplate(animal.Creature.Name, null, id), animal.Level + 1)
            : throw new InvalidOperationException("A tamed animal keeps the id of the creature it was made from.");
        trained.TakeDamage(trained.MaxLife * (1 - animal.Creature.Life / animal.Creature.MaxLife));
        hero.SetCompanion(animal with { Creature = trained });
        RecordActivity(party, ActivityEventKind.AnimalTrained, subject: trained.Name, level: trained.Level, actor: hero);
        return trained.Level >= Config.Animals.MaxLevel;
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

    private string DrawTamableCreature(GameParty party, TerrainData terrain)
    {
        var ids = terrain.TamableCreatures;
        var index = _randomSource.NextInclusive(0, ids.Count - 1);
        CreateRollRecorder(party)(new RollResult(RollKind.AnimalSelection, index, 0, ids.Count - 1));
        return ids[index];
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
