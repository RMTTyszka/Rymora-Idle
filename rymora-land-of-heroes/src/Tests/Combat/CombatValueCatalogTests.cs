using System.Text.Json;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.Training;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class CombatValueCatalogTests
{
    private static readonly MonsterArchetype Fighter = new("fighter-id", "Fighter");
    private static readonly MonsterArchetype Caster = new("caster-id", "Caster");
    private static readonly EffectDefinition Slow = new("slow-id", "Slow", 10, []);
    private static readonly EffectDefinition Burn = new("burn-id", "Burn", 10, []);
    private static readonly CombatValueCatalog Catalog = new([10, 20, 30], [Fighter, Caster], [Slow, Burn]);

    [Fact]
    public void The_catalog_lists_configured_life_percents_enums_effects_and_archetypes()
    {
        Assert.Equal([10, 20, 30], Catalog.Of(CombatValueKind.LifePercent).Select(value => value.LifePercent));
        Assert.Equal(["Light", "Medium", "Heavy"], Catalog.Of(CombatValueKind.Armor).Select(value => value.Key));
        Assert.Equal(["Light", "Medium", "Heavy"], Catalog.Of(CombatValueKind.WeaponSize).Select(value => value.Key));
        Assert.Equal(["slow-id", "burn-id"], Catalog.Of(CombatValueKind.Effect).Select(value => value.Key));
        Assert.Equal(["fighter-id", "caster-id"], Catalog.Of(CombatValueKind.Archetype).Select(value => value.Key));
    }

    [Fact]
    public void Weapon_types_are_the_ones_the_weapon_editor_offers()
    {
        Assert.Equal(["Smashing", "Piercing", "Cutting"], Catalog.Of(CombatValueKind.WeaponType).Select(value => value.Key));
        Assert.False(Catalog.Contains(CombatRuleValue.WeaponType(WeaponDamageCategory.None)));
    }

    [Fact]
    public void New_archetypes_appear_without_code_changes()
    {
        var catalog = new CombatValueCatalog([50], [Fighter, new MonsterArchetype("agile-id", "Agile")]);

        Assert.True(catalog.Contains(CombatRuleValue.Archetype("agile-id")));
        Assert.Equal("Agile", catalog.ArchetypeName("agile-id"));
        Assert.False(Catalog.Contains(CombatRuleValue.Archetype("agile-id")));
    }

    [Fact]
    public void New_effects_appear_without_code_changes()
    {
        var catalog = new CombatValueCatalog([50], [], [Slow]);

        Assert.True(catalog.Contains(CombatRuleValue.Effect("slow-id")));
        Assert.Equal("Slow", catalog.EffectName("slow-id"));
        Assert.False(Catalog.Contains(CombatRuleValue.Effect("poison-id")));
    }

    [Fact]
    public void Any_power_and_catalog_power_names_are_teachable_strategy_values()
    {
        var catalog = new CombatValueCatalog([50], [], powers: PowerCatalog.Default.All);

        Assert.True(catalog.Contains(CombatRuleValue.AnyPower));
        Assert.Equal("Any Power", catalog.PowerName(CombatRuleValue.AnyPower.Key));
        Assert.True(catalog.Contains(CombatRuleValue.Power("Meditate")));
        Assert.Equal("Meditate", catalog.PowerName("Meditate"));
        Assert.False(catalog.Contains(CombatRuleValue.Power("missing")));
    }

    [Fact]
    public void Only_configured_life_percents_are_teachable()
    {
        Assert.True(Catalog.Contains(CombatRuleValue.Life(20)));
        Assert.False(Catalog.Contains(CombatRuleValue.Life(25)));
    }

    [Fact]
    public void The_default_configuration_offers_every_ten_percent()
    {
        Assert.Equal([10, 20, 30, 40, 50, 60, 70, 80, 90, 100], CombatStrategyConfig.Default.LifePercents);
    }

    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 50, 50 })]
    [InlineData(new[] { 101 })]
    public void Invalid_life_percent_lists_are_rejected_by_the_configuration(int[] percents)
    {
        var config = TestObjectMother.CreateGameConfig() with { CombatStrategy = new CombatStrategyConfig(percents) };

        Assert.Throws<ArgumentException>(config.Validate);
    }

    [Fact]
    public void A_master_may_only_teach_values_of_the_catalog()
    {
        var known = new TechniqueDefinition("armor", TechniqueKind.Value, 10, 5, Value: CombatRuleValue.Armor(ArmorCategory.Heavy));
        var unknown = known with { Id = "archetype", Value = CombatRuleValue.Archetype("missing-id") };

        new MasterDefinition("m", "Master", [known]).Validate(PowerCatalog.Default, Catalog);
        Assert.Throws<InvalidOperationException>(() => new MasterDefinition("m", "Master", [unknown]).Validate(PowerCatalog.Default, Catalog));
    }

    [Fact]
    public void Teaching_a_value_technique_adds_the_value_to_the_knowledge()
    {
        var knowledge = new CombatKnowledge();
        foreach (var value in new[]
                 {
                     CombatRuleValue.Life(30), CombatRuleValue.Armor(ArmorCategory.Medium), CombatRuleValue.WeaponSize(WeaponSize.Heavy),
                     CombatRuleValue.WeaponType(WeaponDamageCategory.Piercing), CombatRuleValue.Effect("frozen-id"),
                     CombatRuleValue.Archetype("caster-id")
                 })
        {
            var technique = new TechniqueDefinition("t", TechniqueKind.Value, 10, 5, Value: value);

            Assert.True(technique.IsValid());
            Assert.False(technique.IsKnownBy(knowledge));
            technique.TeachTo(knowledge, PowerCatalog.Default);
            Assert.True(technique.IsKnownBy(knowledge));
        }

        Assert.Equal(6, knowledge.Values.Count);
    }

    [Fact]
    public void A_value_technique_needs_a_value_and_nothing_else()
    {
        var technique = new TechniqueDefinition("t", TechniqueKind.Value, 10, 5, Value: CombatRuleValue.Life(30));

        Assert.False((technique with { Value = null }).IsValid());
        Assert.False((technique with { PowerId = "Heal" }).IsValid());
        Assert.False((technique with { Kind = TechniqueKind.Condition, Condition = CombatRuleCondition.Always }).IsValid());
    }

    [Fact]
    public void The_shipped_game_config_teaches_every_ten_percent_and_starts_heroes_with_fifty()
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        using var document = JsonDocument.Parse(File.ReadAllText(RymoraLandOfHeroes.Core.Tests.Balance.RepositoryPaths.GameConfig));

        var strategy = document.RootElement.GetProperty("combatStrategy").Deserialize<CombatStrategyConfig>(options)!;
        var starting = document.RootElement.GetProperty("startingKnowledge").Deserialize<CombatKnowledgeData>(options)!;

        Assert.Equal(CombatStrategyConfig.Default.LifePercents, strategy.LifePercents);
        Assert.Equal([CombatRuleValue.Life(50)], starting.Values);
        Assert.Equal([CombatRuleCondition.LifeAtMost, CombatRuleCondition.LifeAtLeast], starting.Conditions);
    }
}
