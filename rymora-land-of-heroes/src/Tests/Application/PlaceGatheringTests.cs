using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class PlaceGatheringTests
{
    private static readonly TilePosition Mine = new(0, 0);
    private static readonly MaterialItem Iron = new("Iron", 1, 3);
    private static readonly MaterialItem Copper = new("Copper", 1, 3);

    [Fact]
    public void A_place_lets_the_hero_choose_from_its_registered_materials()
    {
        var (application, party) = CreateApplication([Iron, Copper]);

        Assert.False(application.StartGatheringActivity(party.Id, PartyActionType.Mine, new MaterialItem("Silver", 1, 3)));
        Assert.True(application.StartGatheringActivity(party.Id, PartyActionType.Mine, Copper));
        application.Update(1);
        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(Copper.Name, Copper.Level));
        Assert.True(application.StartGatheringActivity(party.Id, PartyActionType.Mine, Iron));
        application.Update(1);
        Assert.Equal(1, party.Leader!.Inventory.GetQuantity(Iron.Name, Iron.Level));
    }

    [Fact]
    public void A_recorded_macro_cannot_collect_an_unavailable_material_at_the_same_place()
    {
        var (application, party) = CreateApplication([Copper]);
        var macro = new PartyMacro("collect-iron", "Minerar ferro");
        macro.AddAction(new GatherMacroAction("mine", MacroActionKind.Mine, Iron.Name, Iron.Level, Iron.Weight, RepeatPolicy.Once));
        party.Automation.AddMacro(macro);
        party.Automation.Program.AddStep(macro.Id, RepeatPolicy.Once);

        application.PlayProgram(party.Id);
        application.Update(1);

        Assert.Equal(ProgramRunnerState.Error, party.Automation.Runner.State);
        Assert.Empty(party.Leader!.Inventory.Items);
    }

    private static (GameApplication Application, GameParty Party) CreateApplication(IReadOnlyList<MaterialItem> materials)
    {
        var place = new PlaceDefinition("mine", "Mina", Mine, materials, null, null);
        var source = TestObjectMother.CreateWorld(new SequenceRandomSource(), minePositions: [Mine]);
        var world = new WorldState(source.Tiles.Select(tile => tile.Position == Mine ? tile with { Place = place } : tile));
        var party = new GameParty("miner", Mine);
        party.AddMember(TestObjectMother.CreateCreature("Miner"));
        return (new GameApplication(world, [party], TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster,
            new SequenceRandomSource(1, 1)), party);
    }
}
