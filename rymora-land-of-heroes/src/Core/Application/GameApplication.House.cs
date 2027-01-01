using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>
/// The player's house (Ramiro, 2027-01-01): one per game on a walkable tile outside every place and region. It is built like a training,
/// with the skills of several parts; the player puts the materials into the building site and they are used first in, first out.
/// A finished house is Safe, stores items and keeps tamed animals and mounts.
/// </summary>
public sealed partial class GameApplication
{
    private const string NotAtHouseRefusal = "The party is not at the house.";
    private const string NoStorageRefusal = "The house has no storage yet.";

    private static string NoPermitRefusal(HouseType type) => $"Building a {type.Name} needs its Building Charter. Buy it from a Chancellor at a Royal Chancery.";

    /// <summary>The kinds of house from the content.</summary>
    public IReadOnlyList<HouseType> HouseTypes { get; }

    public PlayerHouse? House => World.House;

    public HouseType? FindHouseType(string? typeId) =>
        HouseTypes.FirstOrDefault(type => string.Equals(type.Id, typeId, StringComparison.OrdinalIgnoreCase));

    /// <summary>The finished type the house works as, or null while the first one is still to be built.</summary>
    public HouseType? BuiltHouseType => FindHouseType(House?.BuiltTypeId);

    /// <summary>The type being built, or null when nothing is or the site installs a workstation.</summary>
    public HouseType? SiteHouseType => House?.Site is { Workstation: null } site ? FindHouseType(site.TypeId) : null;

    /// <summary>What the site in progress builds, for showing and for the tests' subject: the type or the workstation.</summary>
    public string? SiteName => House?.Site is { Workstation: { } workstation } ? workstation.ToString() : SiteHouseType?.Name;

    /// <summary>What each part of the site in progress asks for; empty when nothing is being built.</summary>
    public IReadOnlyList<HousePartRequirement> SiteRequirements() => House?.Site switch
    {
        { Workstation: not null } => WorkstationRequirements(),
        not null => SiteHouseType?.Requirements(Config.Houses).ToArray() ?? [],
        _ => []
    };

    private HousePartRequirement? SiteRequirementOf(HousePart part) => SiteRequirements().FirstOrDefault(requirement => requirement.Part == part);

    /// <summary>Whether the party stands on the house's tile.</summary>
    public bool IsAtHouse(string partyId) => House is { } house && Parties.Get(partyId).Position == house.Position;

    /// <summary>Whether a house could be started on the tile where the party stands.</summary>
    public bool CanBuildHouseAt(string partyId) => World.CanBuildHouseAt(Parties.Get(partyId).Position);

    /// <summary>The parts of the site being built, each with how far it has come; empty when nothing is being built.</summary>
    public IReadOnlyList<HousePartStatus> GetHouseSiteParts() =>
        House?.Site is { } site
            ? SiteRequirements().Select(requirement => site.Find(requirement.Part)?.StatusOf(requirement)).OfType<HousePartStatus>().ToArray()
            : [];

    /// <summary>Why the party can't start <paramref name="type"/> here, or null when it can: a first house, or an upgrade of the one standing here.</summary>
    public string? WhyCannotStartHouse(string partyId, HouseType type)
    {
        var party = Parties.Get(partyId);
        if (!CanStartLocalActivity(party) || !party.IsAlive)
        {
            return "The party can't build right now.";
        }

        if (House is null)
        {
            return !World.CanBuildHouseAt(party.Position)
                ? "A house can only stand on a walkable tile outside every place and region."
                : HasHousePermit(type) ? null : NoPermitRefusal(type);
        }

        return party.Position != House.Position ? "The house stands somewhere else."
            : House.Site is not null ? "The house is already being built."
            : string.Equals(House.BuiltTypeId, type.Id, StringComparison.OrdinalIgnoreCase) ? "The house already is of this type."
            : HasHousePermit(type) ? null : NoPermitRefusal(type);
    }

    /// <summary>Starts the building site of <paramref name="typeId"/> where the party stands. Returns false when <see cref="WhyCannotStartHouse"/> refuses.</summary>
    public bool StartHouse(string partyId, string typeId)
    {
        var party = Parties.Get(partyId);
        if (FindHouseType(typeId) is not { } type || WhyCannotStartHouse(partyId, type) is not null)
        {
            return false;
        }

        if (House is { } house)
        {
            house.BeginSite(type);
        }
        else
        {
            World.PlaceHouse(new PlayerHouse(party.Position, HouseSite.Start(type)));
        }

        RecordActivity(party, ActivityEventKind.HouseStarted, subject: type.Name);
        return true;
    }

    /// <summary>The hero builds <paramref name="part"/> until the action is stopped, in place of whatever the party was doing.</summary>
    public bool StartBuilding(string partyId, string heroId, HousePart part)
    {
        var party = Parties.Get(partyId);
        return StartManually(party, () => StartOfBuilding(party, heroId, part.ToString(), tests: 0));
    }

    /// <summary>Why <paramref name="heroId"/> can't build <paramref name="part"/> now, or null when they can.</summary>
    public string? WhyCannotBuild(string partyId, string heroId, HousePart part)
    {
        var party = Parties.Get(partyId);
        return CanStartLocalActivity(party) ? StartOfBuilding(party, heroId, part.ToString(), tests: 0).Refusal : "The party can't build right now.";
    }

    /// <param name="tests">How many tests to take, or 0 to build until the part is full or its materials run out.</param>
    private ActionStart StartOfBuilding(GameParty party, string? heroId, string partId, int tests)
    {
        if (House is not { Site: { } site } house || party.Position != house.Position)
        {
            return ActionStart.Refused(House is null ? "There is no house to build." : House.Site is null ? "The house has nothing to build." : NotAtHouseRefusal);
        }

        if (!Enum.TryParse<HousePart>(partId, out var part) || SiteRequirementOf(part) is not { } requirement || site.Find(part) is not { } partSite)
        {
            return ActionStart.Refused("The house is not built with that part.");
        }

        if (partSite.IsComplete(requirement))
        {
            return ActionStart.Refused($"{HousePartLabel(part)} is already done.");
        }

        if (!partSite.CanAdvance(requirement))
        {
            return ActionStart.Refused($"There is no material left in the site for {HousePartLabel(part)}.");
        }

        return FindLivingMember(party, HeroIdOrLeader(party, heroId)) is { } builder
            ? new ActionStart(new PartyActionRequest(PartyActionType.Build, EndTypeOf(tests, PartyActionEndType.ByCount), Config.Houses.TestSeconds,
                LimitCount: LimitOf(tests), ItemId: part.ToString(), HeroId: builder.Id))
            : ActionStart.Refused("The hero who should build is not in the party or cannot act.");
    }

    /// <summary>Whether a Build step can be planned for the tile the plan has reached: the house stands there with that part to build.</summary>
    private bool CanPlanBuild(TilePosition position, string partId) =>
        House is { Site: not null } house && house.Position == position && Enum.TryParse<HousePart>(partId, out var part) && SiteRequirementOf(part) is not null;

    /// <summary>Whether a Deposit step can be planned at the tile the plan has reached, for the storage or a part of the site.</summary>
    private bool CanPlanDeposit(TilePosition position, string destination) =>
        House is { } house && house.Position == position
        && (string.Equals(destination, StorageDestination, StringComparison.OrdinalIgnoreCase)
            || string.Equals(destination, FurnitureDestination, StringComparison.OrdinalIgnoreCase)
            || string.Equals(destination, GardenDestination, StringComparison.OrdinalIgnoreCase)
            ? house.IsBuilt
            : CanPlanBuild(position, destination));

    private static string HousePartLabel(HousePart part) => part.ToString();

    private void AdvanceBuilding(GameParty party, PartyActionState state, float deltaTime)
    {
        if (ActingHero(party, state.Request) is not { IsAlive: true } builder)
        {
            GiveUpCurrentAction(party, "The hero who should build is not in the party or cannot act.");
            return;
        }

        while (true)
        {
            if (!TryGetBuildingPart(state.Request, out var part, out var partSite, out var requirement))
            {
                GiveUpCurrentAction(party, "There is nothing left to build here.");
                return;
            }

            if (partSite.IsComplete(requirement))
            {
                FinishCurrentAction(party);
                return;
            }

            if (!partSite.CanAdvance(requirement))
            {
                GiveUpCurrentAction(party, $"There is no material left in the site for {HousePartLabel(part)}.");
                return;
            }

            var remaining = Math.Max(0, state.CurrentDuration - state.CurrentTime);
            if (deltaTime < remaining)
            {
                state.AddProgress(deltaTime);
                return;
            }

            state.AddProgress(remaining);
            deltaTime -= remaining;
            state.MarkExecuted();
            var test = _skillTests.Roll(builder, part.Skill(), TrainingConfig.TestLevel, RollKind.Construction, CreateRollRecorder(party),
                SiteName!, Config.Training.ProgressionLevel);
            partSite.Advance(test.Progress, requirement);
            GetRecordingForAction(party, state.Request)?.RecordCycles(party.Position,
                new PartyPlanStep(PartyPlanAction.Build, Amount: 1, TargetId: part.ToString(), HeroId: builder.Id), cycles: 1);
            if (House!.Site!.IsComplete(SiteRequirements()))
            {
                CompleteSite(party, builder);
                FinishCurrentAction(party);
                return;
            }

            if (CompleteCurrentActionIfFinished(party) is not null)
            {
                return;
            }
        }
    }

    private bool TryGetBuildingPart(PartyActionRequest request, out HousePart part, out HousePartSite partSite, out HousePartRequirement requirement)
    {
        partSite = null!;
        requirement = null!;
        part = default;
        if (House is not { Site: { } site } || !Enum.TryParse(request.ItemId, out part)
            || SiteRequirementOf(part) is not { } found || site.Find(part) is not { } foundSite)
        {
            return false;
        }

        partSite = foundSite;
        requirement = found;
        return true;
    }

    private void CompleteSite(GameParty party, Creature builder)
    {
        var workstation = House!.Site!.Workstation;
        var name = SiteName!;
        House.CompleteSite();
        if (workstation is null && HasStable)
        {
            House.ResetStableClocks(PlayTimeSeconds);
        }

        RecordActivity(party, workstation is null ? ActivityEventKind.HouseBuilt : ActivityEventKind.WorkstationInstalled, subject: name, actor: builder);
    }

    /// <summary>
    /// A party at the house puts <paramref name="deposit"/>, a Deposit step, into the building site, the storage, the furniture or the garden: the step names the hero
    /// or mount that gives, the stack, how much (as a sale does) and where (<c>storage</c>, <c>furniture</c>, <c>garden</c> or a house part). It is an action done at once.
    /// </summary>
    private ActionStart Deposit(GameParty party, PartyPlanStep deposit)
    {
        if (House is not { } house || party.Position != house.Position)
        {
            return ActionStart.Refused(NotAtHouseRefusal);
        }

        if (party.ItemCarriers.FirstOrDefault(carrier => carrier.Id == deposit.HeroId) is not { } giver
            || giver.Inventory.GetItem(deposit.SubjectId!, deposit.ItemLevel) is not { } item)
        {
            return ActionStart.Refused("Nobody in the party carries the item to deposit.");
        }

        var units = deposit.UnitsToSell(item.Quantity);
        if (units == 0)
        {
            return ActionStart.Refused($"{giver.Name} has no {item.Name} above the units to keep.");
        }

        var refusal = IsStorageDeposit(deposit) ? StoreInHouse(party, house, giver, item, units)
            : IsFurnitureDeposit(deposit) ? PlaceFurniture(party, house, giver, item, units)
            : IsGardenDeposit(deposit) ? PlantSeeds(party, house, giver, item, units)
            : PlaceInSite(party, house, giver, item, units, deposit.TargetId);
        return refusal is null ? ActionStart.Done : ActionStart.Refused(refusal);
    }

    /// <summary>The destination a Deposit step names for the storage.</summary>
    public const string StorageDestination = "storage";

    private static bool IsStorageDeposit(PartyPlanStep deposit) => string.Equals(deposit.TargetId, StorageDestination, StringComparison.OrdinalIgnoreCase);

    private string? StoreInHouse(GameParty party, PlayerHouse house, Creature giver, Item item, int units)
    {
        if (BuiltHouseType is not { } type)
        {
            return NoStorageRefusal;
        }

        var fits = item.Weight <= 0 ? units : (int)Math.Floor((type.StorageWeight - house.Storage.TotalWeight) / item.Weight);
        var stored = Math.Min(units, fits);
        if (stored <= 0)
        {
            return $"The storage has no room for {item.Name}.";
        }

        var taken = giver.Inventory.TakeItem(item.Key, item.Level, stored)!;
        house.Storage.AddItem(item.WithQuantity(stored), taken);
        RecordItem(party, ActivityEventKind.ItemStored, item, stored, HeroOf(party, giver));
        return null;
    }

    private string? PlaceInSite(GameParty party, PlayerHouse house, Creature giver, Item item, int units, string? partId)
    {
        if (house.Site is not { } site || !Enum.TryParse<HousePart>(partId, out var part)
            || SiteRequirementOf(part) is not { } requirement || site.Find(part) is not { } partSite)
        {
            return "The house is not being built with that part.";
        }

        if (item.Locked)
        {
            return $"{item.Name} is locked.";
        }

        var accepted = Math.Min(units, partSite.AcceptedUnits(requirement, item));
        if (accepted <= 0)
        {
            return requirement.Accepts(item)
                ? $"{HousePartLabel(part)} needs no more material."
                : $"{HousePartLabel(part)} takes {requirement.Material} of level {requirement.MinimumLevel} or more.";
        }

        giver.Inventory.TakeItem(item.Key, item.Level, accepted);
        partSite.Deposit(item.WithQuantity(accepted));
        RecordItem(party, ActivityEventKind.ItemPlacedInSite, item, accepted, HeroOf(party, giver));
        return null;
    }

    /// <summary>The player puts what <paramref name="deposit"/>, a Deposit step, takes from a backpack into the house now.</summary>
    public bool DepositItem(string partyId, PartyPlanStep deposit) => DoNow(partyId, deposit);

    /// <summary>As <see cref="DepositItem"/>, telling the player why nothing was deposited.</summary>
    public bool TryDepositItem(string partyId, PartyPlanStep deposit, out string? refusal) => DoNow(partyId, deposit, out refusal);

    /// <summary>Whether the player holds the kingdom's permission to build <paramref name="type"/>.</summary>
    public bool HasHousePermit(HouseType type) => World.HasHousePermit(type.Id);

    /// <summary>Whether the kingdom sells house permits where the party stands.</summary>
    public bool SellsHousePermits(string partyId) => World.SellsHousePermits(Parties.Get(partyId).Position);

    /// <summary>The party buys the permission for <paramref name="typeId"/> now (a step plans and macros have too).</summary>
    public bool TryBuyPermit(string partyId, string typeId, out string? refusal) =>
        DoNow(partyId, new PartyPlanStep(PartyPlanAction.BuyPermit, TargetId: typeId), out refusal);

    /// <summary>
    /// The permission is bought once for each house type and kept by the player; it is paid with the group's coins where the kingdom sells
    /// it. It covers an upgrade to that type too.
    /// </summary>
    private ActionStart BuyPermit(GameParty party, string typeId)
    {
        if (FindHouseType(typeId) is not { } type)
        {
            return ActionStart.Refused("This house size does not exist.");
        }

        if (!World.SellsHousePermits(party.Position))
        {
            return ActionStart.Refused("There is no Royal Chancery here: Building Charters are sold by its Chancellor.");
        }

        if (World.HasHousePermit(type.Id))
        {
            return ActionStart.Refused($"The party already has the Building Charter for {type.Name}.");
        }

        if (type.PermitPrice is not { } price)
        {
            return ActionStart.Refused($"The Chancellor is not selling the Building Charter for {type.Name} yet.");
        }

        if (!party.TrySpendCoins(price))
        {
            return ActionStart.Refused($"The party can't pay {Config.Currency.Format(price)} for the Building Charter.");
        }

        World.GrantHousePermit(type.Id);
        RecordActivity(party, ActivityEventKind.HousePermitBought, subject: type.Name, coins: price);
        return ActionStart.Done;
    }

    /// <summary>The storage's stacks, with the weight they use and the weight the finished type holds.</summary>
    public (float Used, float Capacity) GetStorageWeight() =>
        (House?.Storage.TotalWeight ?? 0, BuiltHouseType?.StorageWeight ?? 0);

    /// <summary>Hands units from the storage to a hero or mount of the party at the house, as heroes hand items to each other.</summary>
    public bool TakeFromStorage(string partyId, Creature receiver, string itemKey, int itemLevel, int quantity) =>
        TakeFromHouse(partyId, receiver, house => house.Storage, ActivityEventKind.ItemTaken, itemKey, itemLevel, quantity);

    private bool TakeFromHouse(string partyId, Creature receiver, Func<PlayerHouse, Inventory> shelf, ActivityEventKind kind, string itemKey, int itemLevel, int quantity)
    {
        var party = Parties.Get(partyId);
        if (quantity <= 0 || House is not { } house || party.Position != house.Position || !CanExchangeItems(party)
            || !party.ItemCarriers.Contains(receiver) || shelf(house).GetItem(itemKey, itemLevel) is not { } item
            || shelf(house).TakeItem(itemKey, itemLevel, quantity) is not { } taken)
        {
            return false;
        }

        receiver.Inventory.AddItem(item.WithQuantity(quantity), taken);
        RecordItem(party, kind, item, quantity, HeroOf(party, receiver));
        return true;
    }

    /// <summary>The hero of the party the backpack <paramref name="carrier"/> belongs to: the carrier itself, or the hero a mount belongs to.</summary>
    private static Creature HeroOf(GameParty party, Creature carrier) => party.Members.FirstOrDefault(member => member.Mount == carrier) ?? carrier;

    /// <summary>Why <paramref name="heroId"/>'s animal can't stay at the house, or null when it can.</summary>
    public string? WhyCannotKeepAnimal(string partyId, string heroId) =>
        WhyCannotKeep(partyId, heroId, hero => hero.Companion is not null, "The hero has no animal to keep.");

    /// <summary>Why <paramref name="heroId"/>'s mount can't stay at the house, or null when it can.</summary>
    public string? WhyCannotKeepMount(string partyId, string heroId) =>
        WhyCannotKeep(partyId, heroId, hero => hero.Mount is not null, "The hero has no mount to keep.");

    private string? WhyCannotKeep(string partyId, string heroId, Func<Creature, bool> hasCreature, string nothingToKeep)
    {
        var party = Parties.Get(partyId);
        if (House is not { } house || party.Position != house.Position)
        {
            return NotAtHouseRefusal;
        }

        if (BuiltHouseType is not { } type)
        {
            return "The house can't keep animals yet.";
        }

        if (party.Members.FirstOrDefault(member => member.Id == heroId) is not { } hero || !hasCreature(hero))
        {
            return nothingToKeep;
        }

        return !CanExchangeItems(party) ? "The party can't do this right now."
            : house.KeptCount >= type.KeptAnimals ? $"The house keeps up to {type.KeptAnimals} animals and mounts."
            : null;
    }

    /// <summary>Leaves the animal of the hero at the house, freeing the hero to tame another.</summary>
    public bool KeepAnimal(string partyId, string heroId)
    {
        if (WhyCannotKeepAnimal(partyId, heroId) is not null)
        {
            return false;
        }

        var party = Parties.Get(partyId);
        var hero = party.Members.First(member => member.Id == heroId);
        var animal = hero.Companion!;
        House!.KeepAnimal(animal, PlayTimeSeconds);
        hero.SetCompanion(null);
        RecordActivity(party, ActivityEventKind.AnimalKept, subject: animal.Creature.Name, actor: hero);
        return true;
    }

    /// <summary>Leaves the mount of the hero at the house, with everything it carries.</summary>
    public bool KeepMount(string partyId, string heroId)
    {
        if (WhyCannotKeepMount(partyId, heroId) is not null)
        {
            return false;
        }

        var party = Parties.Get(partyId);
        var hero = party.Members.First(member => member.Id == heroId);
        var mount = hero.Mount!;
        House!.KeepMount(mount, PlayTimeSeconds);
        hero.SetMount(null);
        RecordActivity(party, ActivityEventKind.AnimalKept, subject: mount.Name, actor: hero);
        return true;
    }

    /// <summary>Why <paramref name="heroId"/> can't take <paramref name="animal"/> from the house, or null when they can: the same limits as any hand-over.</summary>
    public string? WhyCannotTakeAnimal(string partyId, string heroId, TamedAnimal animal)
    {
        var party = Parties.Get(partyId);
        if (House is not { } house || party.Position != house.Position || !house.KeptAnimals.Contains(animal))
        {
            return NotAtHouseRefusal;
        }

        return party.Members.FirstOrDefault(member => member.Id == heroId) is not { Companion: null }
            ? "The hero already has an animal."
            : party.IsAnimalOwned ? "The party already has an animal that fights."
            : !CanExchangeItems(party) ? "The party can't do this right now."
            : null;
    }

    public bool TakeAnimal(string partyId, string heroId, TamedAnimal animal)
    {
        if (WhyCannotTakeAnimal(partyId, heroId, animal) is not null)
        {
            return false;
        }

        var party = Parties.Get(partyId);
        var hero = party.Members.First(member => member.Id == heroId);
        House!.TakeAnimal(animal);
        hero.SetCompanion(animal);
        RecordActivity(party, ActivityEventKind.AnimalTaken, subject: animal.Creature.Name, actor: hero);
        return true;
    }

    /// <summary>Why <paramref name="heroId"/> can't take <paramref name="mount"/> from the house, or null when they can.</summary>
    public string? WhyCannotTakeMount(string partyId, string heroId, Creature mount)
    {
        var party = Parties.Get(partyId);
        if (House is not { } house || party.Position != house.Position || !house.KeptMounts.Contains(mount))
        {
            return NotAtHouseRefusal;
        }

        return party.Members.FirstOrDefault(member => member.Id == heroId) is not { Mount: null }
            ? "The hero already has a mount."
            : !CanExchangeItems(party) ? "The party can't do this right now."
            : null;
    }

    public bool TakeMount(string partyId, string heroId, Creature mount)
    {
        if (WhyCannotTakeMount(partyId, heroId, mount) is not null)
        {
            return false;
        }

        var party = Parties.Get(partyId);
        var hero = party.Members.First(member => member.Id == heroId);
        House!.TakeMount(mount);
        hero.SetMount(mount);
        RecordActivity(party, ActivityEventKind.AnimalTaken, subject: mount.Name, actor: hero);
        return true;
    }
}
