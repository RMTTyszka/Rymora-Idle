using System.Linq;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.World;
using RymoraLandOfHeroes.GodotAdapter.Content;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Bootstrap;

internal static class BootstrapCoreFactory
{
    public const string PartyId = "party-1";
    private const string StartingHeroId = "3f34b693-8bf8-4dbc-8857-632bbba991d5";

    public static GameApplication CreateApplication(WorldState world, TilePosition startPosition, GameContent content)
    {
        var party = new GameParty(PartyId, startPosition);
        party.AddMember(content.Creatures.CreateCreature(StartingHeroId));

        return new GameApplication(
            world,
            new[] { party },
            content.Config,
            content.Creatures.CreateCreature, powers: content.Powers);
    }

    public static GameApplication CreateHeroDashboardGame(WorldState world, TilePosition startPosition, GameContent content)
    {
        string[] names = ["Ayla", "Bram", "Nara"];
        var parties = names.Select((name, index) =>
        {
            var party = new GameParty($"party-{index + 1}", startPosition);
            party.AddMember(content.Creatures.CreateCreature(StartingHeroId, name));
            return party;
        });

        return new GameApplication(world, parties, content.Config, content.Creatures.CreateCreature, powers: content.Powers);
    }
}
