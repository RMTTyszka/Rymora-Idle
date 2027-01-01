using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>
/// Where the materials of a gathering action come from at the house. At a house with a garden, gathering herbs harvests the ripe plots;
/// at a house with a stable, collecting from the stable takes what the kept animals made. Both run the normal gathering cycle and test;
/// only the source of the material and what a passed test takes are different.
/// </summary>
public sealed partial class GameApplication
{
    private const string GardenEmptyReason = "The garden has no ripe herb left to harvest.";

    /// <summary>The house where <paramref name="action"/> takes its materials from what the house holds, or null where it takes them from the tile.</summary>
    private PlayerHouse? HarvestedHouseAt(TilePosition position, PartyActionType action) => action switch
    {
        PartyActionType.GatherHerbs => GardenHouseAt(position),
        PartyActionType.TendStable => StableHouseAt(position),
        _ => null
    };

    private bool IsHouseHarvest(TilePosition position, PartyActionType action) => HarvestedHouseAt(position, action) is not null;

    /// <summary>Whether the tile or the house decides the material of every cycle of <paramref name="action"/>, instead of the player choosing it.</summary>
    private bool DecidesGatheredMaterial(PartyActionType action) => World.DecidesGatheredMaterial(action) || action == PartyActionType.TendStable;

    /// <summary>Whether <paramref name="action"/> can be offered at <paramref name="position"/>: the tile's hazard gives it materials, or the house does.</summary>
    public bool OffersGathering(TilePosition position, PartyActionType action) =>
        IsHouseHarvest(position, action) || (action != PartyActionType.TendStable && World.GetHazardTable(position, action) is not null);

    /// <summary>What <paramref name="action"/> can collect at <paramref name="position"/> now, or null when the player picks the material.</summary>
    private IReadOnlyList<MaterialItem>? GetGatheringMaterialsAt(TilePosition position, PartyActionType action) =>
        HarvestedHouseAt(position, action) is { } house
            ? action == PartyActionType.TendStable ? StableMaterialsReady(house) : GardenMaterialsAt(position)
            : action == PartyActionType.TendStable ? [] : World.GetGatheringMaterials(position, action);

    /// <summary>The material one cycle collects at <paramref name="position"/>, or null when the house has none ready.</summary>
    private MaterialItem? SelectGatheredMaterialAt(TilePosition position, PartyActionType action, Action<RollResult> recordRoll) =>
        HarvestedHouseAt(position, action) is { } house
            ? action == PartyActionType.TendStable ? SelectStableMaterial(house, recordRoll) : GardenMaterialsAt(position).FirstOrDefault()
            : World.SelectGatheredMaterial(position, action, _randomSource, recordRoll);

    /// <summary>A passed test took one <paramref name="material"/> from the house; false when another party already took the last one.</summary>
    private bool TakeFromHouse(PlayerHouse house, PartyActionType action, MaterialItem material) =>
        action == PartyActionType.TendStable ? CollectFromStable(house, material) : HarvestGarden(house, material);

    private static string HouseHarvestEmptyReason(PartyActionType action) =>
        action == PartyActionType.TendStable ? StableEmptyReason : GardenEmptyReason;
}
