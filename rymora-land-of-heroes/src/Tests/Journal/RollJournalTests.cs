using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Journal;
using RymoraLandOfHeroes.Core.Loot;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Journal;

public sealed class RollJournalTests
{
    private static readonly TilePosition Site = new(0, 0);
    private static readonly RollJournalContext Context = new("party-1", 12.5, 3, 4, 2, null, RollActorSide.Hero);

    [Fact]
    public void A_skill_test_carries_every_input_of_its_total_and_the_level_it_was_made_against()
    {
        var hero = TestObjectMother.CreateCreature("Ayla");
        hero.Skills[SkillType.Mining].AddPoints(15);
        hero.Attributes[AttributeType.Strength].AddPoints(10);
        var config = SkillTestConfig.Default;
        var tester = new SkillTester(config, new SequenceRandomSource(40), new SequenceRandomSource(10_000, 10_000), config.GatheringAndCrafting);
        RollResult? rolled = null;

        tester.Roll(hero, SkillType.Mining, targetLevel: 3, RollKind.Collection, roll => rolled ??= roll);

        var detail = rolled!.Value.Detail!;
        var inputs = detail.Terms!["skillPoints"] + detail.Terms["attributePoints"];
        Assert.Equal(rolled.Value.Total, 40 + inputs * detail.Terms["pointsMultiplier"]);
        Assert.Equal(3, detail.TargetLevel);
        Assert.Equal((SkillType.Mining.ToString(), AttributeType.Strength.ToString()), (detail.Skill, detail.Attribute));
    }

    [Fact]
    public void A_loot_roll_is_linked_to_the_level_of_the_monster_that_dropped_it()
    {
        var monster = TestObjectMother.CreateCreature("Wolf", level: 7);
        var fang = new ItemTemplate("fang", "Wolf Fang", 1, 0.1f, ItemUses.Ingredient);
        var rolls = new List<RollResult>();

        new LootRoller(new SequenceRandomSource(1)).Roll([(monster, (IReadOnlyList<ItemDrop>)[new ItemDrop(fang, 50)])], rolls.Add);

        var roll = Assert.Single(rolls);
        Assert.Equal((RollKind.LootDrop, "Wolf", 7f), (roll.Kind, roll.Actor, roll.Detail!.ActorLevel));
        Assert.Equal(50, roll.Detail.Terms!["chancePercent"]);
    }

    [Fact]
    public void A_hit_in_combat_is_journaled_with_both_sides_inputs_and_levels()
    {
        var journal = new CapturingRollJournal();
        var application = CreateApplication(journal);
        application.StartCombat("party-1", new EncounterTemplate("goblin", "Goblin",
            [new CreatureTemplate("Goblin", new SpriteReference("goblin"))]));

        application.Update(1);

        var hit = journal.Entries.First(entry => entry is { Kind: RollKind.Hit, Actor: "Hero" });
        var ownInputs = hit.Terms!.Where(term => !term.Key.StartsWith(RollDetail.OpponentPrefix)).Sum(term => term.Value);
        var opponentInputs = hit.Terms!.Where(term => term.Key.StartsWith(RollDetail.OpponentPrefix)).Sum(term => term.Value);
        Assert.Equal(hit.Die + ownInputs, hit.Total);
        Assert.Equal(opponentInputs, hit.Threshold);
        Assert.Equal(hit.Total - hit.Threshold, hit.Margin);
        Assert.Equal((RollActorSide.Hero, "Goblin", 1f), (hit.ActorSide, hit.Target, hit.TargetLevel));
        Assert.Equal("party-1", hit.PartyId);
        Assert.NotNull(hit.EncounterId);
    }

    [Fact]
    public void Every_roll_of_a_combat_reaches_the_journal_not_only_the_ones_the_history_shows()
    {
        var journal = new CapturingRollJournal();
        var application = CreateApplication(journal);
        application.SetAdvancedHistoryEnabled(false);
        application.StartCombat("party-1", new EncounterTemplate("goblin", "Goblin",
            [new CreatureTemplate("Goblin", new SpriteReference("goblin"))]));

        application.Update(1);

        Assert.Equal(2, journal.Entries.Count(entry => entry.Kind == RollKind.Initiative));
    }

    [Fact]
    public void The_file_journal_writes_one_json_line_for_each_roll_and_the_levels_of_the_entry()
    {
        var directory = Path.Combine(Path.GetTempPath(), "roll-journal-" + Guid.NewGuid().ToString("N"));
        try
        {
            var journal = new JsonlRollJournal(directory, DateTime.UtcNow);
            var roll = new RollResult(RollKind.Hit, 57, 1, 100, 93, 88, true, "Ayla", "Wolf",
                Detail: new RollDetail(ActorLevel: 1, ActorPoints: 40, TargetLevel: 7, Terms: RollDetail.TermsOf(("skillPoints", 12))));
            journal.Record(RollJournalEntry.From(roll, Context, DateTime.UtcNow));
            journal.Record(RollJournalEntry.From(roll with { Value = 58 }, Context, DateTime.UtcNow));

            journal.Dispose();

            var lines = File.ReadAllLines(journal.FilePath);
            Assert.Equal(2, lines.Length);
            using var first = JsonDocument.Parse(lines[0]);
            var root = first.RootElement;
            Assert.Equal(("hit", 57, 5, 7, 12), (root.GetProperty("kind").GetString(), root.GetProperty("die").GetInt32(),
                root.GetProperty("margin").GetInt32(), root.GetProperty("targetLevel").GetInt32(), root.GetProperty("terms").GetProperty("skillPoints").GetInt32()));
            Assert.Equal((1, "hero", 2), (root.GetProperty("sequence").GetInt32(), root.GetProperty("actorSide").GetString(), root.GetProperty("zoneLevel").GetInt32()));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void A_new_game_removes_the_journals_of_earlier_runs_and_only_those()
    {
        var directory = Path.Combine(Path.GetTempPath(), "roll-journal-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "rolls-old.jsonl"), "{}");
            File.WriteAllText(Path.Combine(directory, "notes.txt"), "keep");

            JsonlRollJournal.DeleteAll(directory);

            Assert.Equal(["notes.txt"], Directory.EnumerateFiles(directory).Select(Path.GetFileName));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static GameApplication CreateApplication(IRollJournal journal)
    {
        var party = new GameParty("party-1", Site);
        party.AddMember(TestObjectMother.CreateCreature("Hero"));
        var config = TestObjectMother.CreateGameConfig();
        var application = new GameApplication(
            TestObjectMother.CreateWorld(new SequenceRandomSource(1)),
            [party],
            config with { Combat = config.Combat with { HitRollRange = new RollRange(6, 6) } },
            (template, level) => TestObjectMother.CreateCreature(template.CreatureName, new LifeConfig(28, 0), level),
            new FixedRandomSource(6),
            progressionRandomSource: new FixedRandomSource(10_000),
            initiativeRandomSource: new SequenceRandomSource(100, 1));
        application.RollJournal = journal;
        return application;
    }

    private sealed class CapturingRollJournal : IRollJournal
    {
        public List<RollJournalEntry> Entries { get; } = [];

        public void Record(RollJournalEntry entry) => Entries.Add(entry);
    }
}
