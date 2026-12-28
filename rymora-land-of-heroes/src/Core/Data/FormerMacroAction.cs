using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Data;

/// <summary>Reads the macro actions of saves made before macros and plans shared their steps (2026-12-28).</summary>
internal static class FormerMacroAction
{
    public static PartyPlanStep ToStep(MacroActionSaveData save) => save.Kind switch
    {
        "MoveTo" => new PartyPlanStep(PartyPlanAction.Travel, new TilePosition(save.Destination!.X, save.Destination.Y), Cautious: save.Cautious),
        "Tame" => new PartyPlanStep(PartyPlanAction.Tame, Cautious: save.Cautious, HeroId: save.HeroId),
        "TrainAnimal" => new PartyPlanStep(PartyPlanAction.TrainAnimal, TargetId: save.ItemId, HeroId: save.HeroId),
        "Sell" => new PartyPlanStep(PartyPlanAction.Sell, SubjectId: ItemKeyOf(save), ItemLevel: save.ItemLevel ?? 0, Sale: SaleMode.All),
        "UseItem" => new PartyPlanStep(PartyPlanAction.UseItem, SubjectId: ItemKeyOf(save), ItemLevel: save.ItemLevel ?? 0, HeroId: save.HeroId),
        "EmptyBackpack" => new PartyPlanStep(PartyPlanAction.EmptyBackpack, Discards: (save.Conditions ?? [])
            .Select(condition => new BackpackCondition(Enum.Parse<BackpackConditionKind>(condition.Kind), condition.Value)).ToArray()),
        _ when Enum.TryParse<PartyActionType>(save.Kind, out var gathering) && GatheringAction.IsGathering(gathering) =>
            new PartyPlanStep(PartyPlanAction.Gather, Gathering: gathering, Cautious: save.Cautious, HeroId: save.HeroId, Material: MaterialOf(save)),
        _ => throw new InvalidOperationException($"Unknown Macro action kind: {save.Kind}.")
    };

    private static string ItemKeyOf(MacroActionSaveData save) => ContentKey.Of(save.ItemId, save.ItemName!);

    private static MaterialItem? MaterialOf(MacroActionSaveData save) =>
        save is { ItemName: { } name, ItemLevel: { } level, ItemWeight: { } weight } ? new MaterialItem(name, level, weight, save.ItemId ?? "") : null;
}
