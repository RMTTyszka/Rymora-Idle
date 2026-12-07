using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Training;

namespace RymoraLandOfHeroes.Core.World;

public sealed record PlaceDefinition(
    string Id,
    string Name,
    TilePosition Position,
    IReadOnlyList<MaterialItem>? MiningMaterials = null,
    IReadOnlyList<MaterialItem>? WoodcuttingMaterials = null,
    IReadOnlyList<EncounterTemplate>? TravelEncounters = null,
    IReadOnlyList<EncounterTemplate>? ExplorationEncounters = null,
    int? Level = null,
    bool IsSafe = false,
    bool IsStart = false,
    IReadOnlyList<MasterDefinition>? Masters = null,
    IReadOnlyList<MerchantDefinition>? Merchants = null,
    IReadOnlyList<ChurchDefinition>? Churches = null,
    IReadOnlyList<WorkshopDefinition>? Workshops = null)
{
    public IReadOnlyDictionary<string, double>? TravelEncounterChances { get; init; }
    public IReadOnlyDictionary<string, double>? ExplorationEncounterChances { get; init; }
    public IReadOnlyList<MaterialItem>? GetGatheringMaterials(PartyActionType action) => action switch
    {
        PartyActionType.Mine => MiningMaterials,
        PartyActionType.CutWood => WoodcuttingMaterials,
        _ => null
    };
}
