namespace RymoraLandOfHeroes.Core.Content;

/// <summary>
/// What using a consumable item gives its user: an effect of the effects catalog that lasts <paramref name="DurationSeconds"/>
/// of play time, in and out of combat (Ramiro, 2026-12-24). Its strength is fixed: it does not scale with anyone's points.
/// An <paramref name="Elixir"/>'s effect is one a creature carries only one of at a time.
/// </summary>
public sealed record ConsumableEffect(string EffectId, float DurationSeconds, bool Elixir = false)
{
    public bool IsValid() => !string.IsNullOrWhiteSpace(EffectId) && float.IsFinite(DurationSeconds) && DurationSeconds > 0;
}
