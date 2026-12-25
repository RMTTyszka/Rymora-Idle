using RymoraLandOfHeroes.Core.Application;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation.PartyBoard;

internal static class PartyBoardLabels
{
    public static string Title(GameParty party) => $"Party {party.Name}";

    /// <summary>What a party is busy with, which keeps its heroes from changing party. Empty when it is free.</summary>
    public static string Activity(GameParty party) =>
        party.IsInCombat ? "In combat"
        : party.IsTraveling ? "Traveling"
        : party.IsTraining ? "Training"
        : string.Empty;

    /// <summary>Why a dropped hero stayed where they were.</summary>
    public static string Refusal(HeroMoveCheck check, string hero, GameParty target, GameParty? blocking) => check.Refusal switch
    {
        HeroMoveRefusal.DifferentLocation => $"{hero} can't join {Title(target)}: the parties are at different locations.",
        HeroMoveRefusal.InCombat when blocking is not null => $"{Title(blocking)} is in combat.",
        HeroMoveRefusal.Traveling when blocking is not null => $"{Title(blocking)} is traveling.",
        HeroMoveRefusal.Training when blocking is not null => $"{Title(blocking)} is training.",
        HeroMoveRefusal.AnimalLimit when blocking is not null => $"{Title(blocking)} already has an animal.",
        _ => $"{hero} can't change party right now."
    };
}
