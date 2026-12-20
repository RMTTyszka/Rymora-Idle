using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Hero;

public sealed class EquipmentPool
{
    private readonly (EquipmentSlot Slot, IEquipmentTemplate[] Items)[] _slots;
    private readonly Func<IEquipmentTemplate, MaterialItem?> _materialOf;
    private readonly IReadOnlyDictionary<EquipmentSlot, NaturalGear> _naturalGear;

    /// <param name="materialOf">The material each drawn item is made of; null leaves the item without one.</param>
    /// <param name="naturalGear">Fills each listed slot for a creature that has a natural source there; the slot then lists no items.</param>
    public EquipmentPool(IReadOnlyDictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>> candidates,
        Func<IEquipmentTemplate, MaterialItem?>? materialOf = null,
        IReadOnlyDictionary<EquipmentSlot, NaturalGear>? naturalGear = null)
    {
        _materialOf = materialOf ?? (_ => null);
        _naturalGear = naturalGear ?? new Dictionary<EquipmentSlot, NaturalGear>();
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
        RequireNoShieldWithTwoHandedWeapon();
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
        return new EquipmentPool(candidates, _materialOf, _naturalGear.Where(entry => entry.Key != EquipmentSlot.MainHand)
            .ToDictionary(entry => entry.Key, entry => entry.Value));
    }

    public bool HasMainHand => _naturalGear.ContainsKey(EquipmentSlot.MainHand) || _slots.Any(entry => entry.Slot == EquipmentSlot.MainHand);

    /// <summary>Every slot filled with an item of exactly <paramref name="level"/>, as for a hero's starting gear.</summary>
    public Equipment CreateEquipment(IRandomSource random, int level)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(level);
        return CreateEquipment(random, () => level);
    }

    /// <summary>Every slot filled with an item whose level is rolled apart from the others against <paramref name="monsterLevel"/>.</summary>
    public Equipment CreateMonsterEquipment(IRandomSource random, int monsterLevel, MonsterMagicLevelConfig magicLevels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(monsterLevel);
        ArgumentNullException.ThrowIfNull(magicLevels);
        return CreateEquipment(random, () => magicLevels.Roll(random, monsterLevel));
    }

    private Equipment CreateEquipment(IRandomSource random, Func<int> nextItemLevel)
    {
        ArgumentNullException.ThrowIfNull(random);
        var factory = new EquipmentFactory();
        var equipment = new Equipment();
        foreach (var (slot, items) in _slots)
        {
            var item = items[items.Length == 1 ? 0 : random.NextInclusive(0, items.Length - 1)];
            equipment.Equip(slot, factory.Create(item, nextItemLevel(), _materialOf(item)));
        }

        foreach (var (slot, gear) in _naturalGear)
        {
            equipment.Equip(slot, NaturalEquipment.Create(slot, gear, nextItemLevel()));
        }

        return equipment;
    }

    /// <summary>A two-handed weapon leaves no hand for a shield, natural or not.</summary>
    private void RequireNoShieldWithTwoHandedWeapon()
    {
        var hasShield = _naturalGear.GetValueOrDefault(EquipmentSlot.Offhand) is NaturalShield
            || _slots.Any(entry => entry.Slot == EquipmentSlot.Offhand && entry.Items.Any(item => item is SlottedEquipmentTemplate { Kind: EquipmentKind.Shield }));
        var hasTwoHandedWeapon = _slots.Any(entry => entry.Slot == EquipmentSlot.MainHand && entry.Items.Any(item => item is WeaponTemplate { TwoHanded: true }));
        if (hasShield && hasTwoHandedWeapon)
        {
            throw new ArgumentException("A shield cannot be used with a two-handed weapon.");
        }
    }

    private void RequireOneSourcePerSlot()
    {
        foreach (var (slot, gear) in _naturalGear)
        {
            if (gear is null || !NaturalEquipment.CanFill(slot, gear))
            {
                throw new ArgumentException($"{gear?.GetType().Name ?? "Null"} cannot fill the {slot} slot.");
            }

            if (_slots.Any(entry => entry.Slot == slot))
            {
                throw new ArgumentException($"The {slot} slot cannot have both natural gear and equipment.");
            }
        }
    }
}
