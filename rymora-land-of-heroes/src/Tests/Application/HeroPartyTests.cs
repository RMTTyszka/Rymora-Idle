using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Data;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Application;

public sealed class HeroPartyTests
{
    private static readonly TilePosition Mine = new(0, 0);
    private static readonly TilePosition Town = new(3, 0);
    private static readonly MaterialItem Iron = new("Iron", 1, 3);
    private static readonly EncounterTemplate Goblin = new("plain-encounter", "Goblin",
        [new CreatureTemplate("Goblin")]);

    [Fact]
    public void A_hero_moves_at_the_same_location_with_equipment_and_items_but_party_resources_and_macros_stay()
    {
        var (application, ayla, bram, nara) = CreateApplication();
        var follower = bram.Leader!;
        var weapon = follower.Equipment.MainHand;
        follower.Inventory.AddItem(new Item("Iron", 1, 3, 2));
        application.StartRecordingMacro(bram.Id);
        application.RecordMoveAction(bram.Id, Town, useTerrainTiming: true);
        var macro = application.SaveRecordingMacro(bram.Id, "Return");
        Assert.True(application.StartGatheringActivity(bram.Id, PartyActionType.Mine, Iron));
        application.SelectParty(bram.Id);
        application.Update(0.5f);

        Assert.False(application.MoveHero(bram.Id, follower, nara.Id));
        Assert.True(application.MoveHero(bram.Id, follower, ayla.Id));

        Assert.Equal("Bram", bram.Name);
        Assert.Empty(bram.Members);
        Assert.Same(ayla, application.Parties.Selected);
        Assert.Equal(2, follower.Inventory.GetQuantity("Iron", 1));
        Assert.Equal(7, bram.Coins);
        Assert.True(bram.Automation.TryGetMacro(macro.Id) is not null);
        Assert.True(bram.ActionQueue.IsIdle);
        Assert.Same(follower, ayla.Members[1]);
        Assert.Same(weapon, follower.Equipment.MainHand);
        Assert.Equal("Ayla", ayla.Leader!.Name);
        Assert.True(application.StartGatheringActivity(ayla.Id, PartyActionType.Mine, Iron));
        application.Update(1);
        Assert.Equal(1, ayla.Leader!.Inventory.GetQuantity("Iron", 1));
        Assert.Equal(2, follower.Inventory.GetQuantity("Iron", 1));
        Assert.Equal(6, ayla.Leader.Skills[SkillType.Mining].Points);
        Assert.Equal(5, follower.Skills[SkillType.Mining].Points);

        var chosen = ayla.Leader!;
        Assert.True(application.SetPartyLeader(ayla.Id, follower));
        Assert.Equal(chosen.Id, ayla.ActionQueue.Current!.Request.HeroId);

        Assert.True(application.StartGatheringActivity(ayla.Id, follower.Id, PartyActionType.Mine, Iron));
        application.Update(1);
        Assert.Equal(6, follower.Skills[SkillType.Mining].Points);
        Assert.Equal(3, follower.Inventory.GetQuantity("Iron", 1));
        Assert.True(application.MoveHero(ayla.Id, follower, bram.Id));
        Assert.Same(follower, bram.Leader);
        Assert.Equal(3, bram.Leader!.Inventory.GetQuantity("Iron", 1));
        Assert.Equal(1, chosen.Inventory.GetQuantity("Iron", 1));
    }

    [Fact]
    public void Group_travel_and_combat_use_one_party_and_round_trip_the_members_through_save()
    {
        var (application, ayla, bram, _) = CreateApplication();
        var follower = bram.Leader!;
        Assert.True(application.MoveHero(bram.Id, follower, ayla.Id));
        Assert.True(application.StartTravelActivity(ayla.Id, Town));
        Assert.False(application.MoveHero(ayla.Id, follower, bram.Id));
        Assert.False(application.SetPartyLeader(ayla.Id, follower));
        application.Update(3);
        Assert.Equal(Town, ayla.Position);
        Assert.Equal(Mine, bram.Position);
        Assert.True(application.StartTravelActivity(ayla.Id, Mine));
        application.Update(3);

        application.SetAdvancedHistoryEnabled(true);
        Assert.True(application.StartCombatActivity(ayla.Id, Goblin));
        Assert.False(application.MoveHero(ayla.Id, follower, bram.Id));
        Assert.False(application.SetPartyLeader(ayla.Id, follower));
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster,
            new SequenceRandomSource(Enumerable.Repeat(1, 16).ToArray()),
            progressionRandomSource: new SequenceRandomSource(Enumerable.Repeat(10000, 30).ToArray()));
        var restoredParty = restored.Parties.Get(ayla.Id);
        var combat = Assert.Single(restored.ActiveCombats).Value;
        Assert.Equal(restoredParty.Members, combat.Heroes.Select(hero => hero.Creature));
        Assert.Equal(follower.Id, restoredParty.Members[1].Id);
        Assert.Equal(follower.Id, restored.Parties.Get(bram.Id).OriginalHeroId);
        Assert.Empty(restored.Parties.Get(bram.Id).Members);

        restored.Update(1);

        var hits = restored.ActivityHistory.EntriesWithRolls.Where(entry => entry.Roll is { Kind: RollKind.Hit }).ToArray();
        Assert.Contains(hits, entry => entry.Roll?.Actor == "Ayla");
        Assert.Contains(hits, entry => entry.Roll?.Actor == "Bram");
        Assert.All(hits, entry => Assert.Contains(follower.Id, entry.HeroIds!));
    }

    [Fact]
    public void A_survivor_leads_the_party_to_the_church_and_revives_the_fallen_hero()
    {
        var (application, ayla, bram, _) = CreateApplication();
        var fallen = ayla.Leader!;
        var survivor = bram.Leader!;
        Assert.True(application.MoveHero(bram.Id, survivor, ayla.Id));
        Assert.True(application.StartCombatActivity(ayla.Id, Goblin));
        fallen.TakeDamage(fallen.MaxLife);
        var enemy = application.ActiveCombats[ayla.Id].Monsters[0].Creature;
        enemy.TakeDamage(enemy.MaxLife);
        application.Update(0);

        Assert.Same(survivor, ayla.Leader);
        Assert.False(application.ReviveHero(ayla.Id));
        Assert.True(application.StartTravelActivity(ayla.Id, Town));
        Assert.False(application.ReviveHero(ayla.Id));
        application.Update(3);
        Assert.True(application.ReviveHero(ayla.Id));
        Assert.True(fallen.IsAlive);
        Assert.Same(survivor, ayla.Leader);
    }

    [Fact]
    public void A_defeated_group_waits_for_the_church_order_and_revives_one_member_at_a_time()
    {
        var (application, ayla, bram, _) = CreateApplication();
        Assert.True(application.MoveHero(bram.Id, bram.Leader!, ayla.Id));
        foreach (var hero in ayla.Members)
        {
            hero.TakeDamage(hero.MaxLife);
        }

        application.Update(10);
        Assert.Equal(Mine, ayla.Position);
        Assert.True(ayla.ActionQueue.IsIdle);
        Assert.True(application.StartTravelActivity(ayla.Id, Town));
        application.Update(3);

        Assert.True(application.ReviveHero(ayla.Id));
        Assert.Single(ayla.Members, hero => hero.IsAlive);
        Assert.True(application.ReviveHero(ayla.Id));
        Assert.All(ayla.Members, hero => Assert.True(hero.IsAlive));
        Assert.False(application.CanReviveHero(ayla.Id));
    }

    [Fact]
    public void Old_solo_party_saves_receive_hero_identities_and_can_form_groups()
    {
        var (application, ayla, bram, _) = CreateApplication();
        var save = application.CreateSaveData(DateTimeOffset.UnixEpoch);
        save = save with
        {
            Parties = save.Parties.Select(party => party with
            {
                Name = null,
                OriginalHeroId = null,
                Members = party.Members.Select(hero => hero with { Id = null }).ToArray()
            }).ToArray()
        };

        var restored = SaveRestorer.Restore(save, application.World, application.Config, TestObjectMother.CreateMonster);
        var source = restored.Parties.Get(bram.Id);
        var hero = source.Leader!;
        Assert.False(string.IsNullOrWhiteSpace(hero.Id));
        Assert.Equal(hero.Id, source.OriginalHeroId);
        Assert.True(restored.MoveHero(bram.Id, hero, ayla.Id));
        Assert.Equal("Bram", source.Name);
        Assert.Contains(restored.ActivityHistory.Entries,
            entry => entry.Kind == ActivityEventKind.HeroJoinedParty && entry.HeroIds!.Contains(hero.Id));
    }

    [Fact]
    public void A_move_check_names_the_location_first_and_then_the_busy_party()
    {
        var (application, ayla, bram, nara) = CreateApplication();
        var follower = bram.Leader!;

        Assert.Equal(new HeroMoveCheck(HeroMoveRefusal.DifferentLocation, null), application.CheckHeroMove(bram.Id, follower, nara.Id));
        Assert.Equal(new HeroMoveCheck(HeroMoveRefusal.Invalid, null), application.CheckHeroMove(bram.Id, follower, bram.Id));
        Assert.Equal(new HeroMoveCheck(HeroMoveRefusal.Invalid, null), application.CheckHeroMove(ayla.Id, follower, bram.Id));
        Assert.Equal(new HeroMoveCheck(HeroMoveRefusal.None, null), application.CheckHeroMove(bram.Id, follower, ayla.Id));

        Assert.True(application.StartCombatActivity(ayla.Id, Goblin));
        Assert.Equal(new HeroMoveCheck(HeroMoveRefusal.InCombat, ayla.Id), application.CheckHeroMove(bram.Id, follower, ayla.Id));
        Assert.Equal(new HeroMoveCheck(HeroMoveRefusal.InCombat, ayla.Id), application.CheckHeroMove(ayla.Id, ayla.Leader!, bram.Id));
        Assert.False(application.CanMoveHero(bram.Id, follower, ayla.Id));
    }

    [Fact]
    public void A_party_can_be_emptied_and_filled_again_by_moving_its_only_hero()
    {
        var (application, ayla, bram, _) = CreateApplication();
        var hero = bram.Leader!;

        Assert.True(application.MoveHero(bram.Id, hero, ayla.Id));
        Assert.Empty(bram.Members);
        Assert.True(application.MoveHero(ayla.Id, hero, bram.Id));

        Assert.Same(hero, bram.Leader);
        Assert.Single(ayla.Members);
    }

    [Fact]
    public void A_hero_joining_an_empty_party_takes_it_to_where_the_hero_is()
    {
        var (application, ayla, bram, nara) = CreateApplication();
        var hero = ayla.Leader!;
        Assert.True(application.MoveHero(bram.Id, bram.Leader!, ayla.Id));
        Assert.Empty(bram.Members);

        Assert.True(application.StartTravelActivity(ayla.Id, Town));
        application.Update(3);
        Assert.Equal(Town, ayla.Position);
        Assert.Equal(Mine, bram.Position);

        Assert.Equal(new HeroMoveCheck(HeroMoveRefusal.None, null), application.CheckHeroMove(nara.Id, nara.Leader!, bram.Id));
        Assert.True(application.MoveHero(nara.Id, nara.Leader!, bram.Id));

        Assert.Equal(Town, bram.Position);
        Assert.Empty(nara.Members);
        Assert.Equal(Town, ayla.Position);
        Assert.Same(hero, ayla.Leader);
    }

    private static (GameApplication Application, GameParty Ayla, GameParty Bram, GameParty Nara) CreateApplication()
    {
        var ayla = new GameParty("ayla", Mine);
        var bram = new GameParty("bram", Mine, coins: 7);
        var nara = new GameParty("nara", Town);
        ayla.AddMember(TestObjectMother.CreateCreature("Ayla"));
        bram.AddMember(TestObjectMother.CreateCreature("Bram"));
        nara.AddMember(TestObjectMother.CreateCreature("Nara"));
        var application = new GameApplication(TestObjectMother.CreateWorld(new SequenceRandomSource(1), minePositions: [Mine]),
            [ayla, bram, nara], TestObjectMother.CreateGameConfig(),
            (template, _) => TestObjectMother.CreateCreature(template.CreatureName, new(30, 0)),
            new SequenceRandomSource(Enumerable.Repeat(1, 16).ToArray()),
            progressionRandomSource: new SequenceRandomSource(1, 1, 1, 1));
        return (application, ayla, bram, nara);
    }
}
