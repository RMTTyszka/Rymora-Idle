using System;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

internal sealed partial class ItemStackDrag(Creature giver, string itemKey, int level, int quantity) : RefCounted
{
    private enum Shortcut { None, ChooseQuantity, One, Half }

    internal static void EnableSource(Control source, Creature hero, Item item, Action<Creature, Item> chooseQuantity)
    {
        source.MouseFilter = Control.MouseFilterEnum.Pass;
        source.MouseDefaultCursorShape = Control.CursorShape.Drag;
        var shortcut = Shortcut.None;
        var key = GetItemKey(item);
        source.SetDragForwarding(Callable.From<Vector2, Variant>(_ =>
        {
            if (shortcut is Shortcut.ChooseQuantity or Shortcut.Half || hero.Inventory.GetItem(key, item.Level) is not { } stack)
            {
                return default;
            }

            var amount = shortcut == Shortcut.One ? 1 : stack.Quantity;
            shortcut = Shortcut.None;
            source.SetDragPreview(Preview(stack, amount));
            return new ItemStackDrag(hero, key, stack.Level, amount);
        }), default, default);

        source.GuiInput += input =>
        {
            if (input is not InputEventMouseButton click || click.ButtonIndex is not (MouseButton.Left or MouseButton.Right))
            {
                return;
            }

            if (click.Pressed)
            {
                shortcut = source.GetViewport().GuiIsDragging() ? Shortcut.None : GetShortcut(click);
                if (shortcut != Shortcut.None)
                {
                    source.AcceptEvent();
                }
                return;
            }

            var selected = shortcut;
            shortcut = Shortcut.None;
            if (selected == Shortcut.None || !new Rect2(Vector2.Zero, source.Size).HasPoint(click.Position)
                || hero.Inventory.GetItem(key, item.Level) is not { } currentStack)
            {
                return;
            }

            source.AcceptEvent();
            if (selected == Shortcut.ChooseQuantity)
            {
                chooseQuantity(hero, currentStack);
            }
            else
            {
                var amount = selected == Shortcut.One ? 1 : currentStack.Quantity / 2 + currentStack.Quantity % 2;
                PickUp(source, hero, currentStack, amount);
            }
        };
    }

    private static Shortcut GetShortcut(InputEventMouseButton click) => click.ButtonIndex switch
    {
        MouseButton.Left when click.ShiftPressed => Shortcut.ChooseQuantity,
        MouseButton.Left when click.CtrlPressed => Shortcut.One,
        MouseButton.Right => Shortcut.Half,
        _ => Shortcut.None
    };

    internal static void PickUp(Control source, Creature hero, Item item, int amount)
    {
        var key = GetItemKey(item);
        if (!source.IsVisibleInTree() || source.GetViewport().GuiIsDragging() || amount <= 0
            || hero.Inventory.GetQuantity(key, item.Level) < amount)
        {
            return;
        }

        source.ForceDrag(new ItemStackDrag(hero, key, item.Level, amount), Preview(item, amount));
    }

    private static string GetItemKey(Item item) => string.IsNullOrWhiteSpace(item.Id) ? item.Name : item.Id;

    private static Control Preview(Item item, int amount)
    {
        var preview = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        preview.AddChild(new Label { Text = $"{HeroDashboardPresenter.ItemName(item)}  ×{amount:N0}" });
        return preview;
    }

    internal static void EnableTarget(Control target, GameApplication application, Func<Creature?> currentReceiver)
    {
        target.SetDragForwarding(default,
            Callable.From<Vector2, Variant, bool>((_, data) => Payload(data) is { } drag
                && currentReceiver() is { } receiver && drag.CanTransferTo(application, receiver)),
            Callable.From<Vector2, Variant>((_, data) =>
            {
                if (Payload(data) is { } drag && currentReceiver() is { } receiver)
                {
                    drag.TransferTo(application, receiver);
                }
            }));
    }

    private static ItemStackDrag? Payload(Variant data) =>
        data.VariantType == Variant.Type.Object ? data.AsGodotObject() as ItemStackDrag : null;

    private bool CanTransferTo(GameApplication application, Creature receiver) =>
        application.CanTransferItems(giver, receiver) && giver.Inventory.GetQuantity(itemKey, level) >= quantity;

    private void TransferTo(GameApplication application, Creature receiver) =>
        application.TransferItem(giver, receiver, itemKey, level, quantity);
}
