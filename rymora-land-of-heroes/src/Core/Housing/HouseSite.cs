using RymoraLandOfHeroes.Core.Crafting;

namespace RymoraLandOfHeroes.Core.Housing;

/// <summary>
/// The building site of a house type (Ramiro, 2027-01-01): one <see cref="HousePartSite"/> for every part the type lists, each
/// needing the type's full total. The house is done when every part is full. Building can stop and start again with the
/// progress kept. The site of a workstation has the Carpentry and Blacksmithing parts (<see cref="Workstation"/> names it);
/// <see cref="TypeId"/> then is the finished type the workstation goes into.
/// </summary>
public sealed class HouseSite
{
    /// <summary>The parts of a workstation's site: built like a house part, from planks and ingots.</summary>
    public static readonly IReadOnlyList<HousePart> WorkstationParts = [HousePart.Carpentry, HousePart.Blacksmithing];

    private readonly Dictionary<HousePart, HousePartSite> _parts;

    public HouseSite(string typeId, IEnumerable<HousePartSite> parts, Workshop? workstation = null)
    {
        TypeId = typeId;
        Workstation = workstation;
        _parts = parts.ToDictionary(part => part.Part);
    }

    public static HouseSite Start(HouseType type) => new(type.Id, type.Parts.Select(part => new HousePartSite(part)));

    public static HouseSite StartWorkstation(string builtTypeId, Workshop workstation) =>
        new(builtTypeId, WorkstationParts.Select(part => new HousePartSite(part)), workstation);

    public string TypeId { get; }

    /// <summary>The workshop this site installs, or null when it builds a house type.</summary>
    public Workshop? Workstation { get; }

    public IReadOnlyCollection<HousePartSite> Parts => _parts.Values;

    public HousePartSite? Find(HousePart part) => _parts.GetValueOrDefault(part);

    public bool IsComplete(IEnumerable<HousePartRequirement> requirements) =>
        requirements.All(requirement => Find(requirement.Part) is { } part && part.IsComplete(requirement));
}
