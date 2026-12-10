using System.Collections.Generic;
using RymoraLandOfHeroes.Core.CharacterCreation;

namespace RymoraLandOfHeroes.GodotAdapter.Bootstrap;

/// <summary>The heroes the player created on the title screen, waiting for the game scene to start the new game with them.</summary>
internal static class PendingNewGame
{
    private static IReadOnlyList<HeroDraft>? _heroes;

    public static void Set(IReadOnlyList<HeroDraft> heroes) => _heroes = heroes;

    /// <summary>The waiting heroes, or null when the game was not started as a new game. They are handed over only once.</summary>
    public static IReadOnlyList<HeroDraft>? Take()
    {
        var heroes = _heroes;
        _heroes = null;
        return heroes;
    }
}
