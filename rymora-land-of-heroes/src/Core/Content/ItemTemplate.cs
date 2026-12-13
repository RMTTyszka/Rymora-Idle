namespace RymoraLandOfHeroes.Core.Content;

/// <summary>What an item can be used for. An item can have any combination of uses.</summary>
[Flags]
public enum ItemUses
{
    None = 0,
    Ingredient = 1,
    Sellable = 2,
    Consumable = 4
}

public static class ItemUsesExtensions
{
    private const ItemUses AllUses = ItemUses.Ingredient | ItemUses.Sellable | ItemUses.Consumable;

    /// <summary>Whether <paramref name="uses"/> only combines known uses.</summary>
    public static bool IsValid(this ItemUses uses) => (uses & ~AllUses) == 0;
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
/// monsters drop. <see cref="Icon"/> is the resource path of its picture, or empty when it has none.
/// </summary>
public sealed record ItemTemplate
{
    public ItemTemplate(string id, string name, int level, float weight, ItemUses uses, long basePrice = 0,
        string icon = "", AnimaStoneLearning? animaStone = null)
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
        Id = id;
        Name = name;
        Level = level;
        Weight = weight;
        Uses = uses;
        BasePrice = basePrice;
        Icon = icon ?? string.Empty;
        AnimaStone = animaStone;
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

    public bool Has(ItemUses use) => (Uses & use) == use;
}
