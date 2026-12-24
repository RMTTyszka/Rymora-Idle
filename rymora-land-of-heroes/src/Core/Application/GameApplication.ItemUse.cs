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
    /// <summary>The effect one unit of <paramref name="stack"/> gives when used, or null when it gives none.</summary>
    public ConsumableEffect? GetItemEffect(Item stack) =>
        !string.IsNullOrWhiteSpace(stack.Id) && _items.TryGet(stack.Id, out var template) && template.Effect is { } effect
        && Effects.Contains(effect.EffectId)
            ? effect
            : null;

    /// <summary>Whether <paramref name="hero"/> can use one unit of the stack now: a living hero outside combat, with an item that gives an effect.</summary>
    public bool CanUseItem(Creature hero, string stackKey, int stackLevel) => FindUsableItem(hero, stackKey, stackLevel) is not null;

    /// <summary>
    /// The hero uses one unit of the stack and carries its effect for the effect's play time, in and out of combat. While
    /// the party records a macro, the use becomes one of its steps.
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
        hero.LastingEffects.Add(Effects.Get(usable.Effect.EffectId), usable.Effect.DurationSeconds);
        FollowLastingVitality(hero, party);
        RecordActivity(party, ActivityEventKind.ItemUsed, subject: stack.Name, quantity: 1, actor: hero);
        return true;
    }

    private (GameParty Party, Item Stack, ConsumableEffect Effect)? FindUsableItem(Creature hero, string stackKey, int stackLevel) =>
        hero.IsAlive && FindParty(hero) is { IsInCombat: false } party && hero.Inventory.GetItem(stackKey, stackLevel) is { } stack
        && GetItemEffect(stack) is { } effect
            ? (party, stack, effect)
            : null;

    /// <summary>Counts play time down from the effects every hero carries beyond combat.</summary>
    private void AdvanceLastingEffects(float deltaTime)
    {
        foreach (var party in Parties.All)
        foreach (var hero in party.Members)
        {
            hero.LastingEffects.Advance(deltaTime);
            FollowLastingVitality(hero, party);
        }
    }

    /// <summary>
    /// Outside combat the maximum life follows the Vitality of the effects the hero carries beyond combat. In combat the
    /// fighter follows all its active effects, these included.
    /// </summary>
    private static void FollowLastingVitality(Creature hero, GameParty party)
    {
        if (!party.IsInCombat)
        {
            hero.SetMaxLifeBonus(hero.LastingEffects.Modifier(AttributeType.Vitality));
        }
    }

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
