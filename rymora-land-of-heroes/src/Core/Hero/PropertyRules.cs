namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>What the game lets other content do with each property.</summary>
public static class PropertyRules
{
    /// <summary>Properties that have no function in the game yet. Effects and race or creature bonuses cannot give them.</summary>
    public static IReadOnlyList<PropertyType> Unsupported { get; } =
        [PropertyType.Life, PropertyType.SpiritPoints, PropertyType.ValiantPoints, PropertyType.Reaction];

    public static bool CanBeBonus(PropertyType property) => Enum.IsDefined(property) && !Unsupported.Contains(property);
}
