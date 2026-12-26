using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>
/// Using consumable items, such as potions and elixirs (Ramiro, 2026-12-24). Using an item is the Use item power (Ramiro,
/// 2026-12-25): instant, with its cooldown, the same in and out of combat. A hero uses items only once it has learned the
/// power (Ramiro, 2026-12-26); outside combat it uses one from the backpack.
/// </summary>
public sealed partial class GameApplication
{
    /// <summary>The Use item power <paramref name="hero"/> knows, or null when it has not learned one.</summary>
    public PowerDefinition? GetItemUsePower(Creature hero) => Powers.All
        .Where(power => power.Behavior == CombatPower.UseItem && hero.Knowledge.KnowsPower(power.Id))
        .OrderByDescending(power => power.IsDefault)
        .FirstOrDefault();

    /// <summary>The Use item power heroes learn, for naming it.</summary>
    public PowerDefinition? ItemUsePower => Powers.TryGet(CombatPower.UseItem, null, out var power) ? power : null;

    /// <summary>The catalog items a creature can use: the ones a Use item rule can name.</summary>
    public IEnumerable<ItemTemplate> UsableItems => _items.All.Where(item => item.IsUsableWith(Effects));

    /// <summary>The name of a catalog item, or null when the catalog no longer has it.</summary>
    public string? FindItemName(string itemId) => _items.TryGet(itemId, out var item) ? item.Name : null;

    /// <summary>The seconds <paramref name="hero"/> still waits before using another item; 0 when it can use one now.</summary>
    public float GetItemUseCooldown(Creature hero) => GetItemUsePower(hero) is { } power ? hero.PowerCooldowns.RemainingOf(power.Id) : 0;

    /// <summary>
    /// The catalog item one unit of <paramref name="stack"/> is when it can be used, for what it restores or for its effect,
    /// or null when it cannot.
    /// </summary>
    public ItemTemplate? GetUsableItem(Item stack) =>
        !string.IsNullOrWhiteSpace(stack.Id) && _items.TryGet(stack.Id, out var template) && template.IsUsableWith(Effects)
            ? template
            : null;

    /// <summary>
    /// Whether <paramref name="hero"/> can use one unit of the stack now: a living hero outside combat that knows the Use item
    /// power, with a usable item, once the power's cooldown is over.
    /// </summary>
    public bool CanUseItem(Creature hero, string stackKey, int stackLevel) => FindUsableItem(hero, stackKey, stackLevel) is not null;

    /// <summary>
    /// The hero uses one unit of the stack, which starts the Use item cooldown: it gains the item's effect for the effect's play
    /// time, in and out of combat, and then what the item restores at once. While the party records a macro, the use becomes
    /// one of its steps.
    /// </summary>
    public bool UseItem(Creature hero, string stackKey, int stackLevel)
    {
        if (!TryUseItem(hero, stackKey, stackLevel, out var party, out var stack))
        {
            return false;
        }

        party.Automation.Recording?.RecordItemUse(hero.Id, stack.Name, stack.Level, stack.Id);
        return true;
    }

    private bool TryUseItem(Creature hero, string stackKey, int stackLevel, out GameParty party, out Item stack)
    {
        party = null!;
        stack = null!;
        if (FindUsableItem(hero, stackKey, stackLevel) is not { } usable || !hero.Inventory.RemoveItem(stackKey, stackLevel, 1))
        {
            return false;
        }

        (party, stack) = (usable.Party, usable.Stack);
        hero.PowerCooldowns.Start(usable.Power);
        ApplyItem(hero, usable.Item, party);
        RecordActivity(party, ActivityEventKind.ItemUsed, subject: stack.Name, quantity: 1, actor: hero);
        return true;
    }

    /// <summary>The effect comes first, so a maximum life it raises is already there when the item heals.</summary>
    private void ApplyItem(Creature hero, ItemTemplate item, GameParty party)
    {
        if (item.Effect is { } effect)
        {
            hero.CarryItemEffect(Effects.Get(effect.EffectId), effect);
            FollowLastingVitality(hero, party);
        }

        if (item.Restoration is { } restoration)
        {
            hero.TakeRestoration(restoration, hero.LastingEffects);
        }
    }

    private (GameParty Party, Item Stack, ItemTemplate Item, PowerDefinition Power)? FindUsableItem(Creature hero, string stackKey, int stackLevel) =>
        hero.IsAlive && GetItemUsePower(hero) is { } power && hero.PowerCooldowns.IsReady(power.Id)
        && FindParty(hero) is { IsInCombat: false } party
        && hero.Inventory.GetItem(stackKey, stackLevel) is { } stack && GetUsableItem(stack) is { } item
            ? (party, stack, item, power)
            : null;

    /// <summary>
    /// A Use item step: the hero it names (the leader when it names none) uses one unit of the item. A hero who no longer
    /// carries it, has not learned Use item or still waits for its cooldown, uses nothing, as a Sell step sells nothing when the group carries
    /// none.
    /// </summary>
    private void RunUseItemStep(GameParty party, Automation.UseItemMacroAction use)
    {
        var hero = party.Members.FirstOrDefault(member => member.Id == use.HeroId) ?? party.Leader;
        if (hero is not null)
        {
            TryUseItem(hero, string.IsNullOrEmpty(use.ItemId) ? use.ItemName : use.ItemId, use.ItemLevel, out _, out _);
        }
    }
}
