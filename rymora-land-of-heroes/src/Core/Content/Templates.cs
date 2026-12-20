using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Content;

public interface IEquipmentTemplate
{
    string Name { get; }
    string Id { get; }
    float Weight { get; }
}

public record WeaponTemplate(
    string Name,
    WeaponSize Size,
    WeaponDamageCategory DamageCategory,
    EquipmentSlot Slot = EquipmentSlot.MainHand,
    WeaponTrait Traits = WeaponTrait.None,
    string Id = "",
    float Weight = 0,
    DamageType? Element = null,
    bool TwoHanded = false) : IEquipmentTemplate
{
    private readonly WeaponStats? _statsOverride;

    /// <summary>What the weapon's damage is made of: its element when it has one, otherwise the physical type of its category.</summary>
    [JsonIgnore]
    public DamageType? DamageType => Element ?? DamageTypeRules.PhysicalTypeOf(DamageCategory);

    /// <summary>Follows <see cref="Size"/>. Only tests replace it, to keep combat checks independent of the size table.</summary>
    [JsonIgnore]
    public WeaponStats Stats
    {
        get => _statsOverride ?? WeaponStats.For(Size);
        init => _statsOverride = value;
    }
}

public record ArmorTemplate(
    string Name,
    ArmorCategory Category,
    string Id = "",
    float Weight = 0) : IEquipmentTemplate
{
    [JsonIgnore]
    public ArmorStats Stats => ArmorStats.For(Category);
}

/// <summary>Gear of a slot other than the main hand and the chest. A <see cref="EquipmentKind.Shield"/> has a <see cref="ShieldSize"/>.</summary>
public record SlottedEquipmentTemplate(string Name, EquipmentSlot Slot, EquipmentKind Kind = EquipmentKind.Other, string Id = "", float Weight = 0,
    ShieldSize? ShieldSize = null) : IEquipmentTemplate
{
    /// <summary>The defense numbers of the shield size, or null for gear that is not a shield or has no size.</summary>
    [JsonIgnore]
    public ShieldStats? Shield => Kind == EquipmentKind.Shield && ShieldSize is { } size ? ShieldStats.For(size) : null;
}

/// <summary>
/// One monster slot of an encounter. A null <paramref name="Strategy"/> keeps the strategy of the monster;
/// a list, even an empty one, replaces it for this slot.
/// </summary>
public sealed record CreatureTemplate(
    string CreatureName,
    IReadOnlyList<CombatStrategyRule>? Strategy = null,
    string? CreatureId = null);

public sealed record EncounterTemplate(
    string Id,
    string Name,
    IReadOnlyList<CreatureTemplate> Monsters);

public sealed record MaterialItem(string Name, int Level, float Weight, string Id = "", MaterialKind? Kind = null, bool IsRare = false);
