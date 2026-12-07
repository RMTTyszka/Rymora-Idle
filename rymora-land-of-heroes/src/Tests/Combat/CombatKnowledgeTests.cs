using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class CombatKnowledgeTests
{
    private static readonly CombatKnowledgeData StartingKnowledge =
        new([], [CombatRuleCondition.LifeAtMost, CombatRuleCondition.LifeAtLeast], [50]);

    private static readonly CombatStrategyRule HealBelowHalf =
        new(CombatPower.Heal, CombatRuleTarget.Self, CombatRuleCondition.LifeAtMost, 50);

    [Fact]
    public void A_rule_is_allowed_only_when_its_power_condition_and_value_are_known()
    {
        var knowledge = new CombatKnowledge();
        knowledge.LearnAll(StartingKnowledge);
        Assert.False(knowledge.Allows(HealBelowHalf, PowerCatalog.Default));

        knowledge.LearnPower("Heal");

        Assert.True(knowledge.Allows(HealBelowHalf, PowerCatalog.Default));
        Assert.False(knowledge.Allows(HealBelowHalf with { LifePercent = 40 }, PowerCatalog.Default));
        Assert.False(knowledge.Allows(HealBelowHalf with { Condition = CombatRuleCondition.Always }, PowerCatalog.Default));
    }

    [Fact]
    public void Always_does_not_need_a_known_value()
    {
        var knowledge = new CombatKnowledge();
        knowledge.LearnPower("Heal");
        knowledge.LearnCondition(CombatRuleCondition.Always);

        Assert.True(knowledge.Allows(HealBelowHalf with { Condition = CombatRuleCondition.Always, LifePercent = 0 }, PowerCatalog.Default));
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
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatKnowledge().LearnLifePercent(lifePercent));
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
        hero.Knowledge.LearnLifePercent(25);

        var restored = Restore(application, RoundTrip(application.CreateSaveData(DateTimeOffset.UnixEpoch)));
        var knowledge = restored.Parties.Get("party-1").Members[0].Knowledge;

        Assert.Equal(["GoblinPunch"], knowledge.PowerIds);
        Assert.Equal([CombatRuleCondition.LifeAtMost, CombatRuleCondition.LifeAtLeast], knowledge.Conditions.Order());
        Assert.Equal([25, 50], knowledge.LifePercents.Order());
    }

    [Fact]
    public void A_save_from_before_knowledge_gets_the_starting_knowledge_and_drops_rules_the_hero_does_not_know()
    {
        var application = CreateApplication(out var hero);
        TestObjectMother.TeachAllCombatKnowledge(hero);
        var keptRule = new CombatStrategyRule(CombatPower.GoblinPunch, CombatRuleTarget.Enemies, CombatRuleCondition.LifeAtLeast, 50);
        application.SetCombatStrategy(hero, [HealBelowHalf, keptRule, HealBelowHalf with { LifePercent = 30 }]);
        var json = JsonSerializer.SerializeToNode(application.CreateSaveData(DateTimeOffset.UnixEpoch))!;
        json["Parties"]![0]!["Members"]![0]!.AsObject().Remove(nameof(CreatureSaveData.Knowledge));
        var config = application.Config with { StartingKnowledge = StartingKnowledge with { PowerIds = ["GoblinPunch"] } };

        var restored = SaveRestorer.Restore(json.Deserialize<SaveData>()!, application.World, config, TestObjectMother.CreateMonster);
        var restoredHero = restored.Parties.Get("party-1").Members[0];

        Assert.Equal(keptRule, Assert.Single(restoredHero.CombatStrategy));
        Assert.Equal(["GoblinPunch"], restoredHero.Knowledge.PowerIds);
        Assert.Equal([50], restoredHero.Knowledge.LifePercents);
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
        var hero = party.Members[0] with { Knowledge = StartingKnowledge with { LifePercents = [150] } };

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
}
