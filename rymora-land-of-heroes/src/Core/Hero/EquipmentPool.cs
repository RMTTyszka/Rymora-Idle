using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Hero;

public sealed class EquipmentPool
{
    private const string NaturalWeaponName = "Natural Weapon";
    private const string NaturalArmorName = "Natural Armor";

    private readonly (EquipmentSlot Slot, IEquipmentTemplate[] Items)[] _slots;
    private readonly Func<IEquipmentTemplate, MaterialItem?> _materialOf;
    private readonly NaturalWeapon? _naturalWeapon;
    private readonly ArmorCategory? _naturalArmor;

    /// <param name="materialOf">The material each drawn item is made of; null leaves the item without one.</param>
    /// <param name="naturalWeapon">Fills the main hand for a creature that cannot wield one; the main hand then lists no items.</param>
    /// <param name="naturalArmor">Fills the chest for a creature that cannot wear armor; the chest then lists no items.</param>
    public EquipmentPool(IReadOnlyDictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>> candidates,
        Func<IEquipmentTemplate, MaterialItem?>? materialOf = null, NaturalWeapon? naturalWeapon = null,
        ArmorCategory? naturalArmor = null)
    {
        _materialOf = materialOf ?? (_ => null);
        _naturalWeapon = naturalWeapon;
        _naturalArmor = naturalArmor;
        _slots = candidates.OrderBy(entry => entry.Key).Select(entry =>
        {
            ArgumentNullException.ThrowIfNull(entry.Value);
            var items = entry.Value.ToArray();
            var identities = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!Enum.IsDefined(entry.Key) || entry.Key == EquipmentSlot.None
                || items.Any(item => item is null || string.IsNullOrWhiteSpace(item.Name)
                    || !Equipment.CanEquip(entry.Key, item)
                    || !identities.Add(string.IsNullOrWhiteSpace(item.Id) ? item.Name : item.Id)))
            {
                throw new ArgumentException($"Equipment pool contains an invalid or repeated item, or an invalid slot: {entry.Key}.", nameof(candidates));
            }

            return (Slot: entry.Key, Items: items);
        }).Where(entry => entry.Items.Length > 0).ToArray();
        RequireOneSourcePerSlot();
    }

    /// <summary>
    /// The same pool with <paramref name="weapon"/> as the only main-hand item, made of the same material as the other items.
    /// A natural weapon gives way to it.
    /// </summary>
    public EquipmentPool WithMainHand(IEquipmentTemplate weapon)
    {
        var candidates = _slots.Where(entry => entry.Slot != EquipmentSlot.MainHand)
            .ToDictionary(entry => entry.Slot, entry => (IReadOnlyList<IEquipmentTemplate>)entry.Items);
        candidates[EquipmentSlot.MainHand] = [weapon];
        return new EquipmentPool(candidates, _materialOf, naturalWeapon: null, _naturalArmor);
    }

    public bool HasMainHand => _naturalWeapon is not null || _slots.Any(entry => entry.Slot == EquipmentSlot.MainHand);

    public Equipment CreateEquipment(IRandomSource random, int level)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(level);
        var factory = new EquipmentFactory();
        var equipment = new Equipment();
        foreach (var (slot, items) in _slots)
        {
            var item = items[items.Length == 1 ? 0 : random.NextInclusive(0, items.Length - 1)];
            equipment.Equip(slot, factory.Create(item, level, _materialOf(item)));
        }

        if (_naturalWeapon is not null)
        {
            equipment.Equip(EquipmentSlot.MainHand,
                new WeaponInstance(NaturalWeaponName, level, _naturalWeapon.Size, _naturalWeapon.DamageCategory));
        }

        if (_naturalArmor is { } category)
        {
            equipment.Equip(EquipmentSlot.Chest, new ArmorInstance(NaturalArmorName, level, category));
        }

        return equipment;
    }

    private void RequireOneSourcePerSlot()
    {
        if (_naturalWeapon is not null && _slots.Any(entry => entry.Slot == EquipmentSlot.MainHand))
        {
            throw new ArgumentException("The main hand cannot have both a natural weapon and equipment.");
        }

        if (_naturalArmor is not null && _slots.Any(entry => entry.Slot == EquipmentSlot.Chest))
        {
            throw new ArgumentException("The chest cannot have both natural armor and equipment.");
        }
    }
}
