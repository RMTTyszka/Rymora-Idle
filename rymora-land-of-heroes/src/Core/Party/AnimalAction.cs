using RymoraLandOfHeroes.Core.Automation;

namespace RymoraLandOfHeroes.Core.Party;

/// <summary>The map actions of Animal Taming and the macro action that repeats each of them.</summary>
public static class AnimalAction
{
    public static bool Is(PartyActionType action) => action is PartyActionType.Tame or PartyActionType.TrainAnimal;

    public static bool Is(MacroActionKind kind) => kind is MacroActionKind.Tame or MacroActionKind.TrainAnimal;

    public static PartyActionType ActionOf(MacroActionKind kind) => kind switch
    {
        MacroActionKind.Tame => PartyActionType.Tame,
        MacroActionKind.TrainAnimal => PartyActionType.TrainAnimal,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Macro action is not an animal action.")
    };

    public static MacroActionKind MacroKindOf(PartyActionType action) => action switch
    {
        PartyActionType.Tame => MacroActionKind.Tame,
        PartyActionType.TrainAnimal => MacroActionKind.TrainAnimal,
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Action is not an animal action.")
    };
}
