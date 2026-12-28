using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>
/// Mounts (Ramiro, 2026-12-28): a tamed creature a hero rides or loads, never a fighter. It carries its own inventory; while the
/// party travels mounted it also carries its rider, and it sets the rider's pace.
/// </summary>
public sealed partial class GameApplication
{
    /// <summary>What the catalog record of <paramref name="mount"/> gives as a mount today, or null when it no longer gives anything.</summary>
    public MountTraits? MountTraitsOf(Creature mount) => mount.TemplateId is { } id ? _monsterOf(id)?.Mount : null;

    /// <summary>Whether the party travels mounted: the heroes ride the mounts they have. Each party keeps its own choice.</summary>
    public bool SetMountedMode(string partyId, bool enabled)
    {
        if (!Parties.TryGet(partyId, out var party))
        {
            return false;
        }

        party.MountedMode = enabled;
        return true;
    }

    /// <summary>Whether what <paramref name="hero"/> receives goes into their mount's inventory first. Each hero keeps their own choice.</summary>
    public void SetMountInventoryFirst(Creature hero, bool enabled) => hero.PrioritizesMountInventory = enabled;

    /// <summary>Lets the mount of hero <paramref name="heroId"/> go for good, with what it carries. The party must not be busy.</summary>
    public bool ReleaseMount(string partyId, string heroId)
    {
        var party = Parties.Get(partyId);
        if (!party.CanRunMapActions || party.IsTraveling || party.IsTraining
            || party.Members.FirstOrDefault(member => member.Id == heroId) is not { Mount: { } mount } hero)
        {
            return false;
        }

        ClearActionQueueForManualAction(partyId);
        hero.SetMount(null);
        RecordActivity(party, ActivityEventKind.AnimalReleased, subject: mount.Name, actor: hero);
        return true;
    }

    /// <summary>
    /// Why the mount of <paramref name="from"/> can't go to <paramref name="to"/>, who may be in another party: the rules of handing
    /// an animal over, and <paramref name="to"/> can't already have a mount.
    /// </summary>
    public HeroMoveCheck CheckMountMove(string sourcePartyId, Creature from, string targetPartyId, Creature to)
    {
        if (from == to || from.Mount is null || to.Mount is not null || !Parties.TryGet(sourcePartyId, out var source)
            || !Parties.TryGet(targetPartyId, out var target) || !source.Members.Contains(from) || !target.Members.Contains(to))
        {
            return new HeroMoveCheck(HeroMoveRefusal.Invalid, null);
        }

        if (source != target && source.Position != target.Position)
        {
            return new HeroMoveCheck(HeroMoveRefusal.DifferentLocation, null);
        }

        return BusyRefusal(source) is { } sourceBusy ? new HeroMoveCheck(sourceBusy, source.Id)
            : BusyRefusal(target) is { } targetBusy ? new HeroMoveCheck(targetBusy, target.Id)
            : new HeroMoveCheck(HeroMoveRefusal.None, null);
    }

    /// <summary>Hands the mount of <paramref name="from"/>, with what it carries, to <paramref name="to"/> when <see cref="CheckMountMove"/> allows it.</summary>
    public bool GiveMount(string sourcePartyId, Creature from, string targetPartyId, Creature to)
    {
        if (CheckMountMove(sourcePartyId, from, targetPartyId, to).Refusal != HeroMoveRefusal.None)
        {
            return false;
        }

        to.SetMount(from.Mount);
        from.SetMount(null);
        return true;
    }

    /// <summary>
    /// Where what <paramref name="hero"/> receives goes, in order: their mount first and then themselves when they asked for it,
    /// otherwise only themselves.
    /// </summary>
    public IReadOnlyList<Creature> ItemHoldersOf(Creature hero) =>
        hero is { PrioritizesMountInventory: true, Mount: { } mount } ? [mount, hero] : [hero];

    /// <summary>The backpacks crafting takes its materials from: the hero's first, then their mount's (Ramiro, 2026-12-28).</summary>
    public IReadOnlyList<Inventory> MaterialSourcesOf(Creature hero) =>
        hero.Mount is { } mount ? [hero.Inventory, mount.Inventory] : [hero.Inventory];

    /// <summary>The first holder of <paramref name="hero"/> that can take <paramref name="weight"/> more, or null when none can.</summary>
    private Creature? HolderWithRoomFor(Creature hero, float weight) =>
        ItemHoldersOf(hero).FirstOrDefault(holder => Config.Carrying.CanCarry(holder, weight));

    /// <summary>
    /// Who carries the party's weight: each hero on foot, or each mounted hero's mount with the rider on it; the animals; and,
    /// while the heroes walk, the mounts with their cargo. The party moves at the pace of the slowest of them.
    /// </summary>
    private IEnumerable<Carrier> CarriersOf(GameParty party, bool mounted)
    {
        foreach (var hero in party.Members)
        {
            yield return mounted && hero.Mount is { } mount
                ? new Carrier(mount, Config.Carrying.RiderWeight(hero), MountTraitsOf(mount)?.SpeedMultiplier ?? 1)
                : new Carrier(hero, 0, 1);
            if (!mounted && hero.Mount is { } cargo)
            {
                yield return new Carrier(cargo, 0, 1);
            }
        }

        foreach (var animal in party.Animals)
        {
            yield return new Carrier(animal, 0, 1);
        }
    }

    /// <summary>How fast the party moves on foot or mounted, as a multiplier of the normal pace (1).</summary>
    public float GetTravelPace(string partyId, bool mounted) => PaceOf(Parties.Get(partyId), mounted);

    /// <summary>The pace of a party: the slowest of its carriers, each slowed by its load and sped up by riding.</summary>
    private float PaceOf(GameParty party, bool mounted) =>
        CarriersOf(party, mounted).Select(carrier => carrier.SpeedMultiplier * Config.Carrying.GetSpeedMultiplier(carrier.Creature, carrier.AddedWeight))
            .DefaultIfEmpty(1).Min();

    /// <summary>Whether one of the party's carriers holds more than it can, so the party cannot move.</summary>
    private bool IsImmobile(GameParty party, bool mounted) =>
        CarriersOf(party, mounted).Any(carrier => Config.Carrying.IsImmobile(carrier.Creature, carrier.AddedWeight));

    /// <summary>When every hero of the party dies, their mounts die with them, with all they carry (Ramiro, 2026-12-28).</summary>
    private void KillMounts(GameParty party)
    {
        foreach (var hero in party.Members.Where(member => member.Mount is not null))
        {
            RecordActivity(party, ActivityEventKind.AnimalDied, subject: hero.Mount!.Name, actor: hero);
            hero.SetMount(null);
        }
    }

    /// <summary>A creature carrying weight for the party: <see cref="AddedWeight"/> is a rider on it, <see cref="SpeedMultiplier"/> what riding gives.</summary>
    private readonly record struct Carrier(Creature Creature, float AddedWeight, float SpeedMultiplier);
}
