using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class CombatKnowledgeTests
{
    private static readonly CombatKnowledgeData StartingKnowledge =
        new([], [CombatRuleCondition.LifeAtMost, CombatRuleCondition.LifeAtLeast], [CombatRuleValue.Life(50)]);

    private static readonly CombatStrategyRule HealBelowHalf =
        new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.LifeAtMost, CombatRuleValue.Life(50));

    [Fact]
    public void A_rule_is_allowed_only_when_its_power_condition_and_value_are_known()
    {
        var knowledge = new CombatKnowledge();
        knowledge.LearnAll(StartingKnowledge);
        Assert.False(knowledge.Allows(HealBelowHalf, PowerCatalog.Default));

        knowledge.LearnPower("Heal");

        Assert.True(knowledge.Allows(HealBelowHalf, PowerCatalog.Default));
        Assert.False(knowledge.Allows(HealBelowHalf with { Value = CombatRuleValue.Life(40) }, PowerCatalog.Default));
        Assert.False(knowledge.Allows(HealBelowHalf with { Condition = CombatRuleCondition.Always }, PowerCatalog.Default));
    }

    [Fact]
    public void A_rule_power_is_known_whatever_its_condition_and_value()
    {
        var knowledge = new CombatKnowledge();
        Assert.False(knowledge.KnowsPower(HealBelowHalf, PowerCatalog.Default));

        knowledge.LearnPower("Heal");

        Assert.True(knowledge.KnowsPower(HealBelowHalf, PowerCatalog.Default));
        Assert.False(knowledge.KnowsPower(HealBelowHalf with { Power = CombatPower.GoblinPunch, Target = CombatRuleTarget.Enemies }, PowerCatalog.Default));
    }

    [Fact]
    public void Always_does_not_need_a_known_value()
    {
        var knowledge = new CombatKnowledge();
        knowledge.LearnPower("Heal");
        knowledge.LearnCondition(CombatRuleCondition.Always);

        Assert.True(knowledge.Allows(HealBelowHalf with { Condition = CombatRuleCondition.Always, Value = null }, PowerCatalog.Default));
    }

    [Fact]
    public void A_default_power_rule_without_id_matches_the_power_id_it_resolves_to()
    {
        var powers = new PowerCatalog([new PowerDefinition("heal-guid", "Heal", CombatPower.Heal, 6, 5, 15, [], IsDefault: true)]);
        var knowledge = new CombatKnowledge();
        knowledge.LearnAll(StartingKnowledge with { PowerIds = ["heal-guid"] });

        Assert.True(knowledge.Allows(HealBelowHalf, powers));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Learning_a_life_value_outside_zero_to_one_hundred_is_rejected(int lifePercent)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatKnowledge().LearnValue(CombatRuleValue.Life(lifePercent)));
    }

    [Fact]
    public void Hero_strategy_only_accepts_rules_built_from_known_items()
    {
        var application = CreateApplication(out var hero);

        Assert.Throws<InvalidOperationException>(() => application.SetCombatStrategy(hero, [HealBelowHalf]));
        Assert.Empty(hero.CombatStrategy);

        hero.Knowledge.LearnPower("Heal");
        application.SetCombatStrategy(hero, [HealBelowHalf]);

        Assert.Equal(HealBelowHalf, Assert.Single(hero.CombatStrategy));
    }

    [Fact]
    public void Strategy_cannot_be_set_through_the_application_for_a_creature_outside_the_parties()
    {
        var application = CreateApplication(out _);
        var stranger = TestObjectMother.CreateCreature("Stranger");

        Assert.Throws<ArgumentException>(() => application.SetCombatStrategy(stranger, []));
    }

    [Fact]
    public void Starting_knowledge_with_an_unknown_power_is_rejected()
    {
        var config = TestObjectMother.CreateGameConfig() with { StartingKnowledge = StartingKnowledge with { PowerIds = ["missing"] } };

        Assert.Throws<ArgumentException>(() => new GameApplication(
            TestObjectMother.CreateWorld(new SequenceRandomSource()), [], config, (template, _) => TestObjectMother.CreateMonster(template)));
    }

    [Fact]
    public void Knowledge_survives_a_json_round_trip()
    {
        var application = CreateApplication(out var hero);
        hero.Knowledge.LearnPower("GoblinPunch");
        hero.Knowledge.LearnValue(CombatRuleValue.Life(25));

        var restored = Restore(application, RoundTrip(application.CreateSaveData(DateTimeOffset.UnixEpoch)));
        var knowledge = restored.Parties.Get("party-1").Members[0].Knowledge;

        Assert.Equal(["GoblinPunch"], knowledge.PowerIds);
        Assert.Equal([CombatRuleCondition.LifeAtMost, CombatRuleCondition.LifeAtLeast], knowledge.Conditions.Order());
        Assert.Equal([CombatRuleValue.Life(25), CombatRuleValue.Life(50)], knowledge.Values.OrderBy(value => value.LifePercent));
    }

    [Fact]
    public void A_save_from_before_knowledge_gets_the_starting_knowledge_and_drops_rules_the_hero_does_not_know()
    {
        var application = CreateApplication(out var hero);
        TestObjectMother.TeachAllCombatKnowledge(hero);
        var keptRule = new CombatStrategyRule(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.LifeAtLeast, CombatRuleValue.Life(50));
        application.SetCombatStrategy(hero, [HealBelowHalf, keptRule, HealBelowHalf with { Value = CombatRuleValue.Life(30) }]);
        var json = JsonSerializer.SerializeToNode(application.CreateSaveData(DateTimeOffset.UnixEpoch))!;
        json["Parties"]![0]!["Members"]![0]!.AsObject().Remove(nameof(CreatureSaveData.Knowledge));
        var config = application.Config with { StartingKnowledge = StartingKnowledge with { PowerIds = ["GoblinPunch"] } };

        var restored = SaveRestorer.Restore(json.Deserialize<SaveData>()!, application.World, config, TestObjectMother.CreateMonster);
        var restoredHero = restored.Parties.Get("party-1").Members[0];

        Assert.Equal(keptRule, Assert.Single(restoredHero.CombatStrategy));
        Assert.Equal(["GoblinPunch"], restoredHero.Knowledge.PowerIds);
        Assert.Equal([CombatRuleValue.Life(50)], restoredHero.Knowledge.Values);
    }

    [Fact]
    public void Validation_rejects_knowledge_of_a_power_missing_from_the_catalog()
    {
        var save = CreateApplication(out _).CreateSaveData(DateTimeOffset.UnixEpoch);
        var party = Assert.Single(save.Parties);
        var hero = party.Members[0] with { Knowledge = StartingKnowledge with { PowerIds = ["missing"] } };

        Assert.Throws<InvalidOperationException>(() =>
            SaveValidation.Validate(save with { Parties = [party with { Members = [hero] }] }, PowerCatalog.Default));
    }

    [Fact]
    public void Validation_rejects_an_invalid_known_life_value()
    {
        var save = CreateApplication(out _).CreateSaveData(DateTimeOffset.UnixEpoch);
        var party = Assert.Single(save.Parties);
        var hero = party.Members[0] with { Knowledge = StartingKnowledge with { Values = [CombatRuleValue.Life(150)] } };

        Assert.Throws<InvalidOperationException>(() => SaveValidation.Validate(save with { Parties = [party with { Members = [hero] }] }));
    }

    private static GameApplication CreateApplication(out Creature hero)
    {
        var party = new GameParty("party-1", new TilePosition(0, 0));
        hero = TestObjectMother.CreateCreature("Ayla");
        hero.Knowledge.LearnAll(StartingKnowledge);
        party.AddMember(hero);
        return new GameApplication(TestObjectMother.CreateWorld(new SequenceRandomSource()), [party],
            TestObjectMother.CreateGameConfig() with { StartingKnowledge = StartingKnowledge },
            (template, _) => TestObjectMother.CreateMonster(template));
    }

    private static SaveData RoundTrip(SaveData save) => JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(save))!;

    private static GameApplication Restore(GameApplication application, SaveData save) =>
        SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster);

    [Fact]
    public void Typed_values_are_allowed_only_when_learned_with_their_kind()
    {
        var knowledge = new KnowledgeBuilder().Learning(CombatRuleCondition.ArmorIs, CombatRuleCondition.HighestAggro).Build();
        knowledge.LearnValue(CombatRuleValue.Armor(ArmorCategory.Heavy));
        var heavy = new CombatStrategyRule(CombatPower.Heal, CombatRuleTarget.Allies, CombatRuleCondition.ArmorIs, CombatRuleValue.Armor(ArmorCategory.Heavy));

        Assert.True(knowledge.Allows(heavy, PowerCatalog.Default));
        Assert.False(knowledge.Allows(heavy with { Value = CombatRuleValue.Armor(ArmorCategory.Light) }, PowerCatalog.Default));
        Assert.False(knowledge.Allows(heavy with { Value = CombatRuleValue.Life(50) }, PowerCatalog.Default));
        Assert.False(knowledge.Allows(heavy with { Value = null }, PowerCatalog.Default));
        Assert.True(knowledge.Allows(heavy with { Condition = CombatRuleCondition.HighestAggro, Value = null }, PowerCatalog.Default));
        Assert.False(knowledge.Allows(heavy with { Condition = CombatRuleCondition.HighestAggro, Target = CombatRuleTarget.Self, Value = null },
            PowerCatalog.Default));
    }

    [Fact]
    public void A_condition_is_usable_only_when_a_value_of_its_kind_is_known_or_it_needs_none()
    {
        var knowledge = new KnowledgeBuilder()
            .Learning(CombatRuleCondition.ArmorIs, CombatRuleCondition.LifeAtMost, CombatRuleCondition.LowestAggro).Build();
        knowledge.LearnValue(CombatRuleValue.Life(30));

        Assert.False(knowledge.CanUse(CombatRuleCondition.ArmorIs));
        Assert.True(knowledge.CanUse(CombatRuleCondition.LifeAtMost));
        Assert.True(knowledge.CanUse(CombatRuleCondition.LowestAggro));
        Assert.False(knowledge.CanUse(CombatRuleCondition.Always));
    }

    [Fact]
    public void Learning_an_invalid_value_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatKnowledge().LearnValue(new(CombatValueKind.Effect, " ")));
    }

    [Fact]
    public void Knowledge_saved_with_life_percents_loads_them_as_values()
    {
        var json = """{"PowerIds":["Heal"],"Conditions":["LifeAtMost"],"LifePercents":[30,50]}""";

        var knowledge = JsonSerializer.Deserialize<CombatKnowledgeData>(json)!;

        Assert.Equal(["Heal"], knowledge.PowerIds);
        Assert.Equal([CombatRuleValue.Life(30), CombatRuleValue.Life(50)], knowledge.Values);
        Assert.DoesNotContain("LifePercents", JsonSerializer.Serialize(knowledge));
    }

    [Fact]
    public void A_hero_from_an_old_save_keeps_the_life_percents_it_knew()
    {
        var application = CreateApplication(out _);
        var json = JsonSerializer.SerializeToNode(application.CreateSaveData(DateTimeOffset.UnixEpoch))!;
        var knowledge = json["Parties"]![0]!["Members"]![0]![nameof(CreatureSaveData.Knowledge)]!.AsObject();
        knowledge.Remove(nameof(CombatKnowledgeData.Values));
        knowledge["LifePercents"] = new System.Text.Json.Nodes.JsonArray(25, 75);

        var restored = Restore(application, json.Deserialize<SaveData>()!);

        var values = restored.Parties.Get("party-1").Members[0].Knowledge.Values;
        Assert.Equal([CombatRuleValue.Life(25), CombatRuleValue.Life(75)], values.OrderBy(value => value.LifePercent));
    }

    [Fact]
    public void Typed_values_and_strategy_survive_a_json_round_trip()
    {
        var application = CreateApplication(out var hero);
        TestObjectMother.TeachAllCombatKnowledge(hero);
        hero.Knowledge.LearnValue(CombatRuleValue.Archetype("fighter-id"));
        var rule = new CombatStrategyRule(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.ArchetypeIs,
            CombatRuleValue.Archetype("fighter-id"));
        application.SetCombatStrategy(hero, [rule]);

        var restored = Restore(application, RoundTrip(application.CreateSaveData(DateTimeOffset.UnixEpoch)));
        var restoredHero = restored.Parties.Get("party-1").Members[0];

        Assert.Equal(rule, Assert.Single(restoredHero.CombatStrategy));
        Assert.Contains(CombatRuleValue.Archetype("fighter-id"), restoredHero.Knowledge.Values);
    }

    private sealed class KnowledgeBuilder
    {
        private readonly CombatKnowledge _knowledge = new();

        public KnowledgeBuilder()
        {
            _knowledge.LearnPower("Heal");
            _knowledge.LearnPower("GoblinPunch");
        }

        public KnowledgeBuilder Learning(params CombatRuleCondition[] conditions)
        {
            foreach (var condition in conditions)
            {
                _knowledge.LearnCondition(condition);
            }

            return this;
        }

        public CombatKnowledge Build() => _knowledge;
    }
}
