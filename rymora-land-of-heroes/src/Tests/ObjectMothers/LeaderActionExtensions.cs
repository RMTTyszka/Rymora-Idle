using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Tests.ObjectMothers;

/// <summary>Gathering and crafting belong to the hero the player picks; these overloads let a test have the party leader do it.</summary>
internal static class LeaderActionExtensions
{
    public static bool StartGatheringActivity(this GameApplication application, string partyId, PartyActionType action,
        MaterialItem? material, bool cautious = false) =>
        application.StartGatheringActivity(partyId, LeaderId(application, partyId), action, material, cautious);

    public static bool StartCrafting(this GameApplication application, string partyId, CraftingOrder order, int quantity) =>
        application.StartCrafting(partyId, LeaderId(application, partyId), order, quantity);

    public static CraftingAvailability GetCraftingAvailability(this GameApplication application, string partyId, CraftingOrder order) =>
        application.GetCraftingAvailability(partyId, LeaderId(application, partyId), order);

    public static float GetCraftingSuccessChance(this GameApplication application, string partyId, Workshop workshop, MaterialItem material) =>
        application.GetCraftingSuccessChance(partyId, LeaderId(application, partyId), workshop, material);

    public static float GetCraftingMaterialLossChance(this GameApplication application, string partyId, Workshop workshop, MaterialItem material) =>
        application.GetCraftingMaterialLossChance(partyId, LeaderId(application, partyId), workshop, material);

    private static string LeaderId(GameApplication application, string partyId) => application.Parties.Get(partyId).Leader!.Id;
}
