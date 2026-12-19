using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Data;

/// <summary>
/// Turns saved equipment back into instances of the current content. A save keeps which piece it was (id), its level,
/// what it is made of and its real state; everything else (name, size, damage category, slot, kind, stats and the
/// weight the material gives) is read from the template and the material every time, so a rule or a content change
/// applies to pieces already saved. A piece whose template left the content stays as it was saved.
/// </summary>
internal sealed class EquipmentResolver
{
    private readonly Dictionary<string, WeaponTemplate> _weapons;
    private readonly Dictionary<string, IEquipmentTemplate> _equipment;
    private readonly Dictionary<string, MaterialItem> _materialsByName = new(StringComparer.OrdinalIgnoreCase);
    private readonly EquipmentFactory _factory = new();

    public EquipmentResolver(
        IEnumerable<WeaponTemplate> weapons, IEnumerable<IEquipmentTemplate> equipment, IEnumerable<MaterialItem> materials)
    {
        _weapons = weapons.ToDictionary(
            weapon => string.IsNullOrWhiteSpace(weapon.Id) ? weapon.Name : weapon.Id, StringComparer.OrdinalIgnoreCase);
        _equipment = equipment.Where(item => !string.IsNullOrWhiteSpace(item.Id))
            .ToDictionary(item => item.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var material in materials)
        {
            _materialsByName.TryAdd(material.Name, material);
        }
    }

    public WeaponInstance? Weapon(WeaponInstance? saved)
    {
        if (saved is null || !_weapons.TryGetValue(string.IsNullOrWhiteSpace(saved.Id) ? saved.Name : saved.Id, out var template))
            return saved;

        if (saved.Material is null)
            return (WeaponInstance)_factory.Create(template, saved.Level);

        if (_materialsByName.TryGetValue(saved.Material, out var material))
            return (WeaponInstance)_factory.Create(template, saved.Level, material);

        var restored = (WeaponInstance)_factory.Create(template, saved.Level);
        var materialRatio = (float)EquipmentMaterialRule.MaterialQuantity(template.Size) / EquipmentMaterialRule.MaterialQuantity(saved.Size);
        return restored with { Material = saved.Material, Weight = saved.Weight * materialRatio };
    }

    public ArmorInstance? Armor(ArmorInstance? saved)
    {
        if (saved is null || string.IsNullOrEmpty(saved.Id)
            || !_equipment.TryGetValue(saved.Id, out var found) || found is not ArmorTemplate template)
            return saved;

        if (saved.Material is null)
            return (ArmorInstance)_factory.Create(template, saved.Level);

        return _materialsByName.TryGetValue(saved.Material, out var material)
            ? (ArmorInstance)_factory.Create(template, saved.Level, material)
            : (ArmorInstance)_factory.Create(template, saved.Level) with { Material = saved.Material, Weight = saved.Weight };
    }

    public SlottedEquipmentInstance Slotted(SlottedEquipmentInstance saved)
    {
        if (string.IsNullOrEmpty(saved.Id) || !_equipment.TryGetValue(saved.Id, out var found) || found is not SlottedEquipmentTemplate template)
            return saved;

        var restored = (SlottedEquipmentInstance)_factory.Create(template, saved.Level);
        return restored with { Material = saved.Material };
    }
}
