namespace RymoraLandOfHeroes.Core.Content;

/// <summary>
/// What fills an equipment slot of a creature that has a natural source there instead of items. Natural gear is not an
/// item: it has no material or weight, never drops and is instanced at the creature's level.
/// </summary>
public abstract record NaturalGear;

/// <summary>The protection of a creature that cannot wear armor, such as hide or scales. It fills the chest.</summary>
public sealed record NaturalArmor(ArmorCategory Category) : NaturalGear
{
    public ArmorCategory Category { get; } = Enum.IsDefined(Category)
        ? Category
        : throw new ArgumentOutOfRangeException(nameof(Category), Category, "Unknown armor category.");
}

/// <summary>A shield that is part of the creature, such as a carapace plate. It fills the offhand and has no stats yet.</summary>
public sealed record NaturalShield : NaturalGear;

/// <summary>
/// A natural slot that holds nothing on its own: no base stats. It exists so the slot can carry a magic level and
/// bonus like real items do. It fills any slot except the main hand (a weapon) and the chest (armor).
/// </summary>
public sealed record NaturalPiece : NaturalGear;
