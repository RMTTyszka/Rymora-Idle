using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>
/// The Use item power in combat: the creature uses one unit of a consumable item it carries, on itself, exactly as it does
/// outside combat. It carries the item's effect beyond the combat too, and then gets back at once what the item restores.
/// </summary>
public sealed partial class CombatInstance
{
    /// <summary>The stack a rule that names only the item uses: the lowest level the creature carries of it, while it can be used.</summary>
    private Item? UsableStack(Creature creature, string? itemId) =>
        itemId is not null && _items.TryGet(itemId, out var item) && item.IsUsableWith(_effects)
            ? creature.Inventory.Items
                .Where(stack => stack.Quantity > 0 && string.Equals(stack.Id, item.Id, StringComparison.OrdinalIgnoreCase))
                .MinBy(stack => stack.Level)
            : null;

    private void UseItem(Combatant user, CombatPowerCast cast)
    {
        if (cast.ItemId is null || !_items.TryGet(cast.ItemId, out var item))
        {
            return;
        }

        var applied = item.Effect is { } use && _effects.Find(use.EffectId) is { } effect ? CarryItemEffect(user, effect, use) : null;
        var restored = item.Restoration is { } restoration ? user.Creature.TakeRestoration(restoration, user.Restrictions) : default;
        Publish(new(user, user, CombatEventType.ItemUsed, 0, false, false, cast.Power, HealedAmount: restored.Life,
            PowerId: cast.PowerId, RecoveredSpiritPoints: restored.SpiritPoints, ItemName: item.Name));
        if (applied is not null)
        {
            PublishEffect(CombatEventType.EffectApplied, user, user, applied);
        }
    }

    /// <summary>
    /// The effect goes on the creature beyond combat and, for the time it lasts, on the combatant. An effect it replaced beyond
    /// combat, such as the former elixir, leaves the combat too.
    /// </summary>
    private static Effects.EffectDefinition CarryItemEffect(Combatant user, Effects.EffectDefinition effect, ConsumableEffect use)
    {
        foreach (var replaced in user.Creature.CarryItemEffect(effect, use))
        {
            if (user.ActiveEffects.FirstOrDefault(active => active.Source == user && !active.IsInnate
                    && string.Equals(active.Definition.Id, replaced.EffectId, StringComparison.OrdinalIgnoreCase)) is { } carried)
            {
                user.RemoveEffect(carried);
            }
        }

        user.ApplyEffect(new ActiveEffect(effect, scaling: 1, use.DurationSeconds, source: user));
        return effect;
    }
}
