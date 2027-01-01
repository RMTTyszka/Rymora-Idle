using RymoraLandOfHeroes.Core.Effects;

namespace RymoraLandOfHeroes.Core.Content;

/// <summary>What an item can be used for. An item can have any combination of uses.</summary>
[Flags]
public enum ItemUses
{
    None = 0,
    Ingredient = 1,
    Sellable = 2,
    Consumable = 4,

    /// <summary>Planted in the garden of the house (Ramiro, 2027-01-01). Only the seeds derived from herbs (<c>GardenSeed</c>) have it.</summary>
    Seed = 8
}

public static class ItemUsesExtensions
{
    private const ItemUses AllUses = ItemUses.Ingredient | ItemUses.Sellable | ItemUses.Consumable | ItemUses.Seed;

    /// <summary>Whether <paramref name="uses"/> only combines known uses.</summary>
    public static bool IsValid(this ItemUses uses) => (uses & ~AllUses) == 0;
}

/// <summary>What an item takes to craft: <see cref="Quantity"/> units of any material of one <see cref="Kind"/>, such as leather.</summary>
public sealed record ItemCrafting(MaterialKind Kind, int Quantity)
{
    public bool IsValid() => Enum.IsDefined(Kind) && Quantity > 0;
}

public sealed record AnimaStoneLearning
{
    public AnimaStoneLearning(string powerId, int requiredQuantity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(powerId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(requiredQuantity);
        PowerId = powerId;
        RequiredQuantity = requiredQuantity;
    }

    public string PowerId { get; }
    public int RequiredQuantity { get; }
}

/// <summary>
/// An item from the items catalog: anything a hero can carry that is neither equipment nor a material, such as what
/// monsters drop. <see cref="Icon"/> is the resource path of its picture, or empty when it has none. A consumable item
/// can carry the <see cref="Effect"/> using it gives.
/// </summary>
public sealed record ItemTemplate
{
    public ItemTemplate(string id, string name, int level, float weight, ItemUses uses, long basePrice = 0,
        string icon = "", AnimaStoneLearning? animaStone = null, ConsumableEffect? effect = null, ItemRestoration? restoration = null,
        ItemCrafting? crafting = null, RestShelter? shelter = null, FurnitureBonus? furniture = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        if (!float.IsFinite(weight) || weight < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(weight), "Item weight must be finite and non-negative.");
        }

        if (!uses.IsValid())
        {
            throw new ArgumentOutOfRangeException(nameof(uses), "Item uses has an unknown flag.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(basePrice);
        if (effect is not null && (!effect.IsValid() || (uses & ItemUses.Consumable) == 0))
        {
            throw new ArgumentException("Only a consumable item can carry an effect, with an effect id and a positive duration.", nameof(effect));
        }

        if (crafting is not null && !crafting.IsValid())
        {
            throw new ArgumentException("A crafted item needs a known material kind and a positive quantity.", nameof(crafting));
        }

        if (shelter is not null && !shelter.IsValid())
        {
            throw new ArgumentException("A shelter needs a known coverage and reductions from 0 to 100 percent that do not fall with the level.", nameof(shelter));
        }

        if (furniture is not null && !furniture.IsValid())
        {
            throw new ArgumentException("A piece of furniture needs an effect id and a positive duration.", nameof(furniture));
        }

        if (restoration is not null && (!restoration.IsValid() || (uses & ItemUses.Consumable) == 0))
        {
            throw new ArgumentException("Only a consumable item can restore life or Spirit Points, with no negative amount.", nameof(restoration));
        }

        Id = id;
        Name = name;
        Level = level;
        Weight = weight;
        Uses = uses;
        BasePrice = basePrice;
        Icon = icon ?? string.Empty;
        AnimaStone = animaStone;
        Effect = effect;
        Restoration = restoration;
        Crafting = crafting;
        Shelter = shelter;
        Furniture = furniture;
    }

    public string Id { get; }
    public string Name { get; }
    public int Level { get; }
    public float Weight { get; }
    public ItemUses Uses { get; }

    /// <summary>What a merchant pays for one unit at level 1, in the smallest coin. Higher levels follow the selling curve.</summary>
    public long BasePrice { get; }
    public string Icon { get; }
    public AnimaStoneLearning? AnimaStone { get; }

    /// <summary>The effect using the item gives, or null when using it gives none.</summary>
    public ConsumableEffect? Effect { get; }

    /// <summary>What using the item restores at once, or null when it restores nothing.</summary>
    public ItemRestoration? Restoration { get; }

    /// <summary>What crafting the item takes, or null when it cannot be crafted. The material's level becomes the item's level.</summary>
    public ItemCrafting? Crafting { get; }

    /// <summary>What the item gives a party that rests outside a Safe place, or null when it gives nothing.</summary>
    public RestShelter? Shelter { get; }

    /// <summary>What the item gives heroes who rest in a house where it stands, or null when it is not furniture.</summary>
    public FurnitureBonus? Furniture { get; }

    /// <summary>Whether a hero can use the item, for what it restores or for its effect.</summary>
    public bool IsUsable => Effect is not null || Restoration is not null;

    /// <summary>Whether a creature can use the item now: it is usable and its effect is still in the catalog.</summary>
    public bool IsUsableWith(EffectCatalog effects) => IsUsable && (Effect is null || effects.Contains(Effect.EffectId));

    public bool Has(ItemUses use) => (Uses & use) == use;
}
