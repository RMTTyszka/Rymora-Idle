using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Tests.Automation;

public sealed class PartyMacroTests
{
    [Fact]
    public void An_action_repeats_only_in_the_ways_its_step_can()
    {
        Assert.Throws<ArgumentException>(() => new MacroAction("move", MacroObjectMother.TravelStep(new TilePosition(1, 0)), RepeatPolicy.Forever));
        Assert.Throws<ArgumentException>(() => new MacroAction("rest", new PartyPlanStep(PartyPlanAction.Rest), RepeatPolicy.Count(2)));
        Assert.Equal(RepeatPolicy.Forever, new MacroAction("rest", new PartyPlanStep(PartyPlanAction.Rest)).Repeat);
    }

    [Fact]
    public void Macro_can_remove_and_reorder_actions()
    {
        var macro = new PartyMacro("macro-1", "Mining Run");
        macro.AddAction(MacroObjectMother.Travel("move-1", new TilePosition(1, 0)));
        macro.AddAction(MacroObjectMother.Gather("mine-1", PartyActionType.Mine, "Iron", 1, 3, RepeatPolicy.Once));
        macro.AddAction(MacroObjectMother.Travel("move-2", new TilePosition(2, 0)));

        macro.RemoveAction("mine-1");
        macro.MoveAction("move-2", newIndex: 0);

        Assert.Collection(
            macro.Actions,
            action => Assert.Equal("move-2", action.Id),
            action => Assert.Equal("move-1", action.Id));
    }

    [Fact]
    public void Rename_requires_non_empty_name()
    {
        var macro = new PartyMacro("macro-1", "Mining Run");

        Assert.Throws<ArgumentException>(() => macro.Rename(""));
    }

    [Fact]
    public void Macro_updates_gather_action_repeat()
    {
        var macro = new PartyMacro("macro-1", "Mining Run");
        macro.AddAction(MacroObjectMother.Gather("mine-1", PartyActionType.Mine, "Iron", 1, 3, RepeatPolicy.Once));

        macro.SetActionRepeat("mine-1", RepeatPolicy.Count(5));

        var action = macro.Actions[0];
        Assert.Equal(5, action.Repeat.RepeatCount);
    }

    [Fact]
    public void Constructor_rejects_duplicate_action_ids()
    {
        var actions = new MacroAction[]
        {
            MacroObjectMother.Travel("move-1", new TilePosition(1, 0)),
            MacroObjectMother.Travel("move-1", new TilePosition(2, 0))
        };

        var error = Assert.Throws<InvalidOperationException>(() => new PartyMacro("macro-1", "Mining Run", actions));

        Assert.Contains("Macro action already exists", error.Message);
    }

    [Fact]
    public void Add_action_rejects_duplicate_action_id()
    {
        var macro = new PartyMacro("macro-1", "Mining Run");
        macro.AddAction(MacroObjectMother.Travel("move-1", new TilePosition(1, 0)));

        var error = Assert.Throws<InvalidOperationException>(() =>
            macro.AddAction(MacroObjectMother.Travel("move-1", new TilePosition(2, 0))));

        Assert.Contains("Macro action already exists", error.Message);
    }
}
