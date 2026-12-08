using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class BackpackEmptyingTests
{
    private static readonly Item Pebble = new("Pebble", 1, 0.5f, 30, "pebble");
    private static readonly Item Crystal = new("Crystal", 4, 2, 3, "crystal");

    [Theory]
    [InlineData(BackpackConditionKind.LevelBelow, 2, "Pebble")]
    [InlineData(BackpackConditionKind.LevelAbove, 2, "Crystal")]
    [InlineData(BackpackConditionKind.WeightAbove, 10, "Pebble")]
    [InlineData(BackpackConditionKind.WeightBelow, 10, "Crystal")]
    [InlineData(BackpackConditionKind.UnitsAbove, 5, "Pebble")]
    public void Each_condition_selects_the_stacks_that_satisfy_it(BackpackConditionKind kind, float value, string expected)
    {
        var plan = BackpackEmptying.Plan([Pebble, Crystal], [new BackpackCondition(kind, value)]);

        Assert.Equal(expected, Assert.Single(plan).Item.Name);
    }

    [Fact]
    public void A_stack_is_thrown_away_only_when_it_satisfies_every_condition()
    {
        var plan = BackpackEmptying.Plan([Pebble, Crystal],
            [new BackpackCondition(BackpackConditionKind.LevelBelow, 5), new BackpackCondition(BackpackConditionKind.WeightAbove, 10)]);

        Assert.Equal("Pebble", Assert.Single(plan).Item.Name);
    }

    [Fact]
    public void The_units_condition_keeps_that_many_units_and_throws_away_the_rest()
    {
        var plan = BackpackEmptying.Plan([Pebble with { Quantity = 21 }], [new BackpackCondition(BackpackConditionKind.UnitsAbove, 20)]);

        Assert.Equal(1, Assert.Single(plan).Quantity);
        Assert.Empty(BackpackEmptying.Plan([Pebble with { Quantity = 20 }], [new BackpackCondition(BackpackConditionKind.UnitsAbove, 20)]));
    }

    [Fact]
    public void Locked_stacks_are_never_thrown_away()
    {
        Assert.Empty(BackpackEmptying.Plan([Pebble with { Locked = true }], [new BackpackCondition(BackpackConditionKind.LevelBelow, 9)]));
    }

    [Fact]
    public void Emptying_needs_conditions_of_different_kinds()
    {
        Assert.Throws<ArgumentException>(() => new EmptyBackpackMacroAction("empty", []));
        Assert.Throws<ArgumentException>(() => new EmptyBackpackMacroAction("empty",
            [new BackpackCondition(BackpackConditionKind.LevelBelow, 1), new BackpackCondition(BackpackConditionKind.LevelBelow, 2)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BackpackCondition(BackpackConditionKind.LevelBelow, -1));
    }

    [Fact]
    public void Emptying_the_backpack_throws_away_matching_stacks_from_every_hero_of_the_group()
    {
        var (application, party) = CreateApplication();

        Assert.True(application.EmptyBackpack(party.Id, [new BackpackCondition(BackpackConditionKind.LevelBelow, 2)]));

        Assert.All(party.Members, hero =>
        {
            Assert.Equal(0, hero.Inventory.GetQuantity("pebble", 1));
            Assert.Equal(3, hero.Inventory.GetQuantity("crystal", 4));
        });
        Assert.Equal(2, application.ActivityHistory.Entries.Count(entry => entry.Kind == ActivityEventKind.ItemDiscarded));
    }

    [Fact]
    public void A_locked_stack_cannot_be_discarded_or_sold_but_can_be_handed_over()
    {
        var (application, party) = CreateApplication();
        var (giver, receiver) = (party.Members[0], party.Members[1]);
        Assert.True(application.SetItemLocked(giver, "pebble", 1, true));

        Assert.False(application.DiscardItem(party.Id, giver, "pebble", 1, 1));
        Assert.True(application.EmptyBackpack(party.Id, [new BackpackCondition(BackpackConditionKind.LevelBelow, 2)]));
        Assert.Equal(30, giver.Inventory.GetQuantity("pebble", 1));
        Assert.True(application.TransferItem(giver, receiver, "pebble", 1, 5));
        Assert.Equal(25, giver.Inventory.GetQuantity("pebble", 1));
    }

    [Fact]
    public void Units_added_to_a_locked_stack_are_locked_too()
    {
        var hero = TestObjectMother.CreateCreature("Ayla");
        hero.Inventory.AddItem(Pebble);
        hero.Inventory.SetLocked("pebble", 1, true);

        hero.Inventory.AddItem(Pebble);

        Assert.True(hero.Inventory.GetItem("pebble", 1)!.Locked);
        Assert.Equal(60, hero.Inventory.GetQuantity("pebble", 1));
    }

    [Fact]
    public void Recording_the_emptying_adds_a_step_the_party_program_can_run_and_the_save_keeps()
    {
        var (application, party) = CreateApplication();
        application.StartRecordingMacro(party.Id);
        application.EmptyBackpack(party.Id, [new BackpackCondition(BackpackConditionKind.UnitsAbove, 20)]);
        var macro = application.SaveRecordingMacro(party.Id, "Tidy");
        var action = Assert.IsType<EmptyBackpackMacroAction>(Assert.Single(macro.Actions));
        Assert.Equal(20, Assert.Single(action.Conditions).Value);

        var restored = SaveRestorer.Restore(application.CreateSaveData(DateTimeOffset.UnixEpoch), application.World, application.Config,
            TestObjectMother.CreateMonster);
        var restoredAction = Assert.IsType<EmptyBackpackMacroAction>(Assert.Single(Assert.Single(restored.Parties.Get(party.Id).Automation.Macros).Actions));
        Assert.Equal(BackpackConditionKind.UnitsAbove, Assert.Single(restoredAction.Conditions).Kind);

        var hero = party.Members[0];
        hero.Inventory.AddItem(Pebble);
        application.AddMacroToProgram(party.Id, macro.Id, RepeatPolicy.Once);
        application.PlayProgram(party.Id);
        application.Update(1);

        Assert.Equal(20, hero.Inventory.GetQuantity("pebble", 1));
    }

    [Fact]
    public void Locks_survive_a_save()
    {
        var (application, party) = CreateApplication();
        application.SetItemLocked(party.Members[0], "pebble", 1, true);

        var restored = SaveRestorer.Restore(application.CreateSaveData(DateTimeOffset.UnixEpoch), application.World, application.Config,
            TestObjectMother.CreateMonster);

        var members = restored.Parties.Get(party.Id).Members;
        Assert.True(members[0].Inventory.GetItem("pebble", 1)!.Locked);
        Assert.False(members[1].Inventory.GetItem("pebble", 1)!.Locked);
    }

    private static (GameApplication Application, GameParty Party) CreateApplication()
    {
        var party = new GameParty("party", new TilePosition(0, 0));
        foreach (var name in new[] { "Ayla", "Bram" })
        {
            var hero = TestObjectMother.CreateCreature(name);
            hero.Inventory.AddItem(Pebble);
            hero.Inventory.AddItem(Crystal);
            party.AddMember(hero);
        }

        var application = new GameApplication(TestObjectMother.CreateWorld(new SequenceRandomSource()), [party],
            TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster);
        return (application, party);
    }
}
