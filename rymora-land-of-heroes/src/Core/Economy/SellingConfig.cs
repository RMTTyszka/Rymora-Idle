using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Economy;

/// <summary>
/// What merchants pay, in coins. A level 1 material is worth its kind's base price and each level above multiplies it
/// by <see cref="LevelGrowth"/>. Rare materials are worth <see cref="RareMultiplier"/> times as much. Crafted equipment is
/// worth the materials its recipe takes times <see cref="EquipmentMultiplier"/>.
/// </summary>
public sealed record SellingConfig(
    IReadOnlyDictionary<MaterialKind, long> BasePrices,
    double LevelGrowth,
    double RareMultiplier,
    double EquipmentMultiplier)
{
    public static SellingConfig Default { get; } = new(
        new Dictionary<MaterialKind, long> { [MaterialKind.Ore] = 1, [MaterialKind.Wood] = 1 },
        LevelGrowth: 1, RareMultiplier: 1, EquipmentMultiplier: 1);

    public bool IsValid() => BasePrices is not null
        && BasePrices.All(price => Enum.IsDefined(price.Key) && price.Value >= 0)
        && IsPositive(LevelGrowth) && IsPositive(RareMultiplier) && IsPositive(EquipmentMultiplier);

    /// <summary>The unrounded worth of one unit of a material, so equipment can multiply it before rounding.</summary>
    public double GetMaterialPrice(MaterialKind kind, int level, bool isRare) =>
        BasePrices.GetValueOrDefault(kind) * Math.Pow(LevelGrowth, Math.Max(0, level - 1)) * (isRare ? RareMultiplier : 1);

    /// <summary>The unrounded worth of one unit of a catalog item: its own level 1 price grown by the level curve.</summary>
    public double GetItemPrice(long basePrice, int level) => basePrice * Math.Pow(LevelGrowth, Math.Max(0, level - 1));

    public double GetEquipmentPrice(MaterialKind kind, int level, bool isRare, int materialQuantity) =>
        GetMaterialPrice(kind, level, isRare) * materialQuantity * EquipmentMultiplier;

    private static bool IsPositive(double value) => double.IsFinite(value) && value > 0;
}
