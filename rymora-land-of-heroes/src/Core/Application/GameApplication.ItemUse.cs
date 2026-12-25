using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>
/// Using consumable items, such as potions and elixirs, for the effect they give (Ramiro, 2026-12-24). Using one outside
/// combat is immediate; using items in combat is not decided yet.
/// </summary>
public sealed partial class GameApplication
{
    /// <summary>
    /// The catalog item one unit of <paramref name="stack"/> is when it can be used, for what it restores or for its effect,
    /// or null when it cannot.
    /// </summary>
    public ItemTemplate? GetUsableItem(Item stack) =>
        !string.IsNullOrWhiteSpace(stack.Id) && _items.TryGet(stack.Id, out var template) && template.IsUsable
        && (template.Effect is null || Effects.Contains(template.Effect.EffectId))
            ? template
            : null;

    /// <summary>Whether <paramref name="hero"/> can use one unit of the stack now: a living hero outside combat, with a usable item.</summary>
    public bool CanUseItem(Creature hero, string stackKey, int stackLevel) => FindUsableItem(hero, stackKey, stackLevel) is not null;

    /// <summary>
    /// The hero uses one unit of the stack: it gains the item's effect for the effect's play time, in and out of combat, and
    /// then what the item restores at once. While the party records a macro, the use becomes one of its steps.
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
        ApplyItem(hero, usable.Item, party);
        RecordActivity(party, ActivityEventKind.ItemUsed, subject: stack.Name, quantity: 1, actor: hero);
        return true;
    }

    /// <summary>The effect comes first, so a maximum life it raises is already there when the item heals.</summary>
    private void ApplyItem(Creature hero, ItemTemplate item, GameParty party)
    {
        if (item.Effect is { } effect)
        {
            hero.LastingEffects.Add(Effects.Get(effect.EffectId), effect.DurationSeconds, effect.Elixir);
            FollowLastingVitality(hero, party);
        }

        if (item.Restoration is { } restoration)
        {
            hero.HealDirectly(restoration.Life);
            hero.RecoverSpiritPoints(restoration.SpiritPoints);
        }
    }

    private (GameParty Party, Item Stack, ItemTemplate Item)? FindUsableItem(Creature hero, string stackKey, int stackLevel) =>
        hero.IsAlive && FindParty(hero) is { IsInCombat: false } party && hero.Inventory.GetItem(stackKey, stackLevel) is { } stack
        && GetUsableItem(stack) is { } item
            ? (party, stack, item)
            : null;

    /// <summary>
    /// A Use item step: the hero it names (the leader when it names none) uses one unit of the item. A hero who no longer
    /// carries it uses nothing, as a Sell step sells nothing when the group carries none.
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
