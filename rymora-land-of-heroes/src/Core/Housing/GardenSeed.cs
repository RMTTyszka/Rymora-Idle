using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.Core.Housing;

/// <summary>
/// The seed of a herb (Ramiro, 2027-01-01): every herb that is not rare has one, named after it ("Mint Seed"), as heavy as the herb and
/// worth a multiple of it. Seeds need no registration in the content: they are derived from the herbs, so this is the only place
/// that knows how a seed relates to its herb.
/// </summary>
public static class GardenSeed
{
    private const string IdPrefix = "seed:";

    /// <summary>The id of the seed item of the herb <paramref name="herbId"/>.</summary>
    public static string IdOf(string herbId) => IdPrefix + herbId;

    /// <summary>The id of the herb a seed item grows, or null when <paramref name="itemId"/> is not a seed.</summary>
    public static string? HerbIdOf(string? itemId) =>
        itemId is not null && itemId.StartsWith(IdPrefix, StringComparison.OrdinalIgnoreCase) && itemId.Length > IdPrefix.Length
            ? itemId[IdPrefix.Length..]
            : null;

    /// <summary>Whether <paramref name="herb"/> has a seed: a herb that is not rare.</summary>
    public static bool HasSeed(MaterialItem herb) => herb is { Kind: MaterialKind.Herb, IsRare: false } && !string.IsNullOrWhiteSpace(herb.Id);

    /// <summary>The item of the seed of <paramref name="herb"/>. Its price follows the herb's, so the template carries none.</summary>
    public static ItemTemplate TemplateOf(MaterialItem herb) =>
        new(IdOf(herb.Id), $"{herb.Name} Seed", 1, herb.Weight, ItemUses.Sellable | ItemUses.Seed);
}
