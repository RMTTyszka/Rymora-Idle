using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class BandageCraftingTests
{
    [Theory]
    [InlineData(PartyActionType.Hunt, MaterialKind.RawLeather, MaterialKind.Wool, true, 20)]
    [InlineData(PartyActionType.Hunt, MaterialKind.RawLeather, MaterialKind.Wool, true, 21)]
    [InlineData(PartyActionType.Hunt, MaterialKind.RawLeather, MaterialKind.Wool, false, 20)]
    [InlineData(PartyActionType.GatherHerbs, MaterialKind.Herb, MaterialKind.Cotton, true, 20)]
    [InlineData(PartyActionType.GatherHerbs, MaterialKind.Herb, MaterialKind.Cotton, true, 21)]
    [InlineData(PartyActionType.GatherHerbs, MaterialKind.Herb, MaterialKind.Cotton, false, 20)]
    public void Only_successful_collection_can_add_a_fiber_that_a_tailor_turns_into_bandages(
        PartyActionType action, MaterialKind primaryKind, MaterialKind fiberKind, bool passed, int chanceRoll)
    {
        var position = new TilePosition(0, 0);
        var primary = new MaterialItem(primaryKind.ToString(), 1, 1, "primary", primaryKind);
        var fiber = new MaterialItem(fiberKind.ToString(), 0, 0.5f, "fiber", fiberKind);
        var bonus = new GatheringBonus(fiber, 20);
        var materials = action == PartyActionType.Hunt
            ? HazardMaterials.Everywhere([primary], GatheringChances.Default, bonus)
            : HazardMaterials.ByTerrainAtHazardLevel(new Dictionary<TerrainType, IReadOnlyList<MaterialItem>>
                { [TerrainType.Plain] = [primary] }, GatheringChances.Default, bonus);
        var baseWorld = TestObjectMother.CreateWorld(new SequenceRandomSource(), huntingPositions: [position], encounters: []);
        var tiles = baseWorld.Tiles.Select(tile => tile.Position == position
            ? tile with { Place = new PlaceDefinition("tailor-place", "Tailor place", position,
                Workshops: [new WorkshopDefinition("tailor", "Tailor", Workshop.Tailor)]) }
            : tile);
        var world = new WorldState(tiles, hazardMaterials: new Dictionary<PartyActionType, HazardMaterials> { [action] = materials });
        var hero = TestObjectMother.CreateCreature("Hero");
        var party = new GameParty("party", position);
        party.AddMember(hero);
        var config = TestObjectMother.CreateGameConfig();
        if (!passed)
        {
            var failedTest = config.SkillTests.GatheringAndCrafting with { BaseDifficulty = 1000 };
            config = config with { SkillTests = config.SkillTests with { GatheringAndCrafting = failedTest } };
        }

        var random = passed ? new SequenceRandomSource(100, chanceRoll, 100) : new SequenceRandomSource(100, 100);
        var application = new GameApplication(world, [party], config, TestObjectMother.CreateMonster, random);
        application.SetAdvancedHistoryEnabled(true);
        Assert.True(application.StartGatheringActivity(party.Id, action, null));
        application.Update(config.Collection.GetGatheringActionTime(action));

        Assert.Equal(passed ? 1 : 0, hero.Inventory.GetQuantity(primary.Id, 1));
        var gotFiber = passed && chanceRoll <= 20;
        Assert.Equal(gotFiber ? 1 : 0, hero.Inventory.GetQuantity(fiber.Id, 1));
        if (!gotFiber)
        {
            Assert.Empty(application.GetCraftingOptions(party.Id, Workshop.Tailor));
            return;
        }

        Assert.Contains(application.ActivityHistory.Entries, entry => entry is { Kind: ActivityEventKind.ItemGathered, Level: 1 }
            && entry.MaterialKind == fiberKind);
        application.StopActivity(party.Id);
        var order = Assert.Single(application.GetCraftingOptions(party.Id, Workshop.Tailor));
        Assert.True(application.StartCrafting(party.Id, order, 1));
        application.Update(config.Crafting.AttemptSeconds);

        var bandages = Assert.Single(hero.Inventory.Items, item => item.Kind == MaterialKind.Bandages);
        Assert.Equal(("Bandages", 1, 1, 0.5f), (bandages.Name, bandages.Level, bandages.Quantity, bandages.Weight));
        Assert.Equal(0, hero.Inventory.GetQuantity(fiber.Id, 1));
        Assert.Contains(application.ActivityHistory.Entries, entry => entry is { Kind: ActivityEventKind.ItemCrafted, Subject: "Bandages" });
        Assert.Equal(SkillType.Tailoring, order.Recipe.Workshop.Skill());
    }
}
