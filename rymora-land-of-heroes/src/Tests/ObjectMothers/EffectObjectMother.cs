using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.ObjectMothers;

internal static class EffectObjectMother
{
    public const string SlowId = "slow-id";
    public const string PoisonId = "poison-id";
    public const string BurnId = "burn-id";
    public const string HasteId = "haste-id";
    public const string RegenerationId = "regeneration-id";
    public const string BleedId = "bleed-id";
    public const string MendingId = "mending-id";
    public const string StunId = "stun-id";
    public const string SilenceId = "silence-id";
    public const string ExhaustId = "exhaust-id";

    /// <summary>Slows attacks by half for at least ten seconds.</summary>
    public static EffectDefinition Slow { get; } = new(SlowId, "Slow", 10,
        [new PropertyModifierPart(PropertyType.AttackSpeed, -25f)]);

    public static EffectDefinition Poison { get; } = new(PoisonId, "Poison", 10,
        [new DamageOnAttackPart(3, DamageType.Poison)]);

    /// <summary>Takes a tenth of the bearer's maximum life every two seconds for ten seconds.</summary>
    public static EffectDefinition Burn { get; } = new(BurnId, "Burn", 10,
        [new DamageOverTimePart(OverTimeMode.PercentOfMaxLife, 10, 2, DamageType.Fire)]);

    /// <summary>Takes 30 life every two seconds for ten seconds.</summary>
    public static EffectDefinition Bleed { get; } = new(BleedId, "Bleed", 10,
        [new DamageOverTimePart(OverTimeMode.Fixed, 30, 2, DamageType.Fire)]);

    /// <summary>Recovers a tenth of the bearer's maximum life every two seconds for ten seconds.</summary>
    public static EffectDefinition Regeneration { get; } = new(RegenerationId, "Regeneration", 10,
        [new HealOverTimePart(OverTimeMode.PercentOfMaxLife, 10, 2)]);

    /// <summary>Recovers 30 life every two seconds for ten seconds.</summary>
    public static EffectDefinition Mending { get; } = new(MendingId, "Mending", 10,
        [new HealOverTimePart(OverTimeMode.Fixed, 30, 2)]);

    public static EffectDefinition Haste { get; } = new(HasteId, "Haste", 10,
        [new PropertyModifierPart(PropertyType.AttackSpeed, 50)]);

    public static EffectDefinition Focus { get; } = HitModifier("focus-id", "Focus", 10);
    public static EffectDefinition Blessing { get; } = HitModifier("blessing-id", "Blessing", 4);
    public static EffectDefinition Curse { get; } = HitModifier("curse-id", "Curse", -3);
    public static EffectDefinition Dread { get; } = HitModifier("dread-id", "Dread", -8);

    public static EffectDefinition Stun { get; } = RestrictionEffect(StunId, "Stun",
        new RestrictionPart(CannotAttack: true, CannotCastSpells: true, CannotUseTechniques: true));
    public static EffectDefinition Silence { get; } = RestrictionEffect(SilenceId, "Silence", new RestrictionPart(CannotCastSpells: true));
    public static EffectDefinition Exhaust { get; } = RestrictionEffect(ExhaustId, "Exhaust", new RestrictionPart(CannotUseTechniques: true));
    public static EffectDefinition AggravatedWound { get; } = RestrictionEffect("wound-id", "Aggravated Wound",
        new RestrictionPart(CannotHealOverTime: true));
    public static EffectDefinition Unhealable { get; } = RestrictionEffect("unhealable-id", "Unhealable",
        new RestrictionPart(CannotBeDirectHealed: true));

    public static EffectCatalog Catalog { get; } = new([Slow, Poison, Burn, Bleed, Regeneration, Mending, Haste, Focus, Blessing, Curse, Dread,
        Stun, Silence, Exhaust, AggravatedWound, Unhealable]);

    public static EffectDefinition PropertyEffect(string id, PropertyType property, float value) =>
        new(id, id, 10, [new PropertyModifierPart(property, value)]);

    public static EffectDefinition AttributeEffect(string id, AttributeType attribute, float value) =>
        new(id, id, 10, [new AttributeModifierPart(attribute, value)]);

    /// <summary>A technique that only applies one effect, tested with Wrestling and Strength and resisted with Military.</summary>
    public static PowerDefinition Hex(string id, string effectId) =>
        new PowerDefinition(id, id, CombatPower.ApplyEffects, 2, 0, 0, []) { Effects = [new(effectId)] }.WithTest();

    /// <summary>A power that only applies one effect, tested with Healing and Wisdom against a difficulty because it has no resistance.</summary>
    public static PowerDefinition Boon(string id, string effectId) =>
        Hex(id, effectId) with { TestSkill = SkillType.Healing, TestAttribute = AttributeType.Wisdom, Resistance = null };

    /// <summary>A power that damages for a fixed amount and applies one effect with it.</summary>
    public static PowerDefinition Strike(string id, int damage, string effectId) =>
        new PowerDefinition(id, id, CombatPower.GoblinPunch, 2, damage, damage, []) { Effects = [new(effectId)] }.WithTest();

    public static ActiveEffect Active(EffectDefinition definition, float seconds, Combatant source, float scaling = 1) =>
        new(definition, scaling, seconds, source);

    /// <summary>A fighter with 1000 life whose only weapon needs 100 seconds per attack, so combats stay quiet.</summary>
    public static Combatant QuietFighter(string name, int level = 1)
    {
        var creature = TestObjectMother.CreateCreature(name, new LifeConfig(1000, 0), level).WithoutAgility();
        creature.Equipment.MainHand = TestObjectMother.CreateWeapon("Slow weapon", 100);
        return new Combatant(creature);
    }

    /// <summary>A progression roll that never gains a point: what the hero improves is not what the test is about.</summary>
    public static IRandomSource NoProgress { get; } = new FixedRandomSource(10_000);

    public static CombatInstance CombatBetween(Combatant hero, Combatant monster, IRandomSource? random = null,
        IRandomSource? progression = null, PowerCatalog? powers = null, CombatConfig? combat = null) =>
        CombatInstance.Restore([hero], [monster], combat ?? TestObjectMother.CreateGameConfig().Combat, random, progression ?? NoProgress, powers,
            effects: Catalog);

    /// <summary>A hero that follows one rule, in a quiet combat with a monster, set to cast on the first turn.</summary>
    public static CastingScenario HeroCasting(PowerDefinition power, CombatRuleTarget target, IRandomSource random,
        IRandomSource? progression = null, CombatRuleCondition condition = CombatRuleCondition.Always, CombatRuleValue? value = null,
        CombatConfig? combat = null)
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        hero.Creature.SetCombatStrategy([new(power.Behavior, target, condition, value, power.Id)]);
        return new CastingScenario(hero, monster, CombatBetween(hero, monster, random, progression, new PowerCatalog([power]), combat), power.CastingTime);
    }

    /// <summary>A monster that follows one rule against a hero, in a quiet combat.</summary>
    public static CastingScenario MonsterCasting(PowerDefinition power, IRandomSource random, IRandomSource? progression = null,
        CombatConfig? combat = null)
    {
        var hero = QuietFighter("Hero");
        var monster = QuietFighter("Monster");
        monster.Creature.SetCombatStrategy([new(power.Behavior, CombatRuleTarget.Enemies, CombatRuleCondition.Always, PowerId: power.Id)]);
        return new CastingScenario(hero, monster, CombatBetween(hero, monster, random, progression, new PowerCatalog([power]), combat), power.CastingTime);
    }

    /// <summary>What a master can teach once the effects are in the game: the life percents and one value per effect.</summary>
    public static CombatValueCatalog CombatValues { get; } = new([50], [], Catalog.All);

    /// <summary>An application with a hero in a quiet combat against a goblin, with the effects of the catalog in the game.</summary>
    public static GameApplication ApplicationInCombat()
    {
        var party = new GameParty("party-1", new TilePosition(0, 0));
        var hero = TestObjectMother.CreateCreature("Ayla");
        hero.Equipment.MainHand = hero.Equipment.MainHand!.WithAttackSpeed(30);
        party.AddMember(hero);
        var application = new GameApplication(TestObjectMother.CreateWorld(new SequenceRandomSource()), [party],
            TestObjectMother.CreateGameConfig(), (template, _) =>
            {
                var monster = TestObjectMother.CreateMonster(template);
                monster.Equipment.MainHand = monster.Equipment.MainHand!.WithAttackSpeed(30);
                return monster;
            }, combatValues: CombatValues, effects: Catalog);
        application.StartCombat(party.Id, new EncounterTemplate("goblin", "Goblin",
            [new CreatureTemplate("Goblin", new SpriteReference("goblin"))]));
        return application;
    }

    private static EffectDefinition RestrictionEffect(string id, string name, RestrictionPart restriction) =>
        new(id, name, 10, [restriction]);

    private static EffectDefinition HitModifier(string id, string name, float value) =>
        new(id, name, 10, [new PropertyModifierPart(PropertyType.Hit, value)]);
}

internal sealed record CastingScenario(Combatant InputHero, Combatant InputMonster, CombatInstance InputCombat, float InputCastingTime);
