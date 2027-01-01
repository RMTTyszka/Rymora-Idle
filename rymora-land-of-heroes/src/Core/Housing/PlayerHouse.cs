using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Housing;

/// <summary>
/// The player's house (Ramiro, 2027-01-01): one per game, on a tile of the map, never destroyed. It is a site until the first type
/// is finished; an upgrade is a new site on the same tile while the finished type keeps working. It keeps items in its storage
/// and the tamed animals and mounts the parties leave there.
/// </summary>
public sealed class PlayerHouse
{
    private readonly List<TamedAnimal> _animals = [];
    private readonly List<Creature> _mounts = [];
    private readonly List<Workshop> _workstations = [];
    private readonly List<GardenPlot> _garden = [];

    public PlayerHouse(TilePosition position, HouseSite? site, string? builtTypeId = null)
    {
        Position = position;
        Site = site;
        BuiltTypeId = builtTypeId;
    }

    public TilePosition Position { get; }

    /// <summary>The finished type the house works as, or null while the first one is still being built.</summary>
    public string? BuiltTypeId { get; private set; }

    /// <summary>What is being built now, or null when nothing is.</summary>
    public HouseSite? Site { get; private set; }

    public bool IsBuilt => BuiltTypeId is not null;

    /// <summary>The storage: anything a party at the house leaves there, as much weight as the finished type holds.</summary>
    public Inventory Storage { get; } = new();

    /// <summary>The furniture placed in the house, each piece a unit of an item of the catalog.</summary>
    public Inventory Furniture { get; } = new();

    /// <summary>The workshops installed in the house (Ramiro, 2027-01-01: the same as a place's, with the same function).</summary>
    public IReadOnlyList<Workshop> Workstations => _workstations;

    /// <summary>The seeds planted in the garden, a plot each; a plot is free again once its herbs were all harvested.</summary>
    public IReadOnlyList<GardenPlot> Garden => _garden;

    /// <summary>The tamed animals that fought with a party and stay at the house.</summary>
    public IReadOnlyList<TamedAnimal> KeptAnimals => _animals;

    /// <summary>The mounts left at the house, with everything they carry.</summary>
    public IReadOnlyList<Creature> KeptMounts => _mounts;

    public int KeptCount => _animals.Count + _mounts.Count;

    /// <summary>Starts building <paramref name="type"/> on the tile, as an upgrade when a type is already finished.</summary>
    public void BeginSite(HouseType type) => Site = HouseSite.Start(type);

    /// <summary>Starts installing <paramref name="workstation"/> in the finished house.</summary>
    public void BeginWorkstationSite(Workshop workstation) =>
        Site = HouseSite.StartWorkstation(BuiltTypeId ?? throw new InvalidOperationException("Only a finished house takes workstations."), workstation);

    /// <summary>The site is finished: its type is the one the house works as now, or its workstation is installed.</summary>
    public void CompleteSite()
    {
        var site = Site ?? throw new InvalidOperationException("The house has no site to complete.");
        if (site.Workstation is { } workstation)
        {
            _workstations.Add(workstation);
        }
        else
        {
            BuiltTypeId = site.TypeId;
        }

        Site = null;
    }

    /// <summary>Puts back the workstations a save held.</summary>
    public void RestoreWorkstations(IEnumerable<Workshop> workstations)
    {
        _workstations.Clear();
        _workstations.AddRange(workstations.Distinct());
    }

    public void Plant(GardenPlot plot) => _garden.Add(plot);

    /// <summary>Frees the plot of <paramref name="plot"/>.</summary>
    public void Clear(GardenPlot plot) => _garden.Remove(plot);

    /// <summary>Puts back the plots a save held.</summary>
    public void RestoreGarden(IEnumerable<GardenPlot> plots)
    {
        _garden.Clear();
        _garden.AddRange(plots);
    }

    public void KeepAnimal(TamedAnimal animal) => _animals.Add(animal);

    public bool TakeAnimal(TamedAnimal animal) => _animals.Remove(animal);

    public void KeepMount(Creature mount) => _mounts.Add(mount);

    public bool TakeMount(Creature mount) => _mounts.Remove(mount);

    /// <summary>Brings back what a save held: the finished type, the animals and the mounts.</summary>
    public void Restore(IEnumerable<TamedAnimal> animals, IEnumerable<Creature> mounts)
    {
        _animals.Clear();
        _animals.AddRange(animals);
        _mounts.Clear();
        _mounts.AddRange(mounts);
    }
}
