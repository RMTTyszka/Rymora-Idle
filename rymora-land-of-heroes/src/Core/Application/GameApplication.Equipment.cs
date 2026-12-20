using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>Putting backpack equipment on a hero and taking worn equipment off.</summary>
public sealed partial class GameApplication
{
    /// <summary>The slots of a hero that the equipment in <paramref name="stack"/> fits, in sheet order.</summary>
    public IReadOnlyList<EquipmentSlot> GetEquipSlots(Item stack) =>
        _equipment.CreateInstance(stack) is { } piece
            ? Equipment.HeroSlots.Where(slot => Equipment.CanEquip(slot, piece)).ToArray()
            : [];

    /// <summary>Why <paramref name="hero"/> cannot wear the equipment in <paramref name="stack"/> with what is worn now, or null.</summary>
    public string? GetEquipBlock(Creature hero, Item stack) =>
        _equipment.CreateInstance(stack) is { } piece ? hero.Equipment.WearBlockOf(piece) : null;

    /// <summary>Whether <paramref name="hero"/> can put on or take off equipment now: only outside combat (Ramiro, 2026-12-19).</summary>
    public bool CanChangeEquipment(Creature hero) => FindParty(hero) is { IsInCombat: false };

    /// <summary>
    /// Wears one unit of the stack in <paramref name="slot"/>. The piece that was worn there goes back to the backpack.
    /// </summary>
    public bool EquipItem(Creature hero, string stackKey, int stackLevel, EquipmentSlot slot)
    {
        if (!CanChangeEquipment(hero) || hero.Inventory.GetItem(stackKey, stackLevel) is not { } stack
            || _equipment.CreateInstance(stack) is not { } piece || !hero.Equipment.CanWear(slot, piece)
            || !hero.Inventory.RemoveItem(stackKey, stackLevel, 1))
        {
            return false;
        }

        var previous = hero.Equipment.Get(slot);
        hero.Equipment.Equip(slot, piece);
        if (previous is not null)
        {
            StowInBackpack(hero, previous);
        }

        SyncScreen();
        return true;
    }

    /// <summary>Takes off the piece worn in <paramref name="slot"/> and puts it in the backpack.</summary>
    public bool UnequipItem(Creature hero, EquipmentSlot slot)
    {
        if (!CanChangeEquipment(hero) || hero.Equipment.Unequip(slot) is not { } piece)
        {
            return false;
        }

        StowInBackpack(hero, piece);
        SyncScreen();
        return true;
    }

    /// <summary>
    /// Puts a piece taken off in its stack. A stack already in the backpack keeps its weight, so a piece crafted under an older weight
    /// rule still joins it.
    /// </summary>
    private void StowInBackpack(Creature hero, IEquipmentInstance piece)
    {
        var stack = _equipment.CreateItem(piece);
        if (hero.Inventory.GetItem(stack.Id, stack.Level) is { } existing)
        {
            stack = stack with { Weight = existing.Weight };
        }

        hero.Inventory.AddItem(stack, PlayTimeSeconds);
    }
}
