using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Tests.Balance;

namespace RymoraLandOfHeroes.Core.Tests.ObjectMothers;

internal static class BalanceObjectMother
{
    private const int FirstLevel = 1;
    private const int LastLevel = 20;
    private const int AttacksPerMatchup = 20_000;
    private const int Seed = 1;

    public static WeaponDpsReportScenario WeaponDpsFromLevel1To20()
    {
        var settings = BalanceSettings.Load(RepositoryPaths.GameConfig);
        var levels = Enumerable.Range(FirstLevel, LastLevel - FirstLevel + 1).ToArray();

        return new WeaponDpsReportScenario(
            InputSimulation: new WeaponDpsSimulation(settings, AttacksPerMatchup, Seed),
            InputLevels: levels,
            InputAttacksPerMatchup: AttacksPerMatchup,
            AssertReportPath: RepositoryPaths.Docs("balance", "dps-by-weapon-size.md"),
            ExpectedMeasurementCount: levels.Length * Enum.GetValues<WeaponSize>().Length * Enum.GetValues<ArmorCategory>().Length);
    }
}

internal sealed record WeaponDpsReportScenario(
    WeaponDpsSimulation InputSimulation,
    int[] InputLevels,
    int InputAttacksPerMatchup,
    string AssertReportPath,
    int ExpectedMeasurementCount);
