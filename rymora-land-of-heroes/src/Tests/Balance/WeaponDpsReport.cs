using RymoraLandOfHeroes.Core.Content;
using System.Globalization;
using System.Text;

namespace RymoraLandOfHeroes.Core.Tests.Balance;

/// <summary>Writes the weapon damage-per-second measurements as a Markdown page in pt-BR.</summary>
internal static class WeaponDpsReport
{
    private static readonly CultureInfo PortugueseCulture = CultureInfo.GetCultureInfo("pt-BR");

    private static readonly IReadOnlyDictionary<WeaponSize, string> WeaponSizeNames = new Dictionary<WeaponSize, string>
    {
        [WeaponSize.Light] = "Leve",
        [WeaponSize.Medium] = "Médio",
        [WeaponSize.Heavy] = "Pesado"
    };

    private static readonly IReadOnlyDictionary<ArmorCategory, string> ArmorCategoryNames = new Dictionary<ArmorCategory, string>
    {
        [ArmorCategory.Light] = "leve",
        [ArmorCategory.Medium] = "média",
        [ArmorCategory.Heavy] = "pesada"
    };

    public static void Write(IReadOnlyList<WeaponDpsMeasurement> measurements, int attacksPerMatchup, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Build(measurements, attacksPerMatchup));
    }

    public static string Build(IReadOnlyList<WeaponDpsMeasurement> measurements, int attacksPerMatchup)
    {
        var report = new StringBuilder();
        report.AppendLine("# Dano por segundo por porte de arma");
        report.AppendLine();
        report.AppendLine("Gerado pelo teste `WeaponDpsReportTests` a cada execução dos testes. Não editar à mão.");
        report.AppendLine();
        report.AppendLine("Como foi medido:");
        report.AppendLine();
        report.AppendLine("- Combate real do Core, um atacante contra um alvo do mesmo nível.");
        report.AppendLine("- Nível N: todos os atributos e perícias com N x `pointsPerLevel` pontos (`monsterProgression` do `game_config.json`).");
        report.AppendLine("- O alvo não ataca, então não há contra-ataque. Sem crítico (ninguém tem a propriedade).");
        report.AppendLine("- Nenhum atributo ou perícia evolui durante a medição.");
        report.AppendLine($"- {attacksPerMatchup.ToString("N0", PortugueseCulture)} ataques por combinação, com os mesmos dados em todas as combinações.");
        report.AppendLine();
        AppendWeaponStats(report);
        AppendArmorStats(report);

        foreach (var armor in Enum.GetValues<ArmorCategory>())
        {
            AppendDpsTable(report, armor, measurements.Where(measurement => measurement.ArmorCategory == armor));
        }

        return report.ToString().ReplaceLineEndings("\n");
    }

    private static void AppendWeaponStats(StringBuilder report)
    {
        report.AppendLine("## Status das armas");
        report.AppendLine();
        report.AppendLine("| Porte | Tempo entre ataques (s) | Dano base | Multiplicador | Acerto | Penetração | Contra-ataque |");
        report.AppendLine("|---|---|---|---|---|---|---|");
        foreach (var size in Enum.GetValues<WeaponSize>())
        {
            var stats = WeaponStats.For(size);
            report.AppendLine($"| {WeaponSizeNames[size]} | {Number(stats.AttackSpeed)} | {Number(stats.BaseDamage)} | {Number(stats.DamageMultiplier)} "
                + $"| {Number(stats.HitModifier)} | {Number(stats.Penetration)} | {Number(stats.CounterPotential)} |");
        }

        report.AppendLine();
    }

    private static void AppendArmorStats(StringBuilder report)
    {
        report.AppendLine("## Status das armaduras");
        report.AppendLine();
        report.AppendLine("| Categoria | Proteção | Evasão |");
        report.AppendLine("|---|---|---|");
        foreach (var category in Enum.GetValues<ArmorCategory>())
        {
            var stats = ArmorStats.For(category);
            report.AppendLine($"| {Capitalize(ArmorCategoryNames[category])} | {Number(stats.Protection)} | {Number(stats.Evasion)} |");
        }

        report.AppendLine();
    }

    private static void AppendDpsTable(StringBuilder report, ArmorCategory armor, IEnumerable<WeaponDpsMeasurement> measurements)
    {
        var sizes = Enum.GetValues<WeaponSize>();
        report.AppendLine($"## Contra armadura {ArmorCategoryNames[armor]}");
        report.AppendLine();
        report.AppendLine($"| Nível | {string.Join(" | ", sizes.Select(size => WeaponSizeNames[size]))} |");
        report.AppendLine($"|---|{string.Concat(sizes.Select(_ => "---|"))}");
        foreach (var level in measurements.GroupBy(measurement => measurement.Level).OrderBy(group => group.Key))
        {
            var bySize = level.ToDictionary(measurement => measurement.WeaponSize, measurement => measurement.DamagePerSecond);
            report.AppendLine($"| {level.Key} | {string.Join(" | ", sizes.Select(size => Dps(bySize[size])))} |");
        }

        report.AppendLine();
    }

    private static string Number(float value) => value.ToString("0.##", PortugueseCulture);

    private static string Dps(double value) => value.ToString("0.00", PortugueseCulture);

    private static string Capitalize(string text) => char.ToUpper(text[0], PortugueseCulture) + text[1..];
}
