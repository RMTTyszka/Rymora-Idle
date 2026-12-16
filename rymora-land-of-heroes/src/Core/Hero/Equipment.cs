using System.Collections.ObjectModel;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Hero;

public sealed class Equipment
{
    private readonly Dictionary<EquipmentSlot, SlottedEquipmentInstance> _additionalItems = new();
    private WeaponInstance? _mainHand;
    private WeaponInstance? _offhand;
    private readonly List<WeaponInstance> _extraMainHands = [];

    public Equipment()
    {
        AdditionalItems = new ReadOnlyDictionary<EquipmentSlot, SlottedEquipmentInstance>(_additionalItems);
    }

    /// <summary>
    /// The weapons of a monster besides its main hand (Superior and Elite monsters with extra weapons). Each works as a main-hand
    /// weapon with its own cooldown. They are not worn items: they add no weight and give no item bonus.
    /// </summary>
    public IReadOnlyList<WeaponInstance> ExtraMainHands => _extraMainHands;

    public void AddExtraMainHand(WeaponInstance weapon)
    {
        ArgumentNullException.ThrowIfNull(weapon);
        RequireCompatibleSlot(EquipmentSlot.MainHand, weapon);
        _extraMainHands.Add(weapon);
    }

    public WeaponInstance? MainHand
    {
        get => _mainHand;
        set
        {
            if (value is not null)
            {
                RequireCompatibleSlot(EquipmentSlot.MainHand, value);
            }

            _mainHand = value;
        }
    }

    public WeaponInstance? Offhand
    {
        get => _offhand;
        set
        {
            if (value is not null)
            {
                RequireCompatibleSlot(EquipmentSlot.Offhand, value);
            }

            _offhand = value;
            _additionalItems.Remove(EquipmentSlot.Offhand);
        }
    }

    public ArmorInstance? Chest { get; set; }
    public IReadOnlyDictionary<EquipmentSlot, SlottedEquipmentInstance> AdditionalItems { get; }

    /// <summary>Every item worn, with the slot it is in.</summary>
    public IEnumerable<KeyValuePair<EquipmentSlot, IEquipmentInstance>> Items
    {
        get
        {
            if (MainHand is not null)
            {
                yield return new(EquipmentSlot.MainHand, MainHand);
            }

            if (Offhand is not null)
            {
                yield return new(EquipmentSlot.Offhand, Offhand);
            }

            if (Chest is not null)
            {
                yield return new(EquipmentSlot.Chest, Chest);
            }

            foreach (var (slot, item) in AdditionalItems)
            {
                yield return new(slot, item);
            }
        }
    }

    public float TotalWeight => (MainHand?.Weight ?? 0) + (Offhand?.Weight ?? 0) + (Chest?.Weight ?? 0)
        + AdditionalItems.Values.Sum(item => item.Weight);

    public static bool CanEquip(EquipmentSlot slot, IEquipmentTemplate template) => template switch
    {
        WeaponTemplate weapon => slot == EquipmentSlot.MainHand && weapon.Slot == EquipmentSlot.MainHand
            || slot == EquipmentSlot.Offhand && weapon.Slot is EquipmentSlot.MainHand or EquipmentSlot.Offhand,
        ArmorTemplate => slot == EquipmentSlot.Chest,
        SlottedEquipmentTemplate item => Enum.IsDefined(slot)
            && slot is not (EquipmentSlot.None or EquipmentSlot.MainHand or EquipmentSlot.Chest or EquipmentSlot.Finger)
            && Enum.IsDefined(item.Kind)
            && (item.Kind == EquipmentKind.Other || slot == EquipmentSlot.Offhand && item.Slot == EquipmentSlot.Offhand)
            && (slot == item.Slot || IsFingerPosition(slot) && IsFingerItem(item.Slot)),
        _ => false
    };

    public void Equip(EquipmentSlot slot, IEquipmentInstance template)
    {
        ArgumentNullException.ThrowIfNull(template);
        RequireCompatibleSlot(slot, template);

        switch (template)
        {
            case WeaponInstance weapon when slot == EquipmentSlot.MainHand:
                _mainHand = weapon;
                break;
            case WeaponInstance weapon:
                _offhand = weapon;
                _additionalItems.Remove(EquipmentSlot.Offhand);
                break;
            case ArmorInstance armor:
                Chest = armor;
                break;
            case SlottedEquipmentInstance item:
                if (slot == EquipmentSlot.Offhand)
                {
                    _offhand = null;
                }

                _additionalItems[slot] = item.Slot == slot ? item : item with { Slot = slot };
                break;
        }
    }

    private static bool IsFingerPosition(EquipmentSlot slot) =>
        slot is EquipmentSlot.FingerLeft or EquipmentSlot.FingerRight;

    private static bool IsFingerItem(EquipmentSlot slot) =>
        slot is EquipmentSlot.Finger or EquipmentSlot.FingerLeft or EquipmentSlot.FingerRight;

    private static void RequireCompatibleSlot(EquipmentSlot slot, IEquipmentTemplate template)
    {
        if (!CanEquip(slot, template))
        {
            throw new ArgumentException($"Equipment {template.Name} is incompatible with slot {slot}.", nameof(template));
        }
    }
}
