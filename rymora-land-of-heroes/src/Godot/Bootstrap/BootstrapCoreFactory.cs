using System.Linq;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;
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
        party.AddMember(CreateHero(content));

        return new GameApplication(
            world,
            new[] { party },
            content.Config,
            content.Creatures.CreateCreature, powers: content.Powers, recipes: content.Recipes,
            combatValues: content.CombatValues, effects: content.Effects, items: content.Items, monsterDrops: content.Creatures);
    }

    public static GameApplication CreateHeroDashboardGame(WorldState world, TilePosition startPosition, GameContent content)
    {
        string[] names = ["Ayla", "Bram", "Nara"];
        var parties = names.Select((name, index) =>
        {
            var party = new GameParty($"party-{index + 1}", startPosition);
            party.AddMember(CreateHero(content, name));
            return party;
        });

        return new GameApplication(world, parties, content.Config, content.Creatures.CreateCreature, powers: content.Powers, recipes: content.Recipes,
            combatValues: content.CombatValues, effects: content.Effects, items: content.Items, monsterDrops: content.Creatures);
    }

    private static Creature CreateHero(GameContent content, string? name = null)
    {
        var hero = content.Creatures.CreateCreature(StartingHeroId, name);
        hero.Knowledge.LearnAll(content.Config.StartingKnowledge);
        return hero;
    }
}
