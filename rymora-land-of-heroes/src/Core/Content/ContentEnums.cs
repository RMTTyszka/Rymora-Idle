using System.Text.Json.Serialization;

namespace RymoraLandOfHeroes.Core.Content;

[JsonConverter(typeof(JsonStringEnumConverter<EquipmentKind>))]
public enum EquipmentKind
{
    Other,
    Shield,
    Catalyst
}

[JsonConverter(typeof(JsonStringEnumConverter<MaterialKind>))]
public enum MaterialKind
{
    Ore,
    /// <summary>Logs, as cut from trees.</summary>
    Wood,
    Ingot,
    RawLeather,
    Leather,
    Plank,
    Timber,
    Fish,
    Herb,
    Gem
}

public static class MaterialKindExtensions
{
    /// <summary>
    /// Whether the catalog gives every material of this kind a level. Herbs have none: each one collected gets the level
    /// the tile's hazard rolls, so the same herb can be carried at several levels.
    /// </summary>
    public static bool HasCatalogLevel(this MaterialKind kind) => kind != MaterialKind.Herb;
}

[Flags]
[JsonConverter(typeof(JsonStringEnumConverter<WeaponTrait>))]
public enum WeaponTrait
{
    None = 0,
    Ranged = 1,
    Exotic = 2
}

public enum WeaponSize
{
    Light,
    Medium,
    Heavy
}

public enum WeaponDamageCategory
{
    Smashing,
    Piercing,
    Cutting,
    Catalyst,
    None,
    Ranged,
    Thrown
}

public enum ArmorCategory
{
    Light,
    Medium,
    Heavy
}
