using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Application;

/// <summary>Using an item is the Use item power: instant, with a cooldown, the same in and out of combat (Ramiro, 2026-12-25).</summary>
public sealed class UseItemPowerTests
{
    private const float Cooldown = 30;
    private static readonly PowerDefinition UseItem = new("use-item", "Use Item", CombatPower.UseItem, 0, 0, 0, [], IsDefault: true,
        Target: PowerTarget.Caster)
    {
        SpiritPointCost = 0,
        Cooldown = Cooldown,
        Repeatable = true
    };

    private static readonly EffectDefinition Guard = new("guard", "Guard", 60, [new PropertyModifierPart(PropertyType.Protection, 4)]);
    private static readonly EffectDefinition Might = new("might", "Might", 3600, [new AttributeModifierPart(AttributeType.Strength, 5)]);
    private static readonly EffectDefinition Grace = new("grace", "Grace", 3600, [new AttributeModifierPart(AttributeType.Agility, 5)]);

    private static readonly ItemTemplate Potion = Consumable("potion", restoration: new ItemRestoration(30, 0));
    private static readonly ItemTemplate GuardPotion = Consumable("guard-potion", new ConsumableEffect(Guard.Id, 60));
    private static readonly ItemTemplate MightElixir = Consumable("might-elixir", new ConsumableEffect(Might.Id, 3600, Elixir: true));
    private static readonly ItemTemplate GraceElixir = Consumable("grace-elixir", new ConsumableEffect(Grace.Id, 3600, Elixir: true));

    private static readonly EffectCatalog Effects = new([Guard, Might, Grace]);
    private static readonly ItemCatalog Items = new([Potion, GuardPotion, MightElixir, GraceElixir]);

    private static ItemTemplate Consumable(string id, ConsumableEffect? effect = null, ItemRestoration? restoration = null) =>
        new(id, id, 1, 1, ItemUses.Consumable, effect: effect, restoration: restoration);

    private static CombatStrategyRule UseRule(ItemTemplate item, CombatRuleCondition condition = CombatRuleCondition.Always) =>
        new(CombatPower.UseItem, CombatRuleTarget.Self, condition, PowerId: UseItem.Id, ItemId: item.Id);

    private static (Combatant Hero, CombatInstance Combat) Fight(params CombatStrategyRule[] rules)
    {
        var hero = QuietFighter("Hero");
        hero.Creature.SetCombatStrategy(rules);
        var combat = CombatInstance.Restore([hero], [QuietFighter("Monster")], TestObjectMother.CreateGameConfig().Combat,
            new FixedRandomSource(50), NoProgress, new PowerCatalog([UseItem, Hex("hex", Guard.Id)]), effects: Effects, items: Items);
        return (hero, combat);
    }

    private static void Carry(Creature creature, ItemTemplate item, int quantity = 1, int level = 1) =>
        creature.Inventory.AddItem(Item.FromTemplate(item, quantity) with { Level = level });

    [Fact]
    public void In_combat_a_rule_uses_one_unit_of_the_item_at_once_and_restores_what_it_restores()
    {
        var (hero, combat) = Fight(UseRule(Potion));
        Carry(hero.Creature, Potion, quantity: 2);
        hero.Creature.TakeDamage(100);
        var life = hero.Creature.Life;

        combat.RunTurn(0.1f);

        Assert.Equal(1, hero.Creature.Inventory.GetQuantity(Potion.Id, 1));
        Assert.Equal(life + 30, hero.Creature.Life, precision: 3);
        Assert.Null(hero.ActiveCast);
        var used = Assert.Single(combat.RecentEvents, entry => entry.Type == CombatEventType.ItemUsed);
        Assert.Equal((Potion.Name, 30f), (used.ItemName, used.HealedAmount));
    }

    [Fact]
    public void The_item_is_used_again_only_after_the_cooldown()
    {
        var (hero, combat) = Fight(UseRule(Potion));
        Carry(hero.Creature, Potion, quantity: 3);

        combat.RunTurn(0.1f);
        combat.RunTurn(Cooldown - 1);
        Assert.Equal(2, hero.Creature.Inventory.GetQuantity(Potion.Id, 1));

        combat.RunTurn(1.5f);
        Assert.Equal(1, hero.Creature.Inventory.GetQuantity(Potion.Id, 1));
    }

    [Fact]
    public void A_rule_whose_item_the_creature_does_not_carry_gives_way_to_the_next_rule()
    {
        var hex = new CombatStrategyRule(CombatPower.ApplyEffects, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: "hex");
        var (hero, combat) = Fight(UseRule(Potion), hex);

        combat.RunTurn(0.1f);

        Assert.Equal("hex", hero.ActiveCast?.PowerId);
        Assert.True(hero.Creature.PowerCooldowns.IsReady(UseItem.Id));
    }

    [Fact]
    public void A_rule_uses_the_lowest_level_the_creature_carries()
    {
        var (hero, combat) = Fight(UseRule(Potion));
        Carry(hero.Creature, Potion, level: 3);
        Carry(hero.Creature, Potion, level: 2);

        combat.RunTurn(0.1f);

        Assert.Equal((1, 0), (hero.Creature.Inventory.GetQuantity(Potion.Id, 3), hero.Creature.Inventory.GetQuantity(Potion.Id, 2)));
    }

    [Fact]
    public void An_effect_used_in_combat_acts_in_the_combat_and_stays_beyond_it()
    {
        var (hero, combat) = Fight(UseRule(GuardPotion));
        Carry(hero.Creature, GuardPotion);
        var protection = hero.GetProperty(PropertyType.Protection);

        combat.RunTurn(0.1f);

        Assert.Equal(protection + 4, hero.GetProperty(PropertyType.Protection), precision: 3);
        Assert.Equal(Guard.Id, Assert.Single(hero.Creature.LastingEffects.All).EffectId);
    }

    [Fact]
    public void An_elixir_used_in_combat_takes_the_former_elixir_out_of_the_combat_too()
    {
        var (hero, combat) = Fight(UseRule(GraceElixir));
        hero.Creature.CarryItemEffect(Might, MightElixir.Effect!);
        hero.ApplyEffect(new ActiveEffect(Might, 1, 3600, hero));
        Carry(hero.Creature, GraceElixir);

        combat.RunTurn(0.1f);

        Assert.False(hero.HasEffect(Might.Id));
        Assert.True(hero.HasEffect(Grace.Id));
        Assert.Equal(Grace.Id, Assert.Single(hero.Creature.LastingEffects.All).EffectId);
    }

    [Fact]
    public void A_rule_must_name_an_item_only_when_it_uses_one()
    {
        Assert.False((UseRule(Potion) with { ItemId = null }).IsValid());
        Assert.False(new CombatStrategyRule(CombatPower.Meditate, CombatRuleTarget.Self, CombatRuleCondition.Always, ItemId: "potion").IsValid());
        Assert.False((UseRule(Potion) with { Target = CombatRuleTarget.Allies }).IsValid());
        Assert.True(UseRule(Potion).IsValid());
    }

    [Fact]
    public void Outside_combat_the_backpack_waits_for_the_same_cooldown_which_runs_in_play_time()
    {
        var (application, hero) = Scenario();

        Assert.True(application.UseItem(hero, Potion.Id, 1));
        Assert.False(application.CanUseItem(hero, Potion.Id, 1));
        Assert.Equal(Cooldown, application.GetItemUseCooldown(hero), precision: 3);

        application.Update(Cooldown);

        Assert.True(application.UseItem(hero, Potion.Id, 1));
    }

    [Fact]
    public void A_hero_who_has_not_learned_use_item_cannot_use_items()
    {
        var (application, hero) = Scenario();
        hero.Knowledge.UnlearnPower(UseItem.Id);

        Assert.False(application.CanUseItem(hero, Potion.Id, 1));
        Assert.False(application.UseItem(hero, Potion.Id, 1));
        Assert.Null(application.GetItemUsePower(hero));
        Assert.Equal(3, hero.Inventory.GetQuantity(Potion.Id, 1));
    }

    [Fact]
    public void A_use_item_step_during_the_cooldown_uses_nothing_and_one_after_it_uses_the_item()
    {
        var (application, hero) = Scenario();
        application.StartRecordingMacro("party");
        application.UseItem(hero, Potion.Id, 1);
        var macro = application.SaveRecordingMacro("party", "Drink");
        application.AddMacroToProgram("party", macro.Id, RepeatPolicy.Once);

        application.PlayProgram("party");
        application.Update(1);
        Assert.Equal(2, hero.Inventory.GetQuantity(Potion.Id, 1));

        application.Update(Cooldown);
        application.PlayProgram("party");
        application.Update(1);
        Assert.Equal(1, hero.Inventory.GetQuantity(Potion.Id, 1));
    }

    [Fact]
    public void The_cooldown_survives_a_save()
    {
        var (application, hero) = Scenario();
        application.UseItem(hero, Potion.Id, 1);
        application.Update(10);

        var restored = SaveRestorer.Restore(application.CreateSaveData(DateTimeOffset.UnixEpoch), application.World, application.Config,
            TestObjectMother.CreateMonster, powers: application.Powers, effects: Effects, currentItems: Items);

        Assert.Equal(Cooldown - 10, restored.GetItemUseCooldown(restored.Parties.Get("party").Members.Single()), precision: 3);
    }

    [Fact]
    public void Several_heroes_keep_a_repeatable_power_through_a_save()
    {
        var (application, hero) = Scenario();
        var friend = TestObjectMother.CreateCreature("Friend");
        application.Parties.Get("party").AddMember(friend);
        friend.Knowledge.LearnPower(UseItem.Id);

        var restored = SaveRestorer.Restore(application.CreateSaveData(DateTimeOffset.UnixEpoch), application.World, application.Config,
            TestObjectMother.CreateMonster, powers: application.Powers, effects: Effects, currentItems: Items);

        Assert.Null(restored.FindPowerHolder(UseItem.Id));
        Assert.All(restored.Parties.Get("party").Members, member => Assert.True(member.Knowledge.KnowsPower(UseItem.Id)));
    }

    private static (Core.Application.GameApplication Application, Creature Hero) Scenario()
    {
        var hero = TestObjectMother.CreateCreature("Hero");
        hero.Knowledge.LearnPower(UseItem.Id);
        Carry(hero, Potion, quantity: 3);
        var party = new Core.Party.Party("party", new Core.Common.TilePosition(0, 0));
        party.AddMember(hero);
        var application = new Core.Application.GameApplication(TestObjectMother.CreateWorld(new SequenceRandomSource()), [party],
            TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster, powers: new PowerCatalog([UseItem]), items: Items,
            effects: Effects);
        return (application, hero);
    }
}
