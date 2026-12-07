using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

public partial class HeroHistoryPresenter : PanelContainer
{
    internal event Action? Closed;

    private readonly List<string?> _heroIds = [null];
    private readonly List<(PanelContainer Panel, Label Time, Label Hero, Label Details)> _rows = new();
    private GameApplication _application = null!;
    private Func<TilePosition, string> _locationName = null!;
    private OptionButton _filter = null!;
    private CheckBox _advanced = null!;
    private Label _empty = null!;
    private ScrollContainer _scroll = null!;
    private VBoxContainer _list = null!;
    private Button _statistics = null!;
    private VBoxContainer _statisticsRows = null!;
    private long _statisticsRevision = -1;
    private long _renderedRevision = -1;

    internal void Bind(GameApplication application, Func<TilePosition, string> locationName)
    {
        _application = application;
        _locationName = locationName;
        _filter = GetNode<OptionButton>("%HeroFilter");
        _advanced = GetNode<CheckBox>("%AdvancedHistory");
        _empty = GetNode<Label>("%HistoryEmpty");
        _scroll = GetNode<ScrollContainer>("%HistoryScroll");
        _list = GetNode<VBoxContainer>("%HistoryRows");
        _statistics = GetNode<Button>("%HistoryStatistics");
        _statisticsRows = GetNode<VBoxContainer>("%StatisticsRows");
        _statistics.Toggled += ShowStatistics;
        _filter.AddItem("Todos os heróis");
        foreach (var hero in DisplayOrder.ByName(application.Parties.All.SelectMany(party => party.Members), hero => hero.Name))
        {
            _filter.AddItem(hero.Name);
            _heroIds.Add(hero.Id);
        }
        _filter.Select(0);
        _filter.ItemSelected += _ =>
        {
            _renderedRevision = -1;
            _scroll.ScrollVertical = 0;
            Sync();
        };

        _advanced.SetPressedNoSignal(application.ActivityHistory.AdvancedEnabled);
        _advanced.Toggled += enabled =>
        {
            application.SetAdvancedHistoryEnabled(enabled);
            _scroll.ScrollVertical = 0;
            Sync();
        };

        GetNode<Button>("%HistoryBack").Pressed += () =>
        {
            Hide();
            Closed?.Invoke();
        };
    }

    internal void Open()
    {
        Show();
        Sync();
        _scroll.ScrollVertical = 0;
    }

    internal void Sync()
    {
        if (!Visible)
        {
            return;
        }

        if (_statistics.ButtonPressed)
        {
            SyncStatistics();
            return;
        }

        var history = _application.ActivityHistory;
        if (_renderedRevision == history.Revision)
        {
            return;
        }

        _renderedRevision = history.Revision;
        _advanced.SetPressedNoSignal(history.AdvancedEnabled);
        var entries = history.AdvancedEnabled ? history.EntriesWithRolls : history.Entries;
        var heroId = _heroIds[_filter.Selected];
        var index = 0;
        foreach (var entry in entries.Reverse())
        {
            var party = _application.Parties.Get(entry.PartyId);
            if (heroId is not null && !(entry.HeroIds?.Contains(heroId) ?? (party.OriginalHeroId == heroId)))
            {
                continue;
            }

            var row = index < _rows.Count ? _rows[index] : AddRow();
            row.Time.Text = FormatTime(entry.PlayTimeSeconds);
            row.Hero.Text = entry.ActorName ?? party.Name;
            var roll = entry.Roll;
            row.Details.ThemeTypeVariation = roll.HasValue ? "SecondaryLabel" : "";
            row.Details.Text = roll is { } result ? DescribeRoll(result) : Describe(entry);
            row.Panel.Show();
            index++;
        }

        for (var i = index; i < _rows.Count; i++)
        {
            _rows[i].Panel.Hide();
        }

        _empty.Visible = index == 0;
        _scroll.Visible = index > 0;
    }

    private void ShowStatistics(bool enabled)
    {
        GetNode<Label>("Content/Header/Title").Text = enabled ? "Estatísticas de combate" : "Histórico de atividades";
        _statistics.Text = enabled ? "Atividades" : "Estatísticas";
        GetNode<Control>("Content/Filters").Visible = !enabled;
        GetNode<ScrollContainer>("%StatisticsScroll").Visible = enabled;
        _empty.Hide();
        _scroll.Hide();
        _renderedRevision = -1;
        Sync();
    }

    private void SyncStatistics()
    {
        var statistics = _application.CombatStatistics;
        if (_statisticsRevision == statistics.Revision)
        {
            return;
        }

        _statisticsRevision = statistics.Revision;
        foreach (var child in _statisticsRows.GetChildren())
        {
            _statisticsRows.RemoveChild(child);
            child.QueueFree();
        }

        AddStatisticsGroup("Monstros abatidos", statistics.MonstersKilled);
        AddStatisticsGroup("Encontros enfrentados", statistics.EncountersFaced);
    }

    private void AddStatisticsGroup(string title, IReadOnlyCollection<CombatCount> counts)
    {
        _statisticsRows.AddChild(new Label { Text = title, ThemeTypeVariation = "StatusLabel" });
        if (counts.Count == 0)
        {
            _statisticsRows.AddChild(new Label { Text = "Nenhum registro ainda.", ThemeTypeVariation = "SecondaryLabel" });
            return;
        }

        foreach (var entry in DisplayOrder.ByName(counts, entry => entry.Name))
        {
            var panel = new PanelContainer { ThemeTypeVariation = "ActivityRow" };
            var row = new HBoxContainer();
            row.AddChild(new Label
            {
                Text = entry.Name,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
            row.AddChild(new Label { Text = $"{entry.Count:N0}" });
            panel.AddChild(row);
            _statisticsRows.AddChild(panel);
        }
    }

    private (PanelContainer Panel, Label Time, Label Hero, Label Details) AddRow()
    {
        var panel = new PanelContainer { ThemeTypeVariation = "ActivityRow" };
        var cells = new HBoxContainer();
        cells.AddThemeConstantOverride("separation", 14);
        var time = new Label { ThemeTypeVariation = "SecondaryLabel", CustomMinimumSize = new Vector2(86, 0) };
        var hero = new Label { ThemeTypeVariation = "StatusLabel", CustomMinimumSize = new Vector2(94, 0) };
        var details = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        cells.AddChild(time);
        cells.AddChild(hero);
        cells.AddChild(details);
        panel.AddChild(cells);
        _list.AddChild(panel);
        var row = (panel, time, hero, details);
        _rows.Add(row);
        return row;
    }

    private string Describe(ActivityHistoryEntry entry)
    {
        var location = _locationName(entry.Position);
        var material = HeroDashboardPresenter.MaterialName(entry.Subject ?? "");
        var crafted = entry.Material is { } craftMaterial ? HeroDashboardPresenter.CraftedName(entry.Subject ?? "", craftMaterial) : entry.Subject;
        return entry.Kind switch
        {
            ActivityEventKind.TravelStarted => $"Partiu para {location}",
            ActivityEventKind.TravelArrived => $"Chegou a {location}",
            ActivityEventKind.TravelCanceled => "Cancelou a viagem",
            ActivityEventKind.TravelReturning => $"Cancelou a viagem e começou a voltar para {location}",
            ActivityEventKind.TravelReturned => $"Terminou o retorno a {location}",
            ActivityEventKind.SpiritTravelStarted => $"Partiu como espírito para {location}",
            ActivityEventKind.SpiritArrived => $"Chegou como espírito a {location}",
            ActivityEventKind.MiningStarted when entry.Subject is null => $"Começou a minerar · {location}",
            ActivityEventKind.MiningStarted => $"Começou a minerar {material} · {location}",
            ActivityEventKind.WoodcuttingStarted => $"Começou a cortar {material} · {location}",
            ActivityEventKind.HuntingStarted => $"Começou a caçar · {location}",
            ActivityEventKind.ItemGathered => $"Coletou {entry.Quantity:N0} × {material} · {location}",
            ActivityEventKind.CollectionFailed => entry.Quantity == 1
                ? $"Não conseguiu coletar {material} · {location}"
                : $"Teve {entry.Quantity:N0} tentativas sem coletar {material} · {location}",
            ActivityEventKind.ItemSold => $"Vendeu {entry.Quantity:N0} × {(entry.Material is null ? material : crafted)} por {CoinLabels.Format(entry.Coins, _application.Config.Currency)} · {location}",
            ActivityEventKind.ActivityStopped => $"Parou a atividade · {location}",
            ActivityEventKind.ExplorationStarted => $"Começou a explorar · {location}",
            ActivityEventKind.CombatStarted => $"Entrou em combate contra {entry.Subject} · {location}",
            ActivityEventKind.CombatRetreated => $"Recuou do combate · {location}",
            ActivityEventKind.CombatWon => $"Venceu o combate · {location}",
            ActivityEventKind.HeroDefeated => $"Foi derrotado em combate · {location}",
            ActivityEventKind.HeroRevived => $"Ressuscitou na igreja · {location}",
            ActivityEventKind.ProgramStarted => "Iniciou o programa",
            ActivityEventKind.ProgramResumed => "Retomou o programa",
            ActivityEventKind.ProgramPaused => "Pausou o programa",
            ActivityEventKind.ProgramEnded => "Encerrou o programa",
            ActivityEventKind.ProgramFailed => $"Programa interrompido · {entry.Subject}",
            ActivityEventKind.HeroJoinedParty => $"Entrou no grupo {entry.Subject}",
            ActivityEventKind.HeroLeftParty => $"Saiu do grupo {entry.Subject}",
            ActivityEventKind.PartyLeaderChanged => $"Assumiu a liderança do grupo {entry.Subject}",
            ActivityEventKind.TrainingStarted => $"Começou a treinar com {entry.Subject} por {CoinLabels.Format(entry.Coins, _application.Config.Currency)} · {location}",
            ActivityEventKind.TrainingCompleted => $"Concluiu o treino com {entry.Subject} · {location}",
            ActivityEventKind.CraftingStarted => $"Começou a fabricar {crafted} · {location}",
            ActivityEventKind.ItemCrafted => $"Fabricou {entry.Quantity:N0} × {crafted} · {location}",
            ActivityEventKind.CraftingFailed => entry.Quantity == 1
                ? $"Falhou ao fabricar {crafted} · {location}"
                : $"Falhou {entry.Quantity:N0} vezes ao fabricar {crafted} · {location}",
            ActivityEventKind.CraftingMaterialLost => entry.Quantity == 1
                ? $"Perdeu o material ao fabricar {crafted} · {location}"
                : $"Perdeu o material {entry.Quantity:N0} vezes ao fabricar {crafted} · {location}",
            ActivityEventKind.InventoryFull => $"Parou porque não consegue carregar mais nada · {location}",
            _ => throw new ArgumentOutOfRangeException(nameof(entry), entry.Kind, "Unknown activity event.")
        };
    }

    private string DescribeRoll(RollResult roll)
    {
        var (label, comparison) = roll.Kind switch
        {
            RollKind.Collection => ("Coleta", ">"),
            RollKind.OreSelection => ("Sorteio de minério", ""),
            RollKind.Hit => ("Acerto", "≥"),
            RollKind.Evade => ("Esquiva", ">"),
            RollKind.Critical => ("Crítico", "≤"),
            RollKind.Counter => ("Contra-ataque", "≤"),
            RollKind.SkillProgression => ("Progresso de habilidade", "≤"),
            RollKind.AttributeProgression => ("Progresso de atributo", "≤"),
            RollKind.EncounterCheck => ("Chance de encontro", "≤"),
            RollKind.EncounterSelection => ("Seleção de encontro", ""),
            RollKind.EncounterSource => ("Origem do encontro", "≤"),
            RollKind.PowerAmount => ("Poder", ""),
            RollKind.Initiative => ("Iniciativa", ""),
            RollKind.Cautious => ("Furtividade cautelosa", ">"),
            RollKind.Training => ("Teste de treino", ">"),
            RollKind.Crafting => ("Fabricação", ">"),
            _ => throw new ArgumentOutOfRangeException(nameof(roll), roll.Kind, "Unknown roll kind.")
        };

        var parts = new List<string> { label };
        if (!string.IsNullOrWhiteSpace(roll.Subject))
        {
            var subject = roll.Kind switch
            {
                RollKind.Collection or RollKind.OreSelection => HeroDashboardPresenter.MaterialName(roll.Subject),
                RollKind.SkillProgression when Enum.TryParse<SkillType>(roll.Subject, out var skill) => HeroStatusLabels.Skill(skill),
                RollKind.AttributeProgression when Enum.TryParse<AttributeType>(roll.Subject, out var attribute) => HeroStatusLabels.Attribute(attribute),
                RollKind.PowerAmount => _application.Powers.All.FirstOrDefault(power => string.Equals(power.Id, roll.Subject, StringComparison.OrdinalIgnoreCase))?.Name ?? roll.Subject,
                _ => roll.Subject
            };
            parts.Add(subject);
        }

        if (roll.Actor is { Length: > 0 } actor)
        {
            parts.Add(roll.Target is { Length: > 0 } target ? $"{actor} → {target}" : actor);
        }
        else if (roll.Target is { Length: > 0 } targetOnly)
        {
            parts.Add($"Alvo {targetOnly}");
        }

        parts.Add($"Rolagem {roll.Value:N0} ({roll.Min:N0} a {roll.Max:N0})");
        if (roll.Total is { } total)
        {
            parts.Add($"Total {total:G}");
        }
        if (roll.Threshold is { } threshold)
        {
            parts.Add(comparison.Length > 0 ? $"Limite {comparison} {threshold:G}" : $"Limite {threshold:G}");
        }
        if (roll.Success is { } success)
        {
            parts.Add(success ? "Sucesso" : "Falha");
        }

        return string.Join(" · ", parts);
    }

    private static string FormatTime(double playTimeSeconds)
    {
        var seconds = (long)playTimeSeconds;
        return $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}";
    }
}
