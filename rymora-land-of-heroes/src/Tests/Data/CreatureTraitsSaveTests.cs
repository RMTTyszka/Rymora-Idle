using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Data;

public sealed class CreatureTraitsSaveTests
{
    private static readonly EffectDefinition Regeneration = new("inline:troll:innate:0", "Troll Regeneration", EffectDefinition.UnusedMinimumDuration,
        [new HealOverTimePart(OverTimeMode.Fixed, 20, 2)]);

    private static GameApplication ApplicationWith(Creature hero)
    {
        var party = new GameParty("party-1", new TilePosition(0, 0));
        party.AddMember(hero);
        return new GameApplication(TestObjectMother.CreateWorld(random: new SequenceRandomSource(1)), new[] { party },
            TestObjectMother.CreateGameConfig(), TestObjectMother.CreateMonster, new SequenceRandomSource(1));
    }

    private static Creature RoundTrip(GameApplication application, params Race[] races)
    {
        var json = JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch));
        var restored = SaveRestorer.Restore(JsonSerializer.Deserialize<SaveData>(json)!, application.World, application.Config,
            TestObjectMother.CreateMonster, new SequenceRandomSource(1), races: races);
        return restored.Parties.Get("party-1").Members[0];
    }

    [Fact]
    public void The_innate_effects_and_damage_reactions_of_a_hero_survive_a_save()
    {
        var traits = new CreatureTraits
        {
            InnateEffects = [Regeneration],
            DamageReactions =
            [
                new DamageTakenReaction(DamageType.Fire, 50),
                new ApplyEffectReaction(DamageType.Cold, EffectObjectMother.Slow)
            ]
        };

        var restored = RoundTrip(ApplicationWith(TestObjectMother.CreateCreature("Ayla", traits: traits))).Traits;

        Assert.Equal(Regeneration, Assert.Single(restored.InnateEffects), new EffectDefinitionComparer());
        Assert.Equal([new DamageTakenReaction(DamageType.Fire, 50)], restored.DamageReactions.OfType<DamageTakenReaction>());
        Assert.Equal(EffectObjectMother.Slow.Id, restored.DamageReactions.OfType<ApplyEffectReaction>().Single().Effect.Id);
    }

    [Fact]
    public void A_hero_without_traits_writes_none_and_an_older_save_loads_with_none()
    {
        var application = ApplicationWith(TestObjectMother.CreateCreature("Ayla"));

        var saved = application.CreateSaveData(DateTimeOffset.UnixEpoch).Parties.Single().Members.Single();

        Assert.Null(saved.Traits);
        Assert.True(RoundTrip(application).Traits.IsEmpty);
    }

    [Fact]
    public void A_hero_saves_only_the_id_of_its_race_and_reads_the_race_from_the_content_when_loaded()
    {
        var oldTroll = new Race("troll-id", "Troll", propertyBonuses: new Dictionary<PropertyType, float> { [PropertyType.Protection] = 2 },
            traits: new CreatureTraits { DamageReactions = [new DamageTakenReaction(DamageType.Fire, 50)] });
        var hero = TestObjectMother.CreateCreature("Ayla", race: oldTroll);
        var application = ApplicationWith(hero);

        var saved = application.CreateSaveData(DateTimeOffset.UnixEpoch).Parties.Single().Members.Single();
        var newTroll = new Race("troll-id", "Troll", propertyBonuses: new Dictionary<PropertyType, float> { [PropertyType.Protection] = 5 });
        var restored = RoundTrip(application, newTroll);

        Assert.Equal("troll-id", saved.RaceId);
        Assert.Null(saved.InnateBonuses);
        Assert.Null(saved.Traits);
        Assert.Same(newTroll, restored.Race);
        Assert.Equal(5, restored.InnateBonus(PropertyType.Protection));
        Assert.True(restored.Traits.IsEmpty);
    }

    [Fact]
    public void A_race_that_left_the_content_leaves_the_hero_without_race()
    {
        var hero = TestObjectMother.CreateCreature("Ayla", race: new Race("gone-id", "Gone"));

        Assert.Null(RoundTrip(ApplicationWith(hero)).Race);
    }

    [Fact]
    public void A_creature_adds_its_own_traits_to_those_of_its_race_and_saves_only_its_own()
    {
        var race = new Race("troll-id", "Troll", traits: new CreatureTraits { DamageReactions = [new DamageTakenReaction(DamageType.Fire, 50)] });
        var own = new CreatureTraits { DamageReactions = [new DamageTakenReaction(DamageType.Cold, 20)] };
        var application = ApplicationWith(TestObjectMother.CreateCreature("Ayla", traits: own, race: race));

        var saved = application.CreateSaveData(DateTimeOffset.UnixEpoch).Parties.Single().Members.Single();
        var restored = RoundTrip(application, race);

        Assert.Equal(own, saved.Traits);
        Assert.Equal(2, restored.Traits.DamageReactions.Count);
    }

    private sealed class EffectDefinitionComparer : IEqualityComparer<EffectDefinition>
    {
        public bool Equals(EffectDefinition? x, EffectDefinition? y) =>
            x is not null && y is not null && x.Id == y.Id && x.Name == y.Name && x.Parts.SequenceEqual(y.Parts);

        public int GetHashCode(EffectDefinition obj) => obj.Id.GetHashCode();
    }
}
