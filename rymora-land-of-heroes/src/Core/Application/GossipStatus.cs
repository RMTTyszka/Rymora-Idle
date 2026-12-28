using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>A gossip of a tavern and how far the party has filled it. Its text and places show only once it is complete.</summary>
public sealed record GossipStatus(GossipDefinition Gossip, int Progress)
{
    public bool IsComplete => Progress >= Gossip.RequiredProgress;
}
