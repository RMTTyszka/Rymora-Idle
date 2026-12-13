using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Training;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class ExclusivePowerTests
{
    private static readonly PowerDefinition Exclusive = PowerCatalog.Default.Find("Heal")! with
    {
        Id = "bark-heal",
        IsDefault = false,
        Owner = new(PowerOwnerKind.Monster, "ent")
    };

    [Fact]
    public void A_monster_power_belongs_only_to_the_monster_that_created_it()
    {
        var catalog = new PowerCatalog([Exclusive]);

        Assert.False(catalog.CanMonsterUse(Exclusive.Id, "another-monster", null));
    }

    [Fact]
    public void Masters_cannot_teach_exclusive_powers()
    {
        var catalog = new PowerCatalog([Exclusive]);
        var master = new MasterDefinition("master", "Master", [new("heal", TechniqueKind.Power, 0, 5, Exclusive.Id)]);

        Assert.Throws<InvalidOperationException>(() => master.Validate(catalog, new CombatValueCatalog([50], [])));
    }

    [Fact]
    public void Exclusive_powers_are_absent_from_general_combat_values()
    {
        var values = new CombatValueCatalog([50], [], powers: [Exclusive]);

        Assert.DoesNotContain(CombatRuleValue.Power(Exclusive.Id), values.Of(CombatValueKind.Power));
    }
}
