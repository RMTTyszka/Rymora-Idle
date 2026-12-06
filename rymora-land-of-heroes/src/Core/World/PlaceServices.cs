using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.World;

/// <summary>Something registered directly in a place, identified by a stable id and shown by name.</summary>
public interface IPlaceService
{
    string Id { get; }
    string Name { get; }
}

/// <summary>A merchant buys, in the place where they live, the kinds of material they are marked to buy.</summary>
public sealed record MerchantDefinition(string Id, string Name, bool BuysOre = false, bool BuysWood = false) : IPlaceService
{
    public bool Buys(MaterialKind? kind) => kind switch
    {
        MaterialKind.Ore => BuysOre,
        MaterialKind.Wood => BuysWood,
        _ => false
    };
}

/// <summary>A church revives fallen heroes in the place where it stands. Its god, when set, is descriptive for now.</summary>
public sealed record ChurchDefinition(string Id, string Name, string? GodId = null) : IPlaceService;

/// <summary>A god that churches are devoted to.</summary>
public sealed record GodDefinition(string Id, string Name);
