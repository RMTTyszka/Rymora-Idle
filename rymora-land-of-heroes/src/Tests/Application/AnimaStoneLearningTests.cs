using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class AnimaStoneLearningTests
{
    [Fact]
    public void A_monsters_exclusive_power_can_be_learned_from_its_stone()
    {
        var scenario = ApplicationObjectMother.WithAnimaStones(quantity: 3, exclusive: true);

        var learned = scenario.Application.TryLearnFromAnimaStone(scenario.Hero, scenario.Stone.Id);

        Assert.True(learned);
    }

    [Fact]
    public void An_item_without_an_id_has_no_anima_stone_learning()
    {
        var scenario = ApplicationObjectMother.WithAnimaStones(quantity: 3);

        var learning = scenario.Application.GetAnimaStoneLearning(null);

        Assert.Null(learning);
    }

    [Fact]
    public void Using_enough_stones_teaches_the_linked_power_after_loading_a_save()
    {
        var scenario = ApplicationObjectMother.WithAnimaStones(quantity: 3);
        var save = scenario.Application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, scenario.Application.World, scenario.Application.Config,
            TestObjectMother.CreateMonster, currentItems: scenario.Items);
        var hero = restored.Parties.All.Single().Members[0];

        restored.TryLearnFromAnimaStone(hero, scenario.Stone.Id);

        Assert.True(hero.Knowledge.KnowsPower(scenario.Stone.AnimaStone!.PowerId));
    }

    [Fact]
    public void Learning_spends_exactly_the_required_number_of_stones()
    {
        var scenario = ApplicationObjectMother.WithAnimaStones(quantity: 5);

        scenario.Application.TryLearnFromAnimaStone(scenario.Hero, scenario.Stone.Id);

        Assert.Equal(2, scenario.Hero.Inventory.GetQuantity(scenario.Stone.Id, scenario.Stone.Level));
    }

    [Fact]
    public void A_hero_with_too_few_stones_keeps_them()
    {
        var scenario = ApplicationObjectMother.WithAnimaStones(quantity: 2);

        scenario.Application.TryLearnFromAnimaStone(scenario.Hero, scenario.Stone.Id);

        Assert.Equal(2, scenario.Hero.Inventory.GetQuantity(scenario.Stone.Id, scenario.Stone.Level));
    }

    [Fact]
    public void A_power_already_known_by_another_hero_cannot_be_learned_with_stones()
    {
        var scenario = ApplicationObjectMother.WithAnimaStones(quantity: 3, powerAlreadyKnown: true);

        var learned = scenario.Application.TryLearnFromAnimaStone(scenario.Hero, scenario.Stone.Id);

        Assert.False(learned);
    }
}
