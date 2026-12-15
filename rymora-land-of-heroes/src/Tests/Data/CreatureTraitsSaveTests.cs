using System.Text.Json;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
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

    private static Creature RoundTrip(GameApplication application)
    {
        var json = JsonSerializer.Serialize(application.CreateSaveData(DateTimeOffset.UnixEpoch));
        var restored = SaveRestorer.Restore(JsonSerializer.Deserialize<SaveData>(json)!, application.World, application.Config,
            TestObjectMother.CreateMonster, new SequenceRandomSource(1));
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

    private sealed class EffectDefinitionComparer : IEqualityComparer<EffectDefinition>
    {
        public bool Equals(EffectDefinition? x, EffectDefinition? y) =>
            x is not null && y is not null && x.Id == y.Id && x.Name == y.Name && x.Parts.SequenceEqual(y.Parts);

        public int GetHashCode(EffectDefinition obj) => obj.Id.GetHashCode();
    }
}
