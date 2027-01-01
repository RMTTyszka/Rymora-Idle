namespace RymoraLandOfHeroes.Core.Content;

/// <summary>
/// What a piece of furniture gives the heroes who rest in the house where it stands (Ramiro, 2027-01-01): an effect, as a
/// Furniture bonus, for <paramref name="DurationSeconds"/> of play time, or until they rest again, whichever comes first.
/// </summary>
public sealed record FurnitureBonus(string EffectId, float DurationSeconds)
{
    public bool IsValid() => !string.IsNullOrWhiteSpace(EffectId) && float.IsFinite(DurationSeconds) && DurationSeconds > 0;
}
