using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using static RymoraLandOfHeroes.Core.Tests.ObjectMothers.EffectObjectMother;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class SilenceAndExhaustTests
{
    private static PowerDefinition Spell(string id) => Hex(id, PoisonId) with { Category = PowerCategory.Spell };

    private static PowerDefinition Technique(string id) => Hex(id, PoisonId);

    private static IEnumerable<CombatEvent> Of(CombatInstance combat, CombatEventType type) =>
        combat.RecentEvents.Where(entry => entry.Type == type);

    private static EffectDefinition EffectOf(Restriction restriction) => restriction == Restriction.Silence ? Silence : Exhaust;

    private static Combatant Restricted(Restriction restriction)
    {
        var bearer = QuietFighter("Bearer");
        bearer.ApplyEffect(Active(EffectOf(restriction), 10, bearer));
        return bearer;
    }

    [Fact]
    public void Silence_blocks_spells_only()
    {
        var bearer = Restricted(Restriction.Silence);

        Assert.True(bearer.CannotUse(PowerCategory.Spell));
        Assert.False(bearer.CannotUse(PowerCategory.Technique));
        Assert.False(bearer.CannotAttack);
    }

    [Fact]
    public void Exhaust_blocks_techniques_only()
    {
        var bearer = Restricted(Restriction.Exhaust);

        Assert.True(bearer.CannotUse(PowerCategory.Technique));
        Assert.False(bearer.CannotUse(PowerCategory.Spell));
        Assert.False(bearer.CannotAttack);
    }

    [Theory]
    [InlineData(Restriction.Silence, PowerCategory.Spell, false)]
    [InlineData(Restriction.Silence, PowerCategory.Technique, true)]
    [InlineData(Restriction.Exhaust, PowerCategory.Technique, false)]
    [InlineData(Restriction.Exhaust, PowerCategory.Spell, true)]
    public void A_restricted_combatant_only_starts_powers_its_restriction_allows(Restriction restriction, PowerCategory category, bool starts)
    {
        var power = category == PowerCategory.Spell ? Spell("power") : Technique("power");
        var scenario = HeroCasting(power, CombatRuleTarget.Enemies, new FixedRandomSource(100));
        scenario.InputHero.ApplyEffect(Active(EffectOf(restriction), 10, scenario.InputMonster));

        scenario.InputCombat.RunTurn(1);

        Assert.Equal(starts, Of(scenario.InputCombat, CombatEventType.PowerCastStarted).Any());
    }

    [Fact]
    public void A_blocked_power_leaves_the_turn_to_the_next_rule()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        var spell = Spell("spell");
        var technique = Technique("technique");
        hero.Creature.SetCombatStrategy([
            new(spell.Behavior, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: spell.Id),
            new(technique.Behavior, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: technique.Id)]);
        hero.ApplyEffect(Active(Silence, 10, monster));
        var combat = CombatBetween(hero, monster, new FixedRandomSource(100), powers: new PowerCatalog([spell, technique]));

        combat.RunTurn(1);

        Assert.Equal("technique", Of(combat, CombatEventType.PowerCastStarted).Single().PowerId);
    }

    [Fact]
    public void A_weapon_attack_goes_on_under_silence_and_exhaust()
    {
        foreach (var restriction in new[] { Restriction.Silence, Restriction.Exhaust })
        {
            var creature = QuietFighter("Hero").Creature;
            creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Quick weapon", 1);
            var hero = new Combatant(creature);
            hero.ApplyEffect(Active(EffectOf(restriction), 10, hero));
            var monster = QuietFighter("Monster");
            var combat = CombatBetween(hero, monster, new FixedRandomSource(1));

            combat.RunTurn(1);

            Assert.Contains(combat.RecentEvents, entry => entry.Source == hero
                && entry.Type is CombatEventType.Hit or CombatEventType.Miss or CombatEventType.Crit);
        }
    }

    [Theory]
    [InlineData(PowerCategory.Spell, true)]
    [InlineData(PowerCategory.Technique, false)]
    public void A_silence_that_lands_cancels_the_cast_of_a_spell_only(PowerCategory casting, bool cancelled)
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        var power = casting == PowerCategory.Spell ? Spell("slow-cast") with { CastingTime = 10 } : Technique("slow-cast") with { CastingTime = 10 };
        var silencing = Hex("silence-power", SilenceId);
        hero.Creature.SetCombatStrategy([new(power.Behavior, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: power.Id)]);
        monster.Creature.SetCombatStrategy([new(silencing.Behavior, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: silencing.Id)]);
        TestObjectMother.MakePowersUnresistible(monster.Creature);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(50), powers: new PowerCatalog([power, silencing]));

        combat.RunTurn(silencing.CastingTime + 0.1f);

        Assert.Equal(cancelled, Of(combat, CombatEventType.PowerCastCancelled).Any(entry => entry.Source == hero));
        Assert.Equal(!cancelled, hero.ActiveCast is not null);
    }

    [Fact]
    public void An_exhaust_that_lands_cancels_the_cast_of_a_technique()
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        var power = Technique("slow-cast") with { CastingTime = 10 };
        var exhausting = Hex("exhaust-power", ExhaustId);
        hero.Creature.SetCombatStrategy([new(power.Behavior, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: power.Id)]);
        monster.Creature.SetCombatStrategy([new(exhausting.Behavior, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: exhausting.Id)]);
        TestObjectMother.MakePowersUnresistible(monster.Creature);
        var combat = CombatBetween(hero, monster, new FixedRandomSource(50), powers: new PowerCatalog([power, exhausting]));

        combat.RunTurn(exhausting.CastingTime + 0.1f);

        Assert.Single(Of(combat, CombatEventType.PowerCastCancelled), entry => entry.Source == hero);
        Assert.Null(hero.ActiveCast);
    }
}
