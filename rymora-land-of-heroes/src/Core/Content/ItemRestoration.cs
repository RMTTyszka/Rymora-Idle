namespace RymoraLandOfHeroes.Core.Content;

/// <summary>
/// What using a consumable item restores at once (Ramiro, 2026-12-24: a potion has an instant effect): life, as a direct
/// heal, and Spirit Points.
/// </summary>
public sealed record ItemRestoration(int Life, int SpiritPoints)
{
    public bool IsValid() => Life >= 0 && SpiritPoints >= 0 && (Life > 0 || SpiritPoints > 0);
}
