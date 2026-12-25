namespace RymoraLandOfHeroes.Core.Application;

public enum HeroMoveRefusal
{
    None,

    /// <summary>The parties or the hero don't match, or the hero was dropped on their own party.</summary>
    Invalid,
    DifferentLocation,
    InCombat,
    Traveling,
    Training,

    /// <summary>The target party already has an animal and the hero brings another.</summary>
    AnimalLimit
}

/// <summary>The answer to "can this hero change party": a refusal, and the party that caused it when it is a busy one.</summary>
public readonly record struct HeroMoveCheck(HeroMoveRefusal Refusal, string? BlockingPartyId);
