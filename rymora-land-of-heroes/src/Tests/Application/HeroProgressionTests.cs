using RymoraLandOfHeroes.Core.Application;
using System.Text.Json;
using System.Text.Json.Nodes;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class HeroProgressionTests
{
    private static readonly TilePosition Site = new(0, 0);

    [Theory]
    [InlineData(1, 10)]
    [InlineData(2, 12)]
    public void Hero_attack_trains_using_the_target_monster_level(int monsterLevel, int expectedPoints)
    {
        var hero = TestObjectMother.CreateCreature("Hero");
        var monster = TestObjectMother.CreateCreature("Goblin", new LifeConfig(1000, 0), monsterLevel);
        hero.Skills[SkillType.Swordmanship].AddPoints(5);
        monster.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow claws", 100);
        var combat = new CombatInstance([hero], [monster], TestObjectMother.CreateGameConfig().Combat,
            new SequenceRandomSource(1, 1),
            progressionRandomSource: new SequenceRandomSource(Enumerable.Repeat(1, 10).ToArray()),
            initiativeRandomSource: new SequenceRandomSource(100, 1));

        combat.RunTurn(1);

        Assert.Equal(expectedPoints, hero.Skills[SkillType.Swordmanship].Points);
    }

    [Theory]
    [InlineData(1, 10)]
    [InlineData(2, 11)]
    public void Hero_defense_trains_using_the_attacking_monster_level(int monsterLevel, int expectedPoints)
    {
        var hero = TestObjectMother.CreateCreature("Hero");
        var monster = TestObjectMother.CreateCreature("Goblin", new LifeConfig(1000, 0), monsterLevel);
        hero.Attributes[AttributeType.Agility].AddPoints(5);
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow sword", 100);
        var combat = new CombatInstance([hero], [monster], TestObjectMother.CreateGameConfig().Combat,
            new SequenceRandomSource(1, 1),
            progressionRandomSource: new SequenceRandomSource(Enumerable.Repeat(1, 10).ToArray()),
            initiativeRandomSource: new SequenceRandomSource(1, 100));

        combat.RunTurn(1);

        Assert.Equal(expectedPoints, hero.Attributes[AttributeType.Agility].Points);
    }

    [Theory]
    [InlineData(1, 4, false, 15)]
    [InlineData(2, 4, false, 16)]
    [InlineData(2, 4, true, 16)]
    public void Healing_uses_the_exact_mean_level_of_all_encounter_monsters(int firstLevel, int secondLevel, bool secondDead, int expectedPoints)
    {
        var hero = TestObjectMother.CreateCreature("Healer");
        hero.Skills[SkillType.Healing].AddPoints(10);
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow sword", 100);
        hero.SetCombatStrategy([new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.Always)]);
        var first = TestObjectMother.CreateCreature("First", new LifeConfig(1000, 0), firstLevel);
        var second = TestObjectMother.CreateCreature("Second", new LifeConfig(1000, 0), secondLevel);
        first.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow claws", 100);
        second.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow claws", 100);
        if (secondDead)
        {
            second.TakeDamage(second.Life);
        }
        var combat = new CombatInstance([hero], [first, second], TestObjectMother.CreateGameConfig().Combat,
            new SequenceRandomSource(5),
            progressionRandomSource: new SequenceRandomSource(1, 1, 1),
            initiativeRandomSource: new SequenceRandomSource(100, 50, 1));

        combat.RunTurn(6);

        Assert.Contains(combat.RecentEvents, entry => entry.Type == CombatEventType.Healed);
        Assert.Equal(expectedPoints, hero.Skills[SkillType.Healing].Points);
    }

    [Theory]
    [InlineData(1, 10)]
    [InlineData(2, 12)]
    public void Offensive_power_uses_the_level_of_its_actual_target(int targetLevel, int expectedPoints)
    {
        var hero = TestObjectMother.CreateCreature("Hero");
        hero.Skills[SkillType.Wrestling].AddPoints(5);
        hero.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow sword", 100);
        hero.SetCombatStrategy([new(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(50))]);
        var target = TestObjectMother.CreateCreature("Target", new LifeConfig(1000, 0), targetLevel);
        target.TakeDamage(600);
        target.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow claws", 100);
        var other = TestObjectMother.CreateCreature("Other", new LifeConfig(1000, 0), 5);
        other.Properties[PropertyType.Threat].AddPoints(100);
        other.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow claws", 100);
        var combat = new CombatInstance([hero], [target, other], TestObjectMother.CreateGameConfig().Combat,
            new SequenceRandomSource(50, 7), progressionRandomSource: new SequenceRandomSource(Enumerable.Repeat(1, 10).ToArray()),
            initiativeRandomSource: new SequenceRandomSource(100, 50, 1));

        combat.RunTurn(6);

        var hit = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.PowerHit);
        Assert.Same(target, hit.Target.Creature);
        Assert.Equal(expectedPoints, hero.Skills[SkillType.Wrestling].Points);
    }

    [Fact]
    public void Old_combat_saves_use_the_restored_monster_level_for_progression()
    {
        var application = CreateApplication(PartyActionType.Mine, new SequenceRandomSource(), locationLevel: 2);
        var hero = application.Parties.Get("party-1").Leader!;
        hero.Skills[SkillType.Swordmanship].AddPoints(5);
        application.StartCombat("party-1", new EncounterTemplate("goblin", "Goblin",
            [new CreatureTemplate("Goblin", new SpriteReference("goblin"))]));
        var payload = JsonSerializer.SerializeToNode(application.CreateSaveData(DateTimeOffset.UnixEpoch))!;
        var combat = payload["ActiveCombats"]![0]!.AsObject();
        combat["ChallengeLevel"] = 5;
        combat["Monsters"]![0]!["Creature"]!["Level"] = 1;
        var save = payload.Deserialize<SaveData>()!;
        var restored = SaveRestorer.Restore(save, application.World, application.Config,
            TestObjectMother.CreateMonster, new SequenceRandomSource(2, 2),
            progressionRandomSource: new SequenceRandomSource(Enumerable.Repeat(1, 10).ToArray()));

        restored.Update(1);

        Assert.Equal(1, restored.ActiveCombats["party-1"].Monsters[0].Creature.Level);
        Assert.Equal(10, restored.Parties.Get("party-1").Leader!.Skills[SkillType.Swordmanship].Points);
    }

    [Theory]
    [InlineData(PartyActionType.Mine, SkillType.Mining)]
    [InlineData(PartyActionType.CutWood, SkillType.Lumberjacking)]
    public void Collection_trains_the_used_skill_and_the_points_survive_a_save(
        PartyActionType action, SkillType skill)
    {
        var application = CreateApplication(action, new SequenceRandomSource(200, 200, 200, 200));
        var hero = application.Parties.Get("party-1").Leader!;
        Assert.True(application.StartGatheringActivity("party-1", action, new MaterialItem("Material", 1, 3)));

        application.Update(2);

        Assert.Equal(6, hero.Skills[skill].Points);
        Assert.Equal(5, hero.Skills[SkillType.Swordmanship].Points);
        Assert.Equal(5, hero.Attributes[AttributeType.Strength].Points);
        var restored = SaveRestorer.Restore(application.CreateSaveData(DateTimeOffset.UnixEpoch),
            application.World, application.Config, TestObjectMother.CreateMonster);
        Assert.Equal(6, restored.Parties.Get("party-1").Leader!.Skills[skill].Points);
    }

    [Fact]
    public void Level_one_material_stops_training_a_skill_with_ten_points()
    {
        var application = CreateApplication(PartyActionType.Mine, new SequenceRandomSource(10_000));
        var party = application.Parties.Get("party-1");
        party.Leader!.Skills[SkillType.Mining].AddPoints(5);
        application.StartGatheringActivity("party-1", PartyActionType.Mine, new MaterialItem("Iron", 1, 3));

        application.Update(1);

        Assert.Equal(10, party.Leader.Skills[SkillType.Mining].Points);
        Assert.Equal(1, party.Leader!.Inventory.GetQuantity("Iron", 1));
    }

    [Fact]
    public void Advanced_history_records_real_collection_and_training_rolls_only_while_enabled()
    {
        var application = CreateApplication(PartyActionType.Mine, new SequenceRandomSource(200, 10_000, 201, 10_000));
        Assert.False(application.ActivityHistory.AdvancedEnabled);
        application.StartGatheringActivity("party-1", PartyActionType.Mine, new MaterialItem("Iron", 1, 3));
        application.Update(1);
        Assert.DoesNotContain(application.ActivityHistory.EntriesWithRolls, entry => entry.Roll.HasValue);

        application.SetAdvancedHistoryEnabled(true);
        application.Update(1);

        var entries = application.ActivityHistory.EntriesWithRolls.Where(entry => entry.Roll.HasValue).ToArray();
        Assert.Collection(entries,
            entry =>
            {
                Assert.Equal("party-1", entry.PartyId);
                Assert.Equal(new RollResult(RollKind.Collection, 1, 1, 100, 45, 0, true, Actor: "Hero", Subject: "Iron"), entry.Roll);
            },
            entry =>
            {
                var roll = entry.Roll!.Value;
                Assert.Equal(RollKind.SkillProgression, roll.Kind);
                Assert.Equal("Mining", roll.Subject);
                Assert.Equal(201, roll.Value);
                Assert.Equal(10000, roll.Max);
                Assert.False(roll.Success);
            },
            entry =>
            {
                var roll = entry.Roll!.Value;
                Assert.Equal(RollKind.AttributeProgression, roll.Kind);
                Assert.Equal("Strength", roll.Subject);
                Assert.False(roll.Success);
            });
        Assert.DoesNotContain(application.ActivityHistory.Entries, entry => entry.Roll.HasValue);

        var restored = SaveRestorer.Restore(application.CreateSaveData(DateTimeOffset.UnixEpoch),
            application.World, application.Config, TestObjectMother.CreateMonster, new SequenceRandomSource(2),
            progressionRandomSource: new SequenceRandomSource(1, 10_000));
        Assert.True(restored.ActivityHistory.AdvancedEnabled);
        Assert.Equal(entries, restored.ActivityHistory.EntriesWithRolls.Where(entry => entry.Roll.HasValue));
        restored.SetAdvancedHistoryEnabled(false);
        restored.Update(1);

        Assert.Equal(entries, restored.ActivityHistory.EntriesWithRolls.Where(entry => entry.Roll.HasValue));
        Assert.Equal(3, restored.Parties.Get("party-1").Leader!.Inventory.GetQuantity("Iron", 1));
    }

    [Fact]
    public void Restored_combat_trains_hero_stats_at_the_location_level_and_updates_max_life()
    {
        var application = CreateApplication(PartyActionType.Mine, new SequenceRandomSource(), new LifeConfig(100, 20), locationLevel: 2,
            hitRoll: 6);
        var hero = application.Parties.Get("party-1").Leader!;
        hero.Attributes[AttributeType.Agility].AddPoints(5);
        application.SetAdvancedHistoryEnabled(true);
        var original = application.StartCombat("party-1", new EncounterTemplate("goblin", "Goblin",
            [new CreatureTemplate("Goblin", new SpriteReference("goblin"))]));
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);

        var restored = SaveRestorer.Restore(save, application.World, application.Config with { Life = new LifeConfig(100, 20) },
            TestObjectMother.CreateMonster, new SequenceRandomSource(6, 6),
            progressionRandomSource: new SequenceRandomSource(Enumerable.Repeat(1, 9).ToArray()));
        var combat = restored.ActiveCombats["party-1"];
        Assert.Equal(original.Heroes[0].MainHandCooldown.Progress, combat.Heroes[0].MainHandCooldown.Progress);
        Assert.Equal(original.Monsters[0].MainHandCooldown.Progress, combat.Monsters[0].MainHandCooldown.Progress);
        hero = restored.Parties.Get("party-1").Leader!;
        restored.Update(1);

        Assert.Equal(10, hero.Attributes[AttributeType.Agility].Points);
        Assert.Equal(7, hero.Attributes[AttributeType.Strength].Points);
        Assert.Equal(6, hero.Attributes[AttributeType.Vitality].Points);
        Assert.Equal(7, hero.Skills[SkillType.Swordmanship].Points);
        Assert.Equal(6, hero.Skills[SkillType.Armslore].Points);
        Assert.Equal(6, hero.Skills[SkillType.Parry].Points);
        Assert.Equal(5, hero.Skills[SkillType.Tactics].Points);
        Assert.Equal(124, hero.MaxLife, 4);
        Assert.Equal(5, combat.Monsters[0].Creature.Skills[SkillType.Swordmanship].Points);
        var rolls = restored.ActivityHistory.EntriesWithRolls.Where(entry => entry.Roll.HasValue).Select(entry => entry.Roll!.Value).ToArray();
        Assert.Equal(2, rolls.Count(roll => roll.Kind == RollKind.Initiative));
        Assert.Equal(new[] { RollKind.Hit, RollKind.SkillProgression, RollKind.AttributeProgression, RollKind.Evade },
            rolls.Where(roll => roll.Kind != RollKind.Initiative).Take(4).Select(roll => roll.Kind));
        var hit = Assert.Single(rolls, roll => roll.Kind == RollKind.Hit && roll.Actor == "Hero");
        Assert.Equal((6, 6, 6), (hit.Value, hit.Min, hit.Max));
        Assert.Equal((16f, 10f), (hit.Total, hit.Threshold));
        Assert.Equal("Goblin", hit.Target);
        Assert.True(hit.Success);
        Assert.Contains(rolls, roll => roll.Kind == RollKind.Evade && roll.Actor == "Goblin" && roll.Value == 0);
        Assert.Contains(rolls, roll => roll.Kind == RollKind.AttributeProgression && roll.Subject == "Vitality" && roll.Value == 1);
    }

    private static GameApplication CreateApplication(
        PartyActionType action, SequenceRandomSource progression, LifeConfig? life = null, int locationLevel = 1, int hitRoll = 2)
    {
        var party = new GameParty("party-1", Site);
        party.AddMember(TestObjectMother.CreateCreature("Hero", life));
        var config = TestObjectMother.CreateGameConfig();
        var sourceWorld = TestObjectMother.CreateWorld(new SequenceRandomSource(1),
            minePositions: action == PartyActionType.Mine ? [Site] : [],
            forestPositions: action == PartyActionType.CutWood ? [Site] : []);
        var world = new WorldState(sourceWorld.Tiles.Select(tile => tile.Position == Site
            ? tile with { Zone = tile.Zone! with { Level = locationLevel } }
            : tile));
        return new GameApplication(
            world,
            [party],
            config with { Combat = config.Combat with { HitRollRange = new RollRange(hitRoll, hitRoll) } },
            (template, level) => TestObjectMother.CreateCreature(template.CreatureName, new LifeConfig(28, 0), level),
            new SequenceRandomSource(1, 1),
            progressionRandomSource: progression,
            initiativeRandomSource: new SequenceRandomSource(100, 1));
    }
}
