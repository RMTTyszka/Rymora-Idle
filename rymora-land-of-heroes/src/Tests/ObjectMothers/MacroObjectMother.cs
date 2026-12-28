using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Tests.ObjectMothers;

internal static class MacroObjectMother
{
    public static MacroAction Travel(string id, TilePosition destination) => new(id, TravelStep(destination));

    public static PartyPlanStep TravelStep(TilePosition destination) => new(PartyPlanAction.Travel, destination);

    public static MacroAction Gather(string id, PartyActionType gathering, string? name, int level, float weight, RepeatPolicy repeat,
        bool cautious = false) => new(id, GatherStep(gathering, name is null ? null : new MaterialItem(name, level, weight)) with { Cautious = cautious }, repeat);

    public static PartyPlanStep GatherStep(PartyActionType gathering, MaterialItem? material) =>
        new(PartyPlanAction.Gather, Gathering: gathering, Material: material);

    public static PartyPlanStep SellAllStep(string itemKey, int level) =>
        new(PartyPlanAction.Sell, SubjectId: itemKey, ItemLevel: level, Sale: SaleMode.All);

    public static bool SellItem(this GameApplication application, string partyId, Creature seller, string itemKey, int level, int units) =>
        application.SellItem(partyId, new PartyPlanStep(PartyPlanAction.Sell, Amount: units, TargetId: seller.Id, SubjectId: itemKey, ItemLevel: level));
}
