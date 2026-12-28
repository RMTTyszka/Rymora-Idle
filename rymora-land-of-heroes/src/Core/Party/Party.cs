using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Party;

public sealed class Party
{
    private readonly List<Creature> _members = new();
    private string? _name;

    public Party(string id, TilePosition position, long coins = 0,
        string? name = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentOutOfRangeException.ThrowIfNegative(coins);

        Id = id;
        Position = position;
        Coins = coins;
        _name = name;
    }

    public string Id { get; }
    public string Name => _name ?? Id;
    public IReadOnlyList<Creature> Members => _members;
    public Creature? Leader => _members.Count == 0 ? null : _members[0];
    public PartyActionQueue ActionQueue { get; } = new();
    public PartyPlan? Plan { get; internal set; }
    public PartyEncounterState EncounterState { get; } = new();
    public long Coins { get; private set; }
    public PartyAutomation Automation { get; } = new();
    public TilePosition Position { get; set; }
    public bool IsInCombat { get; set; }

    /// <summary>Whether this party travels and gathers cautiously. Each party keeps its own choice.</summary>
    public bool CautiousMode { get; set; }

    /// <summary>Whether this party travels mounted, each hero on their mount. Each party keeps its own choice.</summary>
    public bool MountedMode { get; set; }
    public bool HasHero => _members.Count > 0;
    public bool IsAlive => _members.Any(member => member.IsAlive);
    public bool IsDefeated => HasHero && _members.All(member => !member.IsAlive);
    public bool IsTraveling => ActionQueue.CurrentOrNextRequest?.ActionType == PartyActionType.Travel;
    public bool IsReturning => ActionQueue.CurrentOrNextRequest is { TravelPurpose: not TravelPurpose.Outbound };
    public bool IsTraining => ActionQueue.CurrentOrNextRequest?.ActionType == PartyActionType.Train;

    /// <summary>The animal one of the heroes tamed. A party has at most one.</summary>
    public TamedAnimal? Animal => _members.Select(member => member.Companion).FirstOrDefault(animal => animal is not null);

    public bool IsAnimalOwned => Animal is not null;

    /// <summary>The tamed animals of the party, one for each hero who has one.</summary>
    public IEnumerable<Creature> Animals => _members.Select(member => member.Companion?.Creature).OfType<Creature>();

    /// <summary>The hero who owns the party's animal.</summary>
    public Creature? AnimalOwner => _members.FirstOrDefault(member => member.Companion is not null);

    /// <summary>The mounts of the heroes, one for each hero who has one. They never fight.</summary>
    public IEnumerable<Creature> Mounts => _members.Select(member => member.Mount).OfType<Creature>();

    /// <summary>Everyone who carries the party's items: each hero followed by their mount.</summary>
    public IEnumerable<Creature> ItemCarriers => _members.SelectMany(member => member.Mount is { } mount ? [member, mount] : new[] { member });

    /// <summary>Everyone who fights for the party: the heroes, then their animals.</summary>
    public IEnumerable<Creature> Fighters => _members.Concat(Animals);

    public bool CanRunMapActions => Leader?.IsAlive == true && !IsInCombat;

    public void AddMember(Creature hero)
    {
        if (_members.Contains(hero))
        {
            return;
        }

        _members.Add(hero);
        _name ??= hero.Name;
    }

    public bool RemoveMember(Creature hero) => _members.Remove(hero);

    internal void SetLeader(Creature hero)
    {
        _members.Remove(hero);
        _members.Insert(0, hero);
    }

    internal bool TrySpendCoins(long coins)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(coins);
        if (coins > Coins)
        {
            return false;
        }

        Coins -= coins;
        return true;
    }

    internal bool ExchangeItemsForCoins(Creature seller, string name, int level, int quantity, long coins)
    {
        if (!ItemCarriers.Contains(seller) || coins > long.MaxValue - Coins || !seller.Inventory.RemoveItem(name, level, quantity))
        {
            return false;
        }

        Coins += coins;
        return true;
    }
}
