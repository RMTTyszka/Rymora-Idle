using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Hero;

public sealed class EquipmentPool
{
    private readonly (EquipmentSlot Slot, IEquipmentTemplate[] Items)[] _slots;
    private readonly Func<IEquipmentTemplate, MaterialItem?> _materialOf;

    /// <param name="materialOf">The material each drawn item is made of; null leaves the item without one.</param>
    public EquipmentPool(IReadOnlyDictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>> candidates,
        Func<IEquipmentTemplate, MaterialItem?>? materialOf = null)
    {
        _materialOf = materialOf ?? (_ => null);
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
    }

    public bool HasMainHand => _slots.Any(entry => entry.Slot == EquipmentSlot.MainHand);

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

        return equipment;
    }
}
