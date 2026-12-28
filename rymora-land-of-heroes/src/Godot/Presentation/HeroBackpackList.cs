using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// The stacks a hero carries, one row each: name, level, quantity, a Lock toggle, a Use button for items that can be used
/// (showing the seconds left of the Use item cooldown) and, for Anima Stones, the button that learns the power. With <paramref name="chooseQuantity"/> a row can be dragged to another hero; with
/// <paramref name="canEquip"/> equipment rows get an Equip button. A mount's backpack (<paramref name="isMount"/>) only holds and
/// hands over items: a mount uses none and learns no power.
/// </summary>
internal sealed class HeroBackpackList(
    GameApplication application, Creature hero, VBoxContainer rows, Action<Creature, Item>? chooseQuantity = null, bool canEquip = false,
    bool isMount = false)
{
    private IReadOnlyList<Item>? _shownItems;
    private readonly List<(Button Button, string ItemId)> _learningButtons = new();
    private readonly List<(Button Button, Item Item)> _equipButtons = new();
    private readonly List<(Button Button, Item Item)> _useButtons = new();

    public void Sync()
    {
        var items = DisplayOrder.ByLevel(hero.Inventory.Items, item => item.Level, HeroDashboardPresenter.ItemName).ToArray();
        if (_shownItems is not null && items.SequenceEqual(_shownItems))
        {
            RefreshButtons();
            return;
        }

        _shownItems = items;
        _learningButtons.Clear();
        _equipButtons.Clear();
        _useButtons.Clear();
        foreach (var child in rows.GetChildren())
        {
            rows.RemoveChild(child);
            child.QueueFree();
        }

        if (items.Length == 0)
        {
            rows.AddChild(new Label { Text = "Backpack empty", ThemeTypeVariation = "SecondaryLabel" });
            return;
        }

        foreach (var item in items)
        {
            rows.AddChild(CreateRow(item));
        }

        RefreshButtons();
    }

    private void RefreshButtons()
    {
        foreach (var (button, itemId) in _learningButtons)
        {
            button.Disabled = !application.CanLearnFromAnimaStone(hero, itemId);
        }

        var canChange = application.CanChangeEquipment(hero);
        foreach (var (button, item) in _equipButtons)
        {
            var block = application.GetEquipBlock(hero, item);
            button.Disabled = !canChange || block is not null;
            button.TooltipText = block ?? string.Empty;
        }

        var planningParty = FindPlanningParty();
        var cooldown = application.GetItemUseCooldown(hero);
        var useText = cooldown > 0 ? $"Use ({Math.Ceiling(cooldown):0}s)" : "Use";
        var missingPower = application.GetItemUsePower(hero) is null
            ? $"{hero.Name} must learn {application.ItemUsePower?.Name ?? "Use Item"} to use items."
            : string.Empty;
        foreach (var (button, item) in _useButtons)
        {
            button.Disabled = planningParty is null && !application.CanUseItem(hero, item.Key, item.Level);
            button.Text = planningParty is null ? useText : "Plan use";
            button.TooltipText = missingPower;
        }
    }

    private Control CreateRow(Item item)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(new Label
        {
            Text = $"{HeroDashboardPresenter.ItemName(item)} · Level {item.Level}",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        row.AddChild(new Label { Text = $"×{item.Quantity:N0}", ThemeTypeVariation = "SecondaryLabel" });
        if (chooseQuantity is not null)
        {
            ItemStackDrag.EnableSource(row, hero, item, chooseQuantity);
        }

        if (canEquip && application.GetEquipSlots(item) is { Count: > 0 } slots)
        {
            row.AddChild(CreateEquipButton(item, slots));
        }

        if (!isMount && application.GetUsableItem(item) is not null)
        {
            row.AddChild(CreateUseButton(item));
        }

        row.AddChild(CreateLockToggle(item));

        if (isMount || application.GetAnimaStoneLearning(item.Id) is not { } learning
            || application.Powers.Find(learning.PowerId) is not { } power)
        {
            return row;
        }

        var stack = new VBoxContainer();
        stack.AddChild(row);
        stack.AddChild(CreateLearnButton(item, learning, power));
        return stack;
    }

    private Button CreateLockToggle(Item item)
    {
        var toggle = new Button
        {
            ToggleMode = true,
            ButtonPressed = item.Locked,
            Text = item.Locked ? "Locked" : "Lock",
            CustomMinimumSize = new Vector2(76, 0)
        };
        toggle.Toggled += pressed => application.SetItemLocked(hero, item.Key, item.Level, pressed);
        ItemStackDrag.EnableTarget(toggle, application, () => hero);
        return toggle;
    }

    private Button CreateLearnButton(Item item, AnimaStoneLearning learning, PowerDefinition power)
    {
        var learn = new Button
        {
            Text = $"Learn {power.Name} ({learning.RequiredQuantity:N0})",
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            TooltipText = $"Learn {power.Name} using {learning.RequiredQuantity:N0} Anima Stones.",
            Disabled = !application.CanLearnFromAnimaStone(hero, item.Id)
        };
        learn.Pressed += () => application.TryLearnFromAnimaStone(hero, item.Id);
        ItemStackDrag.EnableTarget(learn, application, () => hero);
        _learningButtons.Add((learn, item.Id));
        return learn;
    }

    private Button CreateUseButton(Item item)
    {
        var button = new Button { Text = "Use", CustomMinimumSize = new Vector2(76, 0) };
        button.Pressed += () => UseOrPlan(item);
        _useButtons.Add((button, item));
        return button;
    }

    /// <summary>While the hero's party drafts a plan, using an item adds the use to the plan.</summary>
    private void UseOrPlan(Item item)
    {
        if (FindPlanningParty() is { } party)
        {
            application.AddPlanStep(party.Id, new PartyPlanStep(PartyPlanAction.UseItem, SubjectId: item.Key, ItemLevel: item.Level, HeroId: hero.Id));
            return;
        }

        application.UseItem(hero, item.Key, item.Level);
    }

    private Party? FindPlanningParty() => application.Parties.All
        .FirstOrDefault(party => party.Plan?.Status == PartyPlanStatus.Draft && party.Members.Contains(hero));

    /// <summary>One slot fits the piece: it is worn at once. Several fit: the player picks one from a menu.</summary>
    private Button CreateEquipButton(Item item, IReadOnlyList<EquipmentSlot> slots)
    {
        var button = new Button { Text = "Equip", CustomMinimumSize = new Vector2(76, 0) };
        var menu = new PopupMenu();
        button.AddChild(menu);
        menu.IdPressed += id => Equip(item, slots[(int)id]);
        button.Pressed += () =>
        {
            if (slots.Count == 1)
            {
                Equip(item, slots[0]);
                return;
            }

            menu.Clear();
            for (var index = 0; index < slots.Count; index++)
            {
                menu.AddItem(HeroStatusLabels.Slot(slots[index]), index);
            }

            menu.Popup(new Rect2I((Vector2I)button.GetScreenPosition() + new Vector2I(0, (int)button.Size.Y), Vector2I.Zero));
        };
        _equipButtons.Add((button, item));
        return button;
    }

    private void Equip(Item item, EquipmentSlot slot) => application.EquipItem(hero, item.Key, item.Level, slot);
}
