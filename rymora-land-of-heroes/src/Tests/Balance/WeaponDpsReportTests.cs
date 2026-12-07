using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Balance;

public sealed class WeaponDpsReportTests
{
    [Fact]
    public void Report_measures_every_weapon_size_against_every_armor_from_level_1_to_20()
    {
        var scenario = BalanceObjectMother.WeaponDpsFromLevel1To20();

        var measurements = scenario.InputSimulation.MeasureAll(scenario.InputLevels);
        WeaponDpsReport.Write(measurements, scenario.InputAttacksPerMatchup, scenario.AssertReportPath);

        Assert.Equal(scenario.ExpectedMeasurementCount, measurements.Count);
    }
}
