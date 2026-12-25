using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>
/// A creature a hero tamed, with the terrain it was tamed on. It fights beside the party, takes no hero seat and, while its level
/// is at least the level of the place, protects the party from random encounters on its own terrain.
/// </summary>
public sealed record TamedAnimal(Creature Creature, TerrainType Terrain)
{
    public int Level => Creature.Level;

    /// <summary>Whether it keeps random encounters away from a party standing on <paramref name="terrain"/>, at a place of <paramref name="placeLevel"/>.</summary>
    public bool Protects(TerrainType terrain, int placeLevel) => Creature.IsAlive && Terrain == terrain && Level >= placeLevel;
}
