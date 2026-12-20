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
    Gem,
    Bandages,
    Wool,
    Cotton
}

public static class MaterialKindExtensions
{
    /// <summary>
    /// Whether the catalog fixes the material's level. Other materials get their level when gathered or crafted.
    /// </summary>
    public static bool HasCatalogLevel(this MaterialKind kind) =>
        kind is not (MaterialKind.Herb or MaterialKind.Wool or MaterialKind.Cotton or MaterialKind.Bandages);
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

public enum ShieldSize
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
    None
}

public enum ArmorCategory
{
    Light,
    Medium,
    Heavy
}
