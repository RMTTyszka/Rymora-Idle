using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.World;

/// <summary>Something registered directly in a place, identified by a stable id and shown by name.</summary>
public interface IPlaceService
{
    string Id { get; }
    string Name { get; }
}

/// <summary>
/// A merchant buys, in the place where they live, the kinds of material and the crafted equipment they are marked to
/// buy. Each mark covers a gathered material and what it is processed into, such as ores and ingots. A merchant who buys
/// items buys the catalog items marked as sellable.
/// </summary>
public sealed record MerchantDefinition(string Id, string Name, bool BuysOre = false, bool BuysWood = false, bool BuysEquipment = false,
    bool BuysLeather = false, bool BuysItems = false, bool BuysFish = false, bool BuysHerbs = false, bool BuysGems = false) : IPlaceService
{
    public bool Buys(Item item) => item switch
    {
        { Material: not null } => BuysEquipment,
        { Uses: { } uses } => BuysItems && uses.HasFlag(ItemUses.Sellable),
        { Kind: MaterialKind.Ore or MaterialKind.Ingot } => BuysOre,
        { Kind: MaterialKind.Wood or MaterialKind.Plank or MaterialKind.Timber } => BuysWood,
        { Kind: MaterialKind.RawLeather or MaterialKind.Leather } => BuysLeather,
        { Kind: MaterialKind.Fish } => BuysFish,
        { Kind: MaterialKind.Herb } => BuysHerbs,
        { Kind: MaterialKind.Gem } => BuysGems,
        _ => false
    };
}

/// <summary>A church revives fallen heroes in the place where it stands. Its god, when set, is descriptive for now.</summary>
public sealed record ChurchDefinition(string Id, string Name, string? God = null) : IPlaceService;

/// <summary>A workshop, such as a forge, lets groups in its place process and craft the materials they carry.</summary>
public sealed record WorkshopDefinition(string Id, string Name, Workshop Kind) : IPlaceService;

public sealed record TavernDefinition(string Id, string Name, IReadOnlyList<GossipDefinition>? Gossips = null) : IPlaceService;

/// <summary>
/// A tavern's gossip. Its text and places come out once its progress reaches <paramref name="RequiredProgress"/>; every Gossip test
/// that draws it adds to that progress (Ramiro, 2026-12-28).
/// </summary>
public sealed record GossipDefinition(string Id, string Text, int RequiredProgress, IReadOnlyList<string>? PlaceIds = null);
