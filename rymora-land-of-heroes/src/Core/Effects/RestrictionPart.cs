using RymoraLandOfHeroes.Core.Combat;

namespace RymoraLandOfHeroes.Core.Effects;

/// <summary>
/// Takes away what its bearer can do while the effect lasts. Each flag says whether the bearer can still do that one thing,
/// so a stun, a silence or an exhaust are combinations of them. A part has no value, so it does not scale.
/// </summary>
public sealed record RestrictionPart(
    bool CanAttack = true,
    bool CanCastSpells = true,
    bool CanUseTechniques = true,
    bool CanHealOverTime = true,
    bool CanBeDirectHealed = true) : EffectPart
{
    public override bool IsValid() => true;

    public override EffectTone Tone() => EffectTone.Harmful;

    public bool AllowsPowers(PowerCategory category) => category switch
    {
        PowerCategory.Spell => CanCastSpells,
        PowerCategory.Technique => CanUseTechniques,
        _ => true
    };
}
