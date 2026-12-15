using RymoraLandOfHeroes.Core.Combat;

namespace RymoraLandOfHeroes.Core.Tests.Combat;

public sealed class ProtectionTests
{
    [Fact]
    public void Protection_equal_to_the_damage_halves_it()
    {
        Assert.Equal(50, CombatInstance.ApplyProtection(damageAfterFortitude: 100, effectiveProtection: 100));
    }

    [Fact]
    public void Without_protection_the_damage_is_unchanged()
    {
        Assert.Equal(40, CombatInstance.ApplyProtection(damageAfterFortitude: 40, effectiveProtection: 0));
    }

    [Theory]
    [InlineData(1, 1000)]
    [InlineData(10, 100000)]
    public void Protection_never_brings_positive_damage_to_zero(float damage, float protection)
    {
        Assert.True(CombatInstance.ApplyProtection(damage, protection) > 0);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 50)]
    public void No_damage_stays_no_damage_without_dividing_by_zero(float damage, float protection)
    {
        Assert.Equal(0, CombatInstance.ApplyProtection(damage, protection));
    }
}
