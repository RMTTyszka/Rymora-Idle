using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.Core.Housing;

/// <summary>
/// A kind of house, from the content (Ramiro, 2027-01-01). Every part it lists needs the full <see cref="TotalPerPart"/>, and the
/// numbers here limit what the house can do. Animals are a limit only for now: what they allow is not built yet.
/// </summary>
/// <param name="TotalPerPart">The progress every part must reach.</param>
/// <param name="MinimumMaterialLevel">The lowest level of the materials the parts take.</param>
/// <param name="StorageWeight">How much weight the storage holds.</param>
/// <param name="PermitPrice">Copper the kingdom charges for the permission to build this size of house, or null while the price is not set (the permission can't be bought).</param>
/// <param name="FurnitureSlots">How many pieces of furniture the house holds.</param>
/// <param name="KeptAnimals">How many tamed animals and mounts, together, the house keeps.</param>
/// <param name="GardenPlots">How many seeds the garden holds at once: only a type that allows plants has a garden.</param>
public sealed record HouseType(
    string Id,
    string Name,
    int TotalPerPart,
    int MinimumMaterialLevel,
    IReadOnlyList<HousePart> Parts,
    float StorageWeight,
    int Workstations,
    bool AllowsPlants,
    bool RaisesAnimals,
    int KeptAnimals,
    SpriteDefinition? Sprite = null,
    long? PermitPrice = null,
    int FurnitureSlots = 0,
    int GardenPlots = 0)
{
    public bool IsValid() => !string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(Name) && TotalPerPart > 0 && MinimumMaterialLevel > 0
        && Parts.Count > 0 && Parts.Distinct().Count() == Parts.Count && Parts.All(Enum.IsDefined)
        && float.IsFinite(StorageWeight) && StorageWeight >= 0 && Workstations >= 0 && KeptAnimals >= 0 && FurnitureSlots >= 0 && PermitPrice is null or >= 0
        && GardenPlots >= 0 && (AllowsPlants || GardenPlots == 0);

    public bool HasPart(HousePart part) => Parts.Contains(part);

    /// <summary>What <paramref name="part"/> asks for in this type, with the unit worth the game config gives its material.</summary>
    public HousePartRequirement RequirementOf(HousePart part, HouseConfig config) =>
        new(part, TotalPerPart, MinimumMaterialLevel, part.Material() is { } kind ? config.UnitWorthOf(kind) : 0);

    public IEnumerable<HousePartRequirement> Requirements(HouseConfig config) => Parts.Select(part => RequirementOf(part, config));
}
