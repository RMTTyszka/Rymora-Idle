namespace RymoraLandOfHeroes.Core.Configuration;

/// <summary>How long one Gossip test takes (Ramiro, 2026-12-28: 20 seconds for now).</summary>
public sealed record GossipConfig(float TestSeconds)
{
    public static GossipConfig Default { get; } = new(20);

    public bool IsValid() => float.IsFinite(TestSeconds) && TestSeconds > 0;
}
