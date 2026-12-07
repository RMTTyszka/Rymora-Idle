using RymoraLandOfHeroes.Core.Configuration;
using System.Text.Json;

namespace RymoraLandOfHeroes.Core.Tests.Balance;

/// <summary>
/// The numbers of the real game_config.json that a balance measurement needs, so the measured tables follow the
/// game's own configuration.
/// </summary>
internal sealed record BalanceSettings(CombatConfig Combat, ProgressionConfig Progression, int PointsPerLevel)
{
    public static BalanceSettings Load(string gameConfigPath)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(gameConfigPath));
        var root = document.RootElement;
        var combat = root.GetProperty("combat");
        var targeting = combat.GetProperty("targeting");
        var progression = root.GetProperty("progression");

        return new BalanceSettings(
            new CombatConfig(
                ReadRange(combat.GetProperty("hitRollRange")),
                ReadRange(combat.GetProperty("evadeRollRange")),
                combat.GetProperty("baseCriticalMultiplier").GetSingle(),
                new TargetingConfig(
                    targeting.GetProperty("lowLifeWeight").GetSingle(),
                    targeting.GetProperty("threatWeight").GetSingle(),
                    targeting.GetProperty("rangedThreatModifier").GetSingle(),
                    targeting.GetProperty("exoticThreatModifier").GetSingle())),
            new ProgressionConfig(
                progression.GetProperty("initialAttributePoints").GetSingle(),
                progression.GetProperty("initialSkillPoints").GetSingle(),
                progression.GetProperty("attributeValueDivisor").GetSingle(),
                progression.GetProperty("skillValueDivisor").GetSingle()),
            root.GetProperty("monsterProgression").GetProperty("pointsPerLevel").GetInt32());
    }

    private static RollRange ReadRange(JsonElement range) =>
        new(range.GetProperty("min").GetInt32(), range.GetProperty("max").GetInt32());
}
