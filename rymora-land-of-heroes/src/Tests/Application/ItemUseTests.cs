using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class ItemUseTests
{
    private const float OneHour = 3600;
    private static readonly PowerDefinition UseItem = new("use-item", "Use Item", CombatPower.UseItem, 0, 0, 0, [], IsDefault: true,
        Target: PowerTarget.Caster) { SpiritPointCost = 0, Repeatable = true };
    private static readonly EffectDefinition Strength = new("strength", "Strength", 10, [new AttributeModifierPart(AttributeType.Strength, 5)]);
    private static readonly ItemTemplate Elixir = new("strength-elixir", "Strength Elixir", 1, 0.5f, ItemUses.Consumable | ItemUses.Sellable,
        effect: new ConsumableEffect(Strength.Id, OneHour));

    [Fact]
    public void Using_an_item_spends_one_unit_and_gives_its_effect_for_its_play_time()
    {
        var (application, hero) = Scenario(quantity: 2);

        Assert.True(application.UseItem(hero, Elixir.Id, 1));

        Assert.Equal(1, hero.Inventory.GetQuantity(Elixir.Id, 1));
        Assert.Equal([new LastingEffect(Strength, OneHour)], hero.LastingEffects.All);
    }

    [Fact]
    public void The_effect_counts_down_with_play_time_and_ends_when_it_runs_out()
    {
        var (application, hero) = Scenario(quantity: 1);
        application.UseItem(hero, Elixir.Id, 1);

        application.Update(OneHour - 1);
        Assert.Equal(1, hero.LastingEffects.All.Single().RemainingSeconds, 3);

        application.Update(1);
        Assert.Empty(hero.LastingEffects.All);
    }

    [Fact]
    public void Using_the_same_effect_again_starts_its_time_over()
    {
        var (application, hero) = Scenario(quantity: 2);
        application.UseItem(hero, Elixir.Id, 1);
        application.Update(600);

        application.UseItem(hero, Elixir.Id, 1);

        Assert.Equal([new LastingEffect(Strength, OneHour)], hero.LastingEffects.All);
    }

    [Fact]
    public void An_item_without_an_effect_cannot_be_used()
    {
        var plain = new ItemTemplate("fang", "Fang", 1, 0.1f, ItemUses.Consumable);
        var (application, hero) = Scenario(quantity: 1, plain);

        Assert.False(application.UseItem(hero, plain.Id, 1));
        Assert.Equal(1, hero.Inventory.GetQuantity(plain.Id, 1));
    }

    [Fact]
    public void An_item_cannot_be_used_in_combat_yet()
    {
        var (application, hero) = Scenario(quantity: 1);
        application.StartCombat("party", new EncounterTemplate("goblin", "Goblin", [new CreatureTemplate("Goblin")]));

        Assert.False(application.UseItem(hero, Elixir.Id, 1));
    }

    [Fact]
    public void A_lasting_effect_acts_in_the_next_combat_for_the_time_it_has_left()
    {
        var (application, hero) = Scenario(quantity: 1);
        application.UseItem(hero, Elixir.Id, 1);
        application.Update(100);

        var combat = application.StartCombat("party", new EncounterTemplate("goblin", "Goblin", [new CreatureTemplate("Goblin")]));

        var fighter = combat.Heroes.Single();
        Assert.Equal(hero.Attributes[AttributeType.Strength].Points + 5, fighter.GetAttributePoints(AttributeType.Strength));
        Assert.Equal(OneHour - 100, fighter.ActiveEffects.Single(effect => effect.Definition.Id == Strength.Id).RemainingSeconds, 3);
    }

    [Fact]
    public void Using_an_item_while_recording_adds_a_use_item_step_that_uses_it_again()
    {
        var (application, hero) = Scenario(quantity: 2);
        application.StartRecordingMacro("party");

        application.UseItem(hero, Elixir.Id, 1);

        var step = application.Parties.Get("party").Automation.Recording!.Actions[^1].Step;
        Assert.Equal((hero.Id, Elixir.Id, 1), (step.HeroId, step.SubjectId, step.ItemLevel));
    }

    [Fact]
    public void Lasting_effects_survive_a_save_and_one_removed_from_the_catalog_is_forgotten()
    {
        var (application, hero) = Scenario(quantity: 1);
        application.UseItem(hero, Elixir.Id, 1);
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);

        var kept = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            effects: new EffectCatalog([Strength]));
        var forgotten = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            effects: EffectCatalog.Empty);

        Assert.Equal([new LastingEffect(Strength, OneHour)], kept.Parties.Get("party").Members[0].LastingEffects.All);
        Assert.Empty(forgotten.Parties.Get("party").Members[0].LastingEffects.All);
    }

    [Fact]
    public void Outside_combat_a_penalty_never_takes_an_attribute_below_one_point()
    {
        var weakness = new EffectDefinition(Strength.Id, "Weakness", OneHour, [new AttributeModifierPart(AttributeType.Strength, -1000)]);
        var hero = TestObjectMother.CreateCreature("Hero");

        hero.LastingEffects.Add(weakness, OneHour);

        Assert.Equal(1, hero.AttributePointsOutOfCombat(AttributeType.Strength));
    }

    [Fact]
    public void Outside_combat_an_attribute_bonus_counts_in_skill_tests_and_carrying()
    {
        var (application, hero) = Scenario(quantity: 1);
        var capacity = application.GetCarryingCapacity(hero);

        application.UseItem(hero, Elixir.Id, 1);

        Assert.Equal(hero.Attributes[AttributeType.Strength].Points + 5, hero.AttributePointsOutOfCombat(AttributeType.Strength));
        Assert.True(application.GetCarryingCapacity(hero) > capacity);
    }

    [Fact]
    public void Outside_combat_a_vitality_bonus_raises_the_maximum_life_until_it_ends()
    {
        var vitality = new EffectDefinition("vitality", "Vitality", 10, [new AttributeModifierPart(AttributeType.Vitality, 10)]);
        var tonic = new ItemTemplate("tonic", "Tonic", 1, 0.5f, ItemUses.Consumable, effect: new ConsumableEffect(vitality.Id, 60));
        var (application, hero) = Scenario(quantity: 1, tonic, vitality);
        var maxLife = hero.MaxLife;

        application.UseItem(hero, tonic.Id, 1);
        Assert.True(hero.MaxLife > maxLife);

        application.Update(60);
        Assert.Equal(maxLife, hero.MaxLife, 3);
    }

    [Fact]
    public void A_creature_carries_one_elixir_at_a_time_and_another_elixir_replaces_it()
    {
        var wisdom = new EffectDefinition("wisdom", "Wisdom", 10, [new AttributeModifierPart(AttributeType.Wisdom, 5)]);
        var creature = TestObjectMother.CreateCreature("Hero");
        creature.LastingEffects.Add(Strength, OneHour, elixir: true);

        creature.LastingEffects.Add(wisdom, OneHour, elixir: true);

        Assert.Equal([new LastingEffect(wisdom, OneHour, Elixir: true)], creature.LastingEffects.All);
    }

    [Fact]
    public void An_elixir_does_not_replace_effects_from_other_sources()
    {
        var wisdom = new EffectDefinition("wisdom", "Wisdom", 10, [new AttributeModifierPart(AttributeType.Wisdom, 5)]);
        var creature = TestObjectMother.CreateCreature("Hero");
        creature.LastingEffects.Add(Strength, OneHour);

        creature.LastingEffects.Add(wisdom, OneHour, elixir: true);

        Assert.Equal(2, creature.LastingEffects.All.Count);
    }

    [Fact]
    public void Using_an_elixir_item_replaces_the_elixir_the_hero_carries_and_a_save_keeps_which_is_an_elixir()
    {
        var wisdom = new EffectDefinition("wisdom", "Wisdom", 10, [new AttributeModifierPart(AttributeType.Wisdom, 5)]);
        var elixir = new ItemTemplate("wisdom-elixir", "Wisdom Elixir", 1, 0.5f, ItemUses.Consumable,
            effect: new ConsumableEffect(wisdom.Id, OneHour, Elixir: true));
        var (application, hero) = Scenario(quantity: 1, elixir, wisdom);
        hero.LastingEffects.Add(Strength, OneHour, elixir: true);

        application.UseItem(hero, elixir.Id, 1);
        var restored = SaveRestorer.Restore(application.CreateSaveData(DateTimeOffset.UnixEpoch), application.World, application.Config,
            TestObjectMother.CreateMonster, effects: new EffectCatalog([Strength, wisdom]));

        Assert.Equal([new LastingEffect(wisdom, OneHour, Elixir: true)], restored.Parties.Get("party").Members[0].LastingEffects.All);
    }

    [Fact]
    public void A_potion_restores_life_at_once_up_to_the_maximum()
    {
        var potion = new ItemTemplate("potion", "Potion", 1, 0.5f, ItemUses.Consumable, restoration: new ItemRestoration(30, 0));
        var (application, hero) = Scenario(quantity: 2, potion);
        hero.TakeDamage(40);
        var life = hero.Life;

        Assert.True(application.UseItem(hero, potion.Id, 1));
        Assert.Equal(life + 30, hero.Life, 3);

        application.UseItem(hero, potion.Id, 1);
        Assert.Equal(hero.MaxLife, hero.Life, 3);
    }

    [Fact]
    public void A_potion_restores_spirit_points_at_once()
    {
        var potion = new ItemTemplate("potion", "Potion", 1, 0.5f, ItemUses.Consumable, restoration: new ItemRestoration(0, 20));
        var tired = TestObjectMother.CreateCreature("Hero");
        var hero = Creature.Restore("Hero", tired.Attributes, tired.Skills, tired.Properties, tired.Equipment, tired.Life,
            new LifeConfig(100, 10), spiritPoints: 5);
        var (application, _) = Scenario(quantity: 1, potion, hero: hero);

        Assert.True(application.UseItem(hero, potion.Id, 1));

        Assert.Equal(25, hero.SpiritPoints);
    }

    [Fact]
    public void Cant_be_directly_healed_stops_the_life_a_potion_restores()
    {
        var unhealable = new EffectDefinition("unhealable", "Unhealable", 10, [new RestrictionPart(CannotBeDirectHealed: true)]);
        var potion = new ItemTemplate("potion", "Potion", 1, 0.5f, ItemUses.Consumable, restoration: new ItemRestoration(30, 0));
        var (application, hero) = Scenario(quantity: 1, potion);
        hero.TakeDamage(40);
        var life = hero.Life;
        hero.LastingEffects.Add(unhealable, 60);

        Assert.True(application.UseItem(hero, potion.Id, 1));

        Assert.Equal(life, hero.Life, 3);
    }

    [Fact]
    public void Life_above_the_normal_maximum_is_kept_when_a_combat_starts()
    {
        var vitality = new EffectDefinition("vitality", "Vitality", 10, [new AttributeModifierPart(AttributeType.Vitality, 10)]);
        var tonic = new ItemTemplate("tonic", "Tonic", 1, 0.5f, ItemUses.Consumable, effect: new ConsumableEffect(vitality.Id, 60));
        var (application, hero) = Scenario(quantity: 1, tonic, vitality);
        application.UseItem(hero, tonic.Id, 1);
        hero.Heal(hero.MaxLife);
        var life = hero.Life;

        application.StartCombat("party", new EncounterTemplate("goblin", "Goblin", [new CreatureTemplate("Goblin")]));

        Assert.Equal(life, hero.Life);
        Assert.True(life > hero.BaseMaxLife);
    }

    [Fact]
    public void An_intuition_bonus_raises_the_maximum_spirit_points_in_and_out_of_combat_until_it_ends()
    {
        var intuition = new EffectDefinition("intuition", "Intuition", 10, [new AttributeModifierPart(AttributeType.Intuition, 5)]);
        var elixir = new ItemTemplate("elixir", "Elixir", 1, 0.5f, ItemUses.Consumable, effect: new ConsumableEffect(intuition.Id, 60));
        var (application, hero) = Scenario(quantity: 1, elixir, intuition);
        var maximum = hero.MaxSpiritPoints;

        application.UseItem(hero, elixir.Id, 1);
        Assert.Equal(maximum + SpiritPointsConfig.Default.PointsPerIntuitionModifier, hero.MaxSpiritPoints);
        Assert.Equal(maximum, hero.SpiritPoints);

        var fighter = new Combatant(hero);
        Assert.Equal(maximum + SpiritPointsConfig.Default.PointsPerIntuitionModifier, fighter.Creature.MaxSpiritPoints);

        application.Update(60);
        Assert.Equal(maximum, hero.MaxSpiritPoints);
    }

    [Fact]
    public void An_effect_over_time_keeps_its_rhythm_when_a_combat_starts()
    {
        var hero = TestObjectMother.CreateCreature("Hero");
        hero.LastingEffects.Add(EffectObjectMother.Regeneration, 10);
        hero.LastingEffects.Advance(1.5f);

        Assert.Equal(1.5f, new Combatant(hero).ActiveEffects.Single().ElapsedSeconds);
    }

    [Fact]
    public void A_use_item_step_of_a_hero_who_left_the_party_is_not_done_by_the_leader()
    {
        var (application, hero) = Scenario(quantity: 1);
        var automation = application.Parties.Get("party").Automation;
        automation.AddMacro(new PartyMacro("macro", "Drink", [new MacroAction("use", new PartyPlanStep(PartyPlanAction.UseItem, SubjectId: Elixir.Id, ItemLevel: 1, HeroId: "gone"))]));
        application.AddMacroToProgram("party", "macro", RepeatPolicy.Once);

        application.PlayProgram("party");
        application.Update(1);

        Assert.Equal(1, hero.Inventory.GetQuantity(Elixir.Id, 1));
    }

    private static (Core.Application.GameApplication Application, Creature Hero) Scenario(int quantity, ItemTemplate? item = null,
        EffectDefinition? effect = null, Creature? hero = null)
    {
        item ??= Elixir;
        hero ??= TestObjectMother.CreateCreature("Hero");
        hero.Knowledge.LearnPower(UseItem.Id);
        hero.Inventory.AddItem(Item.FromTemplate(item, quantity));
        var party = new Core.Party.Party("party", new Core.Common.TilePosition(0, 0));
        party.AddMember(hero);
        var application = new Core.Application.GameApplication(TestObjectMother.CreateWorld(new SequenceRandomSource()), [party],
            TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster, powers: new PowerCatalog([UseItem]), items: new ItemCatalog([item]),
            effects: new EffectCatalog(effect is null ? [Strength] : [Strength, effect]));
        return (application, hero);
    }
}
