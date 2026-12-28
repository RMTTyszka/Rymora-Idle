using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.ObjectMothers;

internal static class ApplicationObjectMother
{
    public static (GameApplication Application, Creature Hero, ItemTemplate Stone, ItemCatalog Items) WithAnimaStones(
        int quantity, bool powerAlreadyKnown = false, bool exclusive = false)
    {
        var source = PowerCatalog.Default.Find("GoblinPunch")!;
        var power = exclusive
            ? source with { Id = "headbutt-id", Name = "Headbutt", IsDefault = false, Owner = new(PowerOwnerKind.Monster, "goblin-id") }
            : source;
        var stone = new ItemTemplate("goblin-anima-stone", "Goblin Anima Stone", 1, 0, ItemUses.Consumable,
            animaStone: new AnimaStoneLearning(power.Id, 3));
        var items = new ItemCatalog([stone]);
        var hero = TestObjectMother.CreateCreature("Hero");
        hero.Inventory.AddItem(Item.FromTemplate(stone, quantity));
        var party = new GameParty("party", new TilePosition(0, 0));
        party.AddMember(hero);
        if (powerAlreadyKnown)
        {
            var other = TestObjectMother.CreateCreature("Other Hero");
            other.Knowledge.LearnPower(power.Id);
            party.AddMember(other);
        }

        var application = new GameApplication(TestObjectMother.CreateWorld(new SequenceRandomSource()), [party],
            TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster, items: items,
            powers: exclusive ? new PowerCatalog([.. PowerCatalog.Default.All, power]) : PowerCatalog.Default);
        return (application, hero, stone, items);
    }

    public static MiningUpdateScenario ApplicationWithMineActionQueued()
    {
        var party = new GameParty("party-1", new TilePosition(0, 0));
        party.AddMember(TestObjectMother.CreateCreature("Miner"));
        var application = new GameApplication(
            TestObjectMother.CreateWorld(
                random: new SequenceRandomSource(1),
                minePositions: new[] { new TilePosition(0, 0) }),
            new[] { party },
            TestObjectMother.CreateGameConfig(),
            TestObjectMother.CreateMonster,
            new SequenceRandomSource(1));
        application.EnqueueAction("party-1", new PartyActionRequest(
            PartyActionType.Mine,
            PartyActionEndType.ByCount,
            TimeToExecute: 1,
            LimitCount: 1,
            ItemName: "Iron",
            ItemLevel: 1,
            ItemWeight: 3));

        return new MiningUpdateScenario(
            InputApplication: application,
            InputDeltaTime: 1,
            AssertParty: party,
            AssertItemName: "Iron",
            AssertItemLevel: 1,
            ExpectedQuantity: 1);
    }

    public static TravelUpdateScenario ApplicationWithTravelActionQueued(
        float encounterProbability = 0,
        float encounterRampPerSecond = 0,
        float encounterRampMaxBonus = 0,
        IReadOnlyList<int>? worldRandomRolls = null,
        IReadOnlyList<int>? combatRandomRolls = null,
        TilePosition? destination = null)
    {
        var party = new GameParty("party-1", new TilePosition(0, 0));
        var hero = TestObjectMother.CreateCreature("Hero");
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Greatsword", attackSpeed: 1, baseDamage: 100);
        party.AddMember(hero);
        var target = destination ?? new TilePosition(1, 0);
        var application = new GameApplication(
            TestObjectMother.CreateWorld(random: new SequenceRandomSource((worldRandomRolls ?? new[] { 1, 0, 1 }).ToArray())),
            new[] { party },
            TestObjectMother.CreateGameConfig(encounterProbability, encounterRampPerSecond, encounterRampMaxBonus),
            (_, _) => TestObjectMother.CreateCreature("Goblin", new LifeConfig(1, 0)),
            new SequenceRandomSource((combatRandomRolls ?? new[] { 1, 1 }).ToArray()),
            initiativeRandomSource: new SequenceRandomSource(100, 1));
        application.SelectParty("party-1");
        application.EnqueueAction("party-1", new PartyActionRequest(
            PartyActionType.Travel,
            PartyActionEndType.ByCount,
            TimeToExecute: 1,
            Destination: target));

        return new TravelUpdateScenario(
            InputApplication: application,
            InputDeltaTime: 1,
            AssertParty: party,
            ExpectedPosition: target,
            ExpectedIsInCombat: encounterProbability > 0);
    }

    public static CombatUpdateScenario ApplicationWithActiveWinningCombat()
    {
        var scenario = ApplicationWithTravelActionQueued(encounterProbability: 100);
        scenario.InputApplication.Update(scenario.InputDeltaTime);

        return new CombatUpdateScenario(
            InputApplication: scenario.InputApplication,
            InputDeltaTime: 1,
            ExpectedActiveCombats: 0);
    }

    public static AutomationProgramScenario ApplicationWithMiningProgram()
    {
        var party = new GameParty("party-1", new TilePosition(0, 0));
        party.AddMember(TestObjectMother.CreateCreature("Miner"));
        var macro = new PartyMacro("macro-1", "Mine Iron");
        macro.AddAction(MacroObjectMother.Travel("move-1", new TilePosition(1, 0)));
        macro.AddAction(MacroObjectMother.Gather("mine-1", PartyActionType.Mine, "Iron", 1, 3, RepeatPolicy.Once));
        party.Automation.AddMacro(macro);
        party.Automation.Program.AddStep("macro-1", RepeatPolicy.Once);

        var application = new GameApplication(
            TestObjectMother.CreateWorld(
                random: new SequenceRandomSource(1),
                minePositions: new[] { new TilePosition(1, 0) }),
            new[] { party },
            TestObjectMother.CreateGameConfig(),
            TestObjectMother.CreateMonster,
            new SequenceRandomSource(1));

        return new AutomationProgramScenario(application, party);
    }

    public static AutomationProgramScenario ApplicationWithInvalidMiningProgram()
    {
        var party = new GameParty("party-1", new TilePosition(0, 0));
        party.AddMember(TestObjectMother.CreateCreature("Miner"));
        var macro = new PartyMacro("macro-1", "Invalid Mine");
        macro.AddAction(MacroObjectMother.Gather("mine-1", PartyActionType.Mine, "Iron", 1, 3, RepeatPolicy.Once));
        party.Automation.AddMacro(macro);
        party.Automation.Program.AddStep("macro-1", RepeatPolicy.Once);

        var application = new GameApplication(
            TestObjectMother.CreateWorld(random: new SequenceRandomSource(1)),
            new[] { party },
            TestObjectMother.CreateGameConfig(),
            TestObjectMother.CreateMonster,
            new SequenceRandomSource(1));

        return new AutomationProgramScenario(application, party);
    }

    public static AutomationProgramScenario ApplicationWithMiningProgramWithoutHero()
    {
        var party = new GameParty("party-1", new TilePosition(0, 0));
        var macro = new PartyMacro("macro-1", "Mine Iron");
        macro.AddAction(MacroObjectMother.Travel("move-1", new TilePosition(1, 0)));
        macro.AddAction(MacroObjectMother.Gather("mine-1", PartyActionType.Mine, "Iron", 1, 3, RepeatPolicy.Once));
        party.Automation.AddMacro(macro);
        party.Automation.Program.AddStep("macro-1", RepeatPolicy.Once);

        var application = new GameApplication(
            TestObjectMother.CreateWorld(
                random: new SequenceRandomSource(1),
                minePositions: new[] { new TilePosition(1, 0) }),
            new[] { party },
            TestObjectMother.CreateGameConfig(),
            TestObjectMother.CreateMonster,
            new SequenceRandomSource(1));

        return new AutomationProgramScenario(application, party);
    }

    public static AutomationProgramScenario ApplicationWithMiningProgramWithDeadHero()
    {
        var party = new GameParty("party-1", new TilePosition(0, 0));
        var hero = TestObjectMother.CreateCreature("Miner");
        hero.TakeDamage(hero.MaxLife);
        party.AddMember(hero);
        var macro = new PartyMacro("macro-1", "Mine Iron");
        macro.AddAction(MacroObjectMother.Travel("move-1", new TilePosition(1, 0)));
        macro.AddAction(MacroObjectMother.Gather("mine-1", PartyActionType.Mine, "Iron", 1, 3, RepeatPolicy.Once));
        party.Automation.AddMacro(macro);
        party.Automation.Program.AddStep("macro-1", RepeatPolicy.Once);

        var application = new GameApplication(
            TestObjectMother.CreateWorld(
                random: new SequenceRandomSource(1),
                minePositions: new[] { new TilePosition(1, 0) }),
            new[] { party },
            TestObjectMother.CreateGameConfig(),
            TestObjectMother.CreateMonster,
            new SequenceRandomSource(1));

        return new AutomationProgramScenario(application, party);
    }
}

internal sealed record MiningUpdateScenario(
    GameApplication InputApplication,
    float InputDeltaTime,
    GameParty AssertParty,
    string AssertItemName,
    int AssertItemLevel,
    int ExpectedQuantity);

internal sealed record TravelUpdateScenario(
    GameApplication InputApplication,
    float InputDeltaTime,
    GameParty AssertParty,
    TilePosition ExpectedPosition,
    bool ExpectedIsInCombat);

internal sealed record CombatUpdateScenario(GameApplication InputApplication, float InputDeltaTime, int ExpectedActiveCombats);

internal sealed record AutomationProgramScenario(GameApplication InputApplication, GameParty AssertParty);
