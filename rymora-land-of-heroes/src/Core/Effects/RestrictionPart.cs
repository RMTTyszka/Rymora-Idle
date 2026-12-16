using RymoraLandOfHeroes.Core.Combat;

namespace RymoraLandOfHeroes.Core.Effects;

/// <summary>
/// Takes away what its bearer can do while the effect lasts. Each flag, when set, takes that one thing away, so a stun, a
/// silence or an exhaust are combinations of them. A part has no value, so it does not scale.
/// </summary>
public sealed record RestrictionPart(
    bool CannotAttack = false,
    bool CannotCastSpells = false,
    bool CannotUseTechniques = false,
    bool CannotHealOverTime = false,
    bool CannotBeDirectHealed = false) : EffectPart
{
    public override bool IsValid() => true;

    public override EffectTone Tone() => EffectTone.Harmful;

    public bool BlocksPowers(PowerCategory category) => category switch
    {
        PowerCategory.Spell => CannotCastSpells,
        PowerCategory.Technique => CannotUseTechniques,
        _ => false
    };
}
