using RymoraLandOfHeroes.Core.Configuration;

namespace RymoraLandOfHeroes.Core.Housing;

/// <summary>
/// The building site of a house type (Ramiro, 2027-01-01): one <see cref="HousePartSite"/> for every part the type lists, each
/// needing the type's full total. The house is done when every part is full. Building can stop and start again with the
/// progress kept.
/// </summary>
public sealed class HouseSite
{
    private readonly Dictionary<HousePart, HousePartSite> _parts;

    public HouseSite(string typeId, IEnumerable<HousePartSite> parts)
    {
        TypeId = typeId;
        _parts = parts.ToDictionary(part => part.Part);
    }

    public static HouseSite Start(HouseType type) => new(type.Id, type.Parts.Select(part => new HousePartSite(part)));

    public string TypeId { get; }

    public IReadOnlyCollection<HousePartSite> Parts => _parts.Values;

    public HousePartSite? Find(HousePart part) => _parts.GetValueOrDefault(part);

    public bool IsComplete(HouseType type, HouseConfig config) =>
        type.Requirements(config).All(requirement => Find(requirement.Part) is { } part && part.IsComplete(requirement));
}
